using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.FormOperate.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewFlow.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 表单流程
    /// </summary>
    public class FormReviewFlow
    {
        private readonly CurrentUser _loginuser;
        private readonly SqlSugarScope _db;
        private readonly Language _lang;
        private readonly WorkflowCustomResolver _personResolver;

        public FormReviewFlow(CurrentUser loginuser, SqlSugarScope db, Language lang, WorkflowCustomResolver personResolver)
        {
            _loginuser = loginuser;
            _db = db;
            _lang = lang;
            _personResolver = personResolver;
        }

        private ReviewUserProjection Projection => ReviewUserProjection.Named(_lang.Locale == "zh-CN");

        #region 查询表单审批流程

        /// <summary>
        /// 查询表单审批流程
        /// </summary>
        public async Task<FormReview> GetFullReviewFlow(long formId)
        {
            var formDetail = await GetApplyFormDetail(formId);
            var context = await BuildFlowContext(formDetail);
            var flowSteps = await BuildStepReviewList(formDetail, context);
            var stepReviewList = flowSteps.Select(step => step.Review).ToList();

            // 一次取回审批记录
            var reviewRecords = await _db.Queryable<FormReviewRecordEntity>()
                                         .With(SqlWith.NoLock)
                                         .Where(record => record.FormId == formId)
                                         .OrderBy(record => record.ReviewDateTime)
                                         .ToListAsync();

            // 撤回前的记录属于上一轮、已作废，只认本轮记录
            DateTime? roundStart = ReviewRound.Start(reviewRecords.Select(record => (record.ReviewResult, record.ReviewDateTime)));
            var effectiveRecords = reviewRecords.Where(record => ReviewRound.IsEffective(record.ReviewDateTime, roundStart)).ToList();

            var handedOverPending = await ApplyHandoverSnapshots(formDetail, context, stepReviewList, effectiveRecords, roundStart);
            FillUserReviewResult(formDetail.CurrentStepId, context.RuleStepSortMap, stepReviewList, effectiveRecords);
            // 接手人以前签过本步骤，也不能盖过本次交接生成的待签。
            foreach (var step in stepReviewList)
                foreach (var user in step.StepReviewUser.Where(user => handedOverPending.Contains((step.StepId, user.ReviewUserId))))
                    user.Result = ReviewStatus.UnderReview.ToEnumString();

            return new FormReview
            {
                FormId = formId,
                StepReviewList = stepReviewList,
                // 驳回次数：撤回不算驳回，作废的历史记录不计入
                RejectCount = effectiveRecords.Count(record => record.ReviewResult == ReviewResult.Reject.ToEnumString()),
            };
        }

        #endregion

        #region 查询可驳回步骤

        /// <summary>
        /// 查询可驳回步骤
        /// </summary>
        public async Task<List<RejectStepDrop>> GetRejectStepDrop(long formId)
        {
            var formDetail = await GetApplyFormDetail(formId);
            if (formDetail == null)
            {
                return new List<RejectStepDrop>();
            }

            if (!formDetail.CurrentStepId.HasValue)
            {
                return new List<RejectStepDrop>();
            }

            // 起始步骤无可驳回步骤；当前步骤在规则中的排序作为只解析前置步骤的上限
            long currentStepId = formDetail.CurrentStepId.Value;
            var currentStep = await _db.Queryable<WorkflowStepEntity>()
                                       .With(SqlWith.NoLock)
                                       .Where(step => step.StepId == currentStepId)
                                       .FirstAsync();

            if (currentStep == null || currentStep.IsStartStep == 1)
            {
                return new List<RejectStepDrop>();
            }

            int? currentRuleSort = await GetRuleStepSortOrder(formDetail.RuleId, currentStepId);
            if (currentRuleSort == null)
            {
                return new List<RejectStepDrop>();
            }

            int currentSortOrder = currentRuleSort.Value;

            // 只解析当前步骤之前的步骤
            var context = await BuildFlowContext(formDetail, currentSortOrder);
            var flowSteps = await BuildStepReviewList(formDetail, context, currentSortOrder);

            var records = await _db.Queryable<FormReviewRecordEntity>().Where(record => record.FormId == formId).ToListAsync();
            var roundStart = ReviewRound.Start(records.Select(record => (record.ReviewResult, record.ReviewDateTime)));
            await ApplyHandoverSnapshots(formDetail, context, flowSteps.Select(step => step.Review).ToList(),
                records.Where(record => ReviewRound.IsEffective(record.ReviewDateTime, roundStart)).ToList(), roundStart);

            // 起始步骤：申请人不是自己；其余：在当前步骤之前，且不含自己（或签除外）
            bool IncludeSelf(StepFlowItem step) => step.Review.StepReviewUser.Any(user =>
                user.ReviewUserId == _loginuser.UserId ||
                user.AgentUserId == _loginuser.UserId);

            string orReview = ReviewMode.OrReview.ToEnumString();

            return flowSteps
                   .Where(step => step.Review.Skip != 1)
                   .Where(step => step.IsStartStep == 1
                                  ? !IncludeSelf(step)
                                  : step.SortOrder < currentSortOrder
                                    && (!IncludeSelf(step) || step.ReviewMode != orReview))
                   .OrderBy(step => step.SortOrder)
                   .Select(step => new RejectStepDrop
                   {
                       StepId = step.Review.StepId,
                       StepName = step.Review.StepName,
                       ReviewUserNames = string.Join("、", step.Review.StepReviewUser
                                                                     .Select(user => string.IsNullOrEmpty(user.AgentUserName) ? user.ReviewUserName : user.AgentUserName)
                                                                     .Where(name => !string.IsNullOrEmpty(name))
                                                                     .Distinct()),
                   }).ToList();
        }

        #endregion

        #region 构建步骤审批人列表

        /// <summary>
        /// 查询申请人表单详情
        /// </summary>
        private async Task<ApplyFormDetail> GetApplyFormDetail(long formId)
        {
            return await _db.Queryable<FormInstanceEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<FormTypeEntity>((instance, formtype) => instance.FormTypeId == formtype.FormTypeId)
                            .InnerJoin<UserInfoEntity>((instance, formtype, user) => instance.ApplicantUserId == user.UserId)
                            .InnerJoin<DepartmentInfoEntity>((instance, formtype, user, dept) => user.DepartmentId == dept.DepartmentId)
                            .InnerJoin<DepartmentLevelEntity>((instance, formtype, user, dept, deptlevel) => dept.DepartmentLevelId == deptlevel.DepartmentLevelId)
                            .InnerJoin<PositionInfoEntity>((instance, formtype, user, dept, deptlevel, position) => user.PositionId == position.PositionId)
                            .Where((instance, formtype, user, dept, deptlevel, position) => instance.FormId == formId)
                            .Select((instance, formtype, user, dept, deptlevel, position) => new ApplyFormDetail
                            {
                                FormId = instance.FormId,
                                FormTypeId = instance.FormTypeId,
                                RuleId = instance.RuleId,
                                CurrentStepId = instance.CurrentStepId,
                                UserId = user.UserId,
                                DeptId = dept.DepartmentId,
                                DeptLevelSort = deptlevel.SortOrder,
                                PositionSort = position.SortOrder
                            }).FirstAsync();
        }

        /// <summary>
        /// 预载步骤链、步骤配置与组织架构资料，避免步骤循环内往返数据库
        /// </summary>
        private async Task<FlowContext> BuildFlowContext(ApplyFormDetail formDetail, int? maxSortOrder = null)
        {
            var ruleSteps = await _db.Queryable<WorkflowRuleStepEntity>()
                                     .With(SqlWith.NoLock)
                                     .Where(rule => rule.RuleId == formDetail.RuleId)
                                     .ToListAsync();

            var ruleSortMap = ruleSteps.ToDictionary(rule => rule.CurrentStepId, rule => rule.SortOrder);
            var stepIds = ruleSortMap.Keys.ToList();
            var stepInfos = await _db.Queryable<WorkflowStepEntity>()
                                     .With(SqlWith.NoLock)
                                     .Where(step => stepIds.Contains(step.StepId))
                                     .ToListAsync();

            // 只取需要解析审批人的步骤上出现的指派类型
            var assignStepIds = stepInfos.Where(step => step.IsStartStep != 1 && NeedResolveStep(step, ruleSortMap[step.StepId], maxSortOrder))
                                         .GroupBy(step => step.Assignment)
                                         .ToDictionary(group => group.Key, group => group.Select(step => step.StepId).ToList());

            var orgStepIds = AssignedStepIds(assignStepIds, Assignment.Org);
            var deptUserStepIds = AssignedStepIds(assignStepIds, Assignment.DeptUser);
            var functionStepIds = AssignedStepIds(assignStepIds, Assignment.OrgFunction);
            var userStepIds = AssignedStepIds(assignStepIds, Assignment.AssignedUser);
            var customStepIds = AssignedStepIds(assignStepIds, Assignment.Custom);
            var addReviewStepIds = AssignedStepIds(assignStepIds, Assignment.AddReview);

            // 组织架构指派使用申请人上级链。
            var applyParentDept = orgStepIds.Count == 0
                ? new List<DepartmentInfoEntity>()
                : await _db.Queryable<DepartmentInfoEntity>()
                           .With(SqlWith.NoLock)
                           .ToParentListAsync(dept => dept.ParentId, formDetail.DeptId);

            var functionConfigs = functionStepIds.Count == 0
                ? new List<WorkflowStepOrgFunctionEntity>()
                : await _db.Queryable<WorkflowStepOrgFunctionEntity>()
                    .Where(config => functionStepIds.Contains(config.StepId)).ToListAsync();
            var functionDepartments = await OrgFunctionResolver.Resolve(_db, formDetail.DeptId, functionConfigs);

            var orgConfigs = orgStepIds.Count == 0
                ? new List<WorkflowStepOrgEntity>()
                : await _db.Queryable<WorkflowStepOrgEntity>()
                           .With(SqlWith.NoLock)
                           .Where(steporg => orgStepIds.Contains(steporg.StepId))
                           .ToListAsync();

            var deptUserConfigs = deptUserStepIds.Count == 0
                ? new List<WorkflowStepDeptUserEntity>()
                : await _db.Queryable<WorkflowStepDeptUserEntity>()
                           .With(SqlWith.NoLock)
                           .Where(stepdeptuser => deptUserStepIds.Contains(stepdeptuser.StepId))
                           .ToListAsync();

            var userConfigs = userStepIds.Count == 0
                ? new List<WorkflowStepUserEntity>()
                : await _db.Queryable<WorkflowStepUserEntity>()
                           .With(SqlWith.NoLock)
                           .Where(stepuser => userStepIds.Contains(stepuser.StepId))
                           .ToListAsync();

            var customConfigs = customStepIds.Count == 0
                ? new List<WorkflowStepCustomEntity>()
                : await _db.Queryable<WorkflowStepCustomEntity>()
                           .With(SqlWith.NoLock)
                           .Where(stepcustom => customStepIds.Contains(stepcustom.StepId))
                           .ToListAsync();

            // 指定人需先取档案才能得到部门与职级
            var configUserIds = userConfigs.Select(config => config.UserId).Distinct().ToList();
            var users = configUserIds.Count == 0
                ? new List<UserInfoEntity>()
                : await _db.Queryable<UserInfoEntity>()
                           .With(SqlWith.NoLock)
                           .Where(user => configUserIds.Contains(user.UserId))
                           .ToListAsync();

            var deptIds = deptUserConfigs.Select(config => config.DepartmentId)
                                         .Concat(functionDepartments.Values.SelectMany(ids => ids))
                                         .Concat(users.Select(user => user.DepartmentId))
                                         .Distinct()
                                         .ToList();
            var depts = deptIds.Count == 0
                ? new List<DepartmentInfoEntity>()
                : await _db.Queryable<DepartmentInfoEntity>()
                           .With(SqlWith.NoLock)
                           .Where(dept => deptIds.Contains(dept.DepartmentId))
                           .ToListAsync();

            var deptLevels = await _db.Queryable<DepartmentLevelEntity>()
                                      .With(SqlWith.NoLock)
                                      .ToListAsync();
            var positions = await _db.Queryable<PositionInfoEntity>()
                                     .With(SqlWith.NoLock)
                                     .ToListAsync();

            // 加审顺序来自步骤规则，人员来自表单加审设定
            var addReviewConfigs = addReviewStepIds.Count == 0
                ? new List<WorkflowStepAddReviewEntity>()
                : await _db.Queryable<WorkflowStepAddReviewEntity>()
                           .With(SqlWith.NoLock)
                           .Where(stepaddreview => addReviewStepIds.Contains(stepaddreview.StepId))
                           .ToListAsync();

            var formAddReviews = addReviewConfigs.Count == 0
                ? new List<FormAddReviewEntity>()
                : await _db.Queryable<FormAddReviewEntity>()
                           .With(SqlWith.NoLock)
                           .Where(addreview => addreview.FormId == formDetail.FormId)
                           .ToListAsync();

            return new FlowContext
            {
                StepInfoMap = stepInfos.ToDictionary(step => step.StepId),
                NextStepMap = ruleSteps.ToDictionary(rule => rule.CurrentStepId, rule => rule.NextStepId),
                RuleStepSortMap = ruleSortMap,
                FirstStepId = ruleSteps.FirstOrDefault(rule => rule.SortOrder == 1)?.CurrentStepId,
                ApplyParentDept = applyParentDept,
                OrgFunctionConfigMap = functionConfigs.ToDictionary(config => config.StepId),
                OrgFunctionDepartments = functionDepartments,
                OrgConfigMap = orgConfigs.ToDictionary(config => config.StepId),
                DeptUserConfigMap = deptUserConfigs.ToDictionary(config => config.StepId),
                UserConfigMap = userConfigs.GroupBy(config => config.StepId)
                    .ToDictionary(group => group.Key, group => group.OrderBy(config => config.UserId).ToList()),
                CustomConfigMap = customConfigs.ToDictionary(config => config.StepId),
                DeptMap = depts.ToDictionary(dept => dept.DepartmentId),
                UserMap = users.ToDictionary(user => user.UserId),
                DeptLevelSortMap = deptLevels.ToDictionary(level => level.DepartmentLevelId, level => level.SortOrder),
                PositionSortMap = positions.ToDictionary(position => position.PositionId, position => position.SortOrder),
                AddReviewConfigMap = addReviewConfigs.ToDictionary(config => config.StepId),
                FormAddReviewMap = formAddReviews.GroupBy(addreview => addreview.SortOrder)
                                                 .ToDictionary(group => group.Key,
                                                               group => group.Select(addreview => addreview.UserId).Distinct().ToList()),
            };
        }

        private static List<long> AssignedStepIds(Dictionary<string, List<long>> assignStepIds, Assignment assignment)
        {
            return assignStepIds.TryGetValue(assignment.ToEnumString(), out var stepIds) ? stepIds : new List<long>();
        }

        /// <summary>
        /// 是否需要解析该步骤的审批人；限定排序上限时只解析起始步骤与其之前的步骤
        /// </summary>
        private static bool NeedResolveStep(WorkflowStepEntity stepInfo, int ruleSortOrder, int? maxSortOrder)
        {
            return maxSortOrder == null || stepInfo.IsStartStep == 1 || ruleSortOrder < maxSortOrder.Value;
        }

        /// <summary>
        /// 步骤在规则中的排序，不在规则内返回 null
        /// </summary>
        private async Task<int?> GetRuleStepSortOrder(long? ruleId, long stepId)
        {
            var ruleStep = await _db.Queryable<WorkflowRuleStepEntity>()
                                    .With(SqlWith.NoLock)
                                    .Where(rule => rule.RuleId == ruleId && rule.CurrentStepId == stepId)
                                    .FirstAsync();

            return ruleStep?.SortOrder;
        }

        /// <summary>
        /// 沿规则步骤链构建各步骤的审批人列表
        /// </summary>
        private async Task<List<StepFlowItem>> BuildStepReviewList(ApplyFormDetail formDetail, FlowContext context, int? maxSortOrder = null)
        {
            var requests = await CollectStepUserRequests(formDetail, context, maxSortOrder);
            await FillStepReviewUsers(formDetail, context, requests);

            return requests.Select(request => request.Item).ToList();
        }

        /// <summary>
        /// 沿步骤链收集取人条件（此阶段不查审批人）
        /// </summary>
        private async Task<List<StepUserRequest>> CollectStepUserRequests(ApplyFormDetail formDetail, FlowContext context, int? maxSortOrder)
        {
            bool isChinese = _lang.Locale == "zh-CN";
            var requests = new List<StepUserRequest>();
            var visited = new HashSet<long>();

            long? currentStepId = context.FirstStepId;
            while (currentStepId.HasValue && visited.Add(currentStepId.Value))
            {
                if (!context.StepInfoMap.TryGetValue(currentStepId.Value, out var stepInfo))
                {
                    break;
                }

                int ruleSortOrder = context.RuleStepSortMap[stepInfo.StepId];
                if (NeedResolveStep(stepInfo, ruleSortOrder, maxSortOrder))
                {
                    var stepReview = new StepReview
                    {
                        StepId = stepInfo.StepId,
                        StepName = isChinese ? stepInfo.StepNameCn : stepInfo.StepNameEn,
                    };

                    var request = await BuildStepUserRequest(formDetail, context, stepInfo, stepReview);
                    request.Item = new StepFlowItem
                    {
                        Review = stepReview,
                        SortOrder = ruleSortOrder,
                        IsStartStep = stepInfo.IsStartStep,
                        ReviewMode = stepInfo.ReviewMode,
                    };

                    requests.Add(request);
                }

                currentStepId = context.NextStepMap.TryGetValue(currentStepId.Value, out var nextStepId) ? nextStepId : null;
            }

            return requests;
        }

        /// <summary>
        /// 按指派类型确定审批人查询条件
        /// </summary>
        private async Task<StepUserRequest> BuildStepUserRequest(ApplyFormDetail formDetail, FlowContext context, WorkflowStepEntity stepInfo, StepReview stepReview)
        {
            var request = new StepUserRequest();

            if (stepInfo.IsStartStep == 1)
            {
                request.IsStart = true;
                return request;
            }

            request.SkipWhenEmpty = true;
            request.IsReview = stepInfo.ReviewMode == ReviewMode.Review.ToEnumString();

            if (stepInfo.Assignment == Assignment.Org.ToEnumString())
            {
                if (!context.OrgConfigMap.TryGetValue(stepInfo.StepId, out var orgInfo))
                {
                    return request;
                }

                int deptLevelSort = context.DeptLevelSort(orgInfo.DeptLeaveId);
                int positionSort = context.PositionSort(orgInfo.PositionId);

                if (formDetail.PositionSort <= positionSort)
                {
                    stepReview.Skip = 1;
                    return request;
                }

                request.Filter = ReviewUserFilter.Org;
                request.DeptLevelSort = deptLevelSort;
                request.PositionSort = positionSort;
                request.DowngradeFromApplicant = true;
                return request;
            }

            if (stepInfo.Assignment == Assignment.OrgFunction.ToEnumString())
            {
                request.AllowDowngrade = false;
                if (context.OrgFunctionConfigMap.TryGetValue(stepInfo.StepId, out var config)
                    && context.OrgFunctionDepartments.TryGetValue(stepInfo.StepId, out var departments))
                {
                    request.DepartmentCandidates = departments;
                    request.PositionSort = context.PositionSort(config.PositionId);
                }
                return request;
            }

            if (stepInfo.Assignment == Assignment.DeptUser.ToEnumString())
            {
                if (!context.DeptUserConfigMap.TryGetValue(stepInfo.StepId, out var deptUserInfo)
                    || !context.DeptMap.TryGetValue(deptUserInfo.DepartmentId, out var targetDept))
                {
                    return request;
                }

                request.Filter = ReviewUserFilter.Dept;
                request.DepartmentId = deptUserInfo.DepartmentId;
                request.PositionSort = context.PositionSort(deptUserInfo.PositionId);
                request.DeptLevelSort = context.DeptLevelSort(targetDept.DepartmentLevelId);
                return request;
            }

            if (stepInfo.Assignment == Assignment.AssignedUser.ToEnumString())
            {
                request.IsAssignedUser = true;
                request.IsReview = true; // 每名指定人员只取一个优先身份
                request.RequireReviewAuth = false;
                request.AllowDowngrade = false; // 下面按缺失人员分别降级
                request.Filter = ReviewUserFilter.User;
                if (context.UserConfigMap.TryGetValue(stepInfo.StepId, out var configs))
                    request.UserIds.AddRange(configs.Select(config => config.UserId).Distinct());
                return request;
            }

            if (stepInfo.Assignment == Assignment.Custom.ToEnumString())
            {
                if (!context.CustomConfigMap.TryGetValue(stepInfo.StepId, out var customInfo))
                {
                    stepReview.Skip = 1;
                    return request;
                }

                // 解析器定位到「部门 + 职级」角色，复用部门职级指派的取人方式
                var custom = await _personResolver.Resolve(customInfo.Guidance, formDetail.FormId);
                if (custom == null)
                {
                    stepReview.Skip = 1;
                    return request;
                }

                // 解析器点名人员：每人取最高优先级身份，单审取一人；不降级、不校验权限
                if (custom.UserIds.Count > 0)
                {
                    request.PickOneAcrossUsers = request.IsReview;
                    request.IsReview = true;
                    request.AllowDowngrade = false;
                    request.RequireReviewAuth = false;
                    request.Filter = ReviewUserFilter.User;
                    request.UserIds.AddRange(custom.UserIds);
                    return request;
                }

                request.Filter = ReviewUserFilter.Dept;
                request.DepartmentId = custom.DepartmentId;
                request.PositionSort = context.PositionSort(custom.PositionId);
                request.DeptLevelSort = context.DeptLevelSort(custom.DepartmentLevelId);
                return request;
            }

            if (stepInfo.Assignment == Assignment.AddReview.ToEnumString())
            {
                if (!context.AddReviewConfigMap.TryGetValue(stepInfo.StepId, out var addReviewInfo))
                {
                    stepReview.Skip = 1;
                    return request;
                }

                // 加审为点名指派：查不到即略过、不降级、不校验审批权限
                request.AllowDowngrade = false;
                request.IsReview = true;
                request.RequireReviewAuth = false;
                request.Filter = ReviewUserFilter.User;
                request.UserIds.AddRange(context.AddReviewUserIds(addReviewInfo.SortOrder));
                return request;
            }

            return request;
        }

        #endregion

        #region 批量取回步骤审批人员

        /// <summary>
        /// 取回并回填各步骤审批人：按指派类型分批查询，落空的再降级兜底
        /// </summary>
        private async Task FillStepReviewUsers(ApplyFormDetail formDetail, FlowContext context, List<StepUserRequest> requests)
        {
            await FillStartRequests(formDetail, requests);
            await FillOrgRequests(context, requests);
            await FillDeptRequests(requests);
            await FillUserRequests(requests);
            await FillAssignedUserDowngrades(context, requests);
            await FillDowngradeRequests(context, requests);

            // 自定义点名多人的单审步骤：只留身份优先级最高的一人（同优先级保留配置顺序）
            foreach (var request in requests.Where(request => request.PickOneAcrossUsers && request.Item.Review.StepReviewUser.Count > 1))
            {
                var first = request.Item.Review.StepReviewUser
                                   .OrderBy(user => ReviewUserSql.AppointmentPriority(user.AppointmentType))
                                   .First();
                request.Item.Review.StepReviewUser.RemoveAll(user => !ReferenceEquals(user, first));
            }

            // 按指派类型配置，无可用审批人时标记跳过
            foreach (var request in requests.Where(request => request.SkipWhenEmpty && request.Item.Review.StepReviewUser.Count == 0))
            {
                request.Item.Review.Skip = 1;
            }
        }

        /// <summary>
        /// 起始步骤：申请人一次查回共用
        /// </summary>
        private async Task FillStartRequests(ApplyFormDetail formDetail, List<StepUserRequest> requests)
        {
            var startRequests = requests.Where(request => request.IsStart).ToList();
            if (startRequests.Count == 0)
            {
                return;
            }

            var startUsers = await GetStartReviewUser(formDetail.UserId);

            foreach (var request in startRequests)
            {
                AppendReviewUsers(request, startUsers);
            }
        }

        /// <summary>
        /// 组织架构指派：(部门级别, 职级) 组合一次取回
        /// </summary>
        private async Task FillOrgRequests(FlowContext context, List<StepUserRequest> requests)
        {
            var orgRequests = requests.Where(request => request.Filter == ReviewUserFilter.Org).ToList();
            if (orgRequests.Count == 0)
            {
                return;
            }

            string parentDeptIds = JoinDeptIds(context.ApplyParentDept.Select(dept => dept.DepartmentId));
            if (string.IsNullOrEmpty(parentDeptIds))
            {
                return;
            }

            // 单审只取一笔、会审取全部，分批查询
            foreach (var group in orgRequests.GroupBy(request => request.IsReview))
            {
                var comboKeys = BuildComboKeys(group, request => (request.DeptLevelSort, request.PositionSort));
                string comboValues = string.Join(",", comboKeys.Select(combo => $"({combo.Value},{combo.Key.Item1},{combo.Key.Item2})"));

                var batch = await QueryExactReviewUsersBatch(ReviewUserFilter.Org, parentDeptIds, group.Key, comboValues);

                foreach (var request in group)
                {
                    AppendReviewUsers(request, batch, comboKeys[(request.DeptLevelSort, request.PositionSort)]);
                }
            }
        }

        /// <summary>
        /// 指定部门职级指派：(部门, 职级) 组合一次取回
        /// </summary>
        private async Task FillDeptRequests(List<StepUserRequest> requests)
        {
            var deptRequests = requests.Where(request => request.Filter == ReviewUserFilter.Dept
                || request.DepartmentCandidates.Count > 0);
            foreach (var group in deptRequests.GroupBy(request => request.IsReview))
            {
                var comboKeys = group.SelectMany(request => Candidates(request)
                        .Select(departmentId => (departmentId, request.PositionSort)))
                    .Distinct().Select((key, index) => (key, index))
                    .ToDictionary(item => item.key, item => item.index + 1);
                string comboValues = string.Join(",", comboKeys.Select(combo =>
                    $"({combo.Value},{AsBigInt(combo.Key.departmentId)},{combo.Key.PositionSort})"));
                var batch = await QueryExactReviewUsersBatch(ReviewUserFilter.Dept, string.Empty, group.Key, comboValues);

                foreach (var request in group)
                {
                    foreach (var departmentId in Candidates(request))
                    {
                        AppendReviewUsers(request, batch, comboKeys[(departmentId, request.PositionSort)]);
                        if (request.Item.Review.StepReviewUser.Count > 0) break;
                    }
                }
            }

            static List<long> Candidates(StepUserRequest request) =>
                request.DepartmentCandidates.Count > 0 ? request.DepartmentCandidates : [request.DepartmentId];
        }

        /// <summary>
        /// 指定人指派（含自定义、加审）：所有点名人员一次取回
        /// </summary>
        private async Task FillUserRequests(List<StepUserRequest> requests)
        {
            var userRequests = requests.Where(request => request.Filter == ReviewUserFilter.User && request.UserIds.Count > 0).ToList();
            if (userRequests.Count == 0)
            {
                return;
            }

            // 点名指派的权限条件不同，需分批查询
            foreach (var group in userRequests.GroupBy(request => (request.IsReview, request.RequireReviewAuth)))
            {
                var userIds = group.SelectMany(request => request.UserIds).Distinct().ToList();
                var comboKeys = userIds.Select((userId, index) => (userId, index))
                                       .ToDictionary(pair => pair.userId, pair => pair.index);
                string comboValues = string.Join(",", comboKeys.Select(combo => $"({combo.Value},{AsBigInt(combo.Key)})"));

                var batch = await QueryExactReviewUsersBatch(ReviewUserFilter.User, parentDeptIds: string.Empty, group.Key.IsReview, comboValues, group.Key.RequireReviewAuth);

                foreach (var request in group)
                {
                    // 加审多人按配置顺序回填
                    foreach (long userId in request.UserIds)
                    {
                        if (request.IsAssignedUser && (!batch.TryGetValue(comboKeys[userId], out var matches) || matches.Count == 0))
                            request.MissingUserIds.Add(userId);
                        AppendReviewUsers(request, batch, comboKeys[userId]);
                    }
                }
            }
        }

        /// <summary>
        /// 指定人员逐人降级，不因同一步其他人匹配成功而漏掉失效人员
        /// </summary>
        private async Task FillAssignedUserDowngrades(FlowContext context, List<StepUserRequest> requests)
        {
            var chainCache = new Dictionary<long, string>();
            var resultCache = new Dictionary<(long DeptId, int PositionSort, int DeptLevelSort), List<UserReview>>();
            foreach (var request in requests.Where(request => request.IsAssignedUser))
            {
                foreach (long userId in request.MissingUserIds)
                {
                    if (!context.UserMap.TryGetValue(userId, out var user)
                        || !context.DeptMap.TryGetValue(user.DepartmentId, out var dept))
                        continue;
                    var key = (user.DepartmentId, context.PositionSort(user.PositionId), context.DeptLevelSort(dept.DepartmentLevelId));
                    if (!resultCache.TryGetValue(key, out var users))
                    {
                        var chain = await GetParentDeptIds(user.DepartmentId, chainCache);
                        users = await FindDowngradeReviewUsers(chain, key.Item2, key.Item3, isReview: true);
                        resultCache[key] = users;
                    }
                    AppendReviewUsers(request, users);
                }
                var distinct = request.Item.Review.StepReviewUser
                    .DistinctBy(user => (user.ReviewUserId, user.AgentUserId, user.AppointmentType)).ToList();
                request.Item.Review.StepReviewUser.Clear();
                request.Item.Review.StepReviewUser.AddRange(distinct);
            }
        }

        /// <summary>
        /// 精确匹配落空的步骤降级兜底：相同条件只查一次
        /// </summary>
        private async Task FillDowngradeRequests(FlowContext context, List<StepUserRequest> requests)
        {
            var pending = requests.Where(request => (request.Filter.HasValue || request.DowngradeFromApplicant)
                                                    && request.AllowDowngrade
                                                    && request.Item.Review.StepReviewUser.Count == 0)
                                  .ToList();
            if (pending.Count == 0)
            {
                return;
            }

            string applicantDeptIds = JoinDeptIds(context.ApplyParentDept.Select(dept => dept.DepartmentId));
            var deptChainCache = new Dictionary<long, string>();
            var downgradeCache = new Dictionary<string, List<UserReview>>();

            foreach (var request in pending)
            {
                string parentDeptIds = request.DowngradeFromApplicant
                    ? applicantDeptIds
                    : await GetParentDeptIds(request.DepartmentId, deptChainCache);

                string cacheKey = $"{parentDeptIds}|{request.PositionSort}|{request.DeptLevelSort}|{request.IsReview}|{request.Filter}";
                if (!downgradeCache.TryGetValue(cacheKey, out var downgradeUsers))
                {
                    downgradeUsers = await FindDowngradeReviewUsers(parentDeptIds, request.PositionSort, request.DeptLevelSort, request.IsReview, departmentFirst: request.Filter == ReviewUserFilter.Org);
                    downgradeCache[cacheKey] = downgradeUsers;
                }

                AppendReviewUsers(request, downgradeUsers);
            }
        }

        /// <summary>
        /// 条件组合去重编号，编号即 SQL 带回的 ComboKey
        /// </summary>
        private static Dictionary<TCombo, int> BuildComboKeys<TCombo>(IEnumerable<StepUserRequest> requests, Func<StepUserRequest, TCombo> selector) where TCombo : notnull
        {
            return requests.Select(selector)
                           .Distinct()
                           .Select((combo, index) => (combo, index))
                           .ToDictionary(pair => pair.combo, pair => pair.index);
        }

        private static void AppendReviewUsers(StepUserRequest request, Dictionary<int, List<UserReview>> batch, int comboKey)
        {
            if (batch.TryGetValue(comboKey, out var userReview))
            {
                AppendReviewUsers(request, userReview);
            }
        }

        /// <summary>
        /// 回填时复制一份，避免步骤间审批状态互相覆盖
        /// </summary>
        private static void AppendReviewUsers(StepUserRequest request, List<UserReview> userReview)
        {
            request.Item.Review.StepReviewUser.AddRange(userReview.Select(user => new UserReview
            {
                ReviewUserId = user.ReviewUserId,
                ReviewUserName = user.ReviewUserName,
                AgentUserId = user.AgentUserId,
                AgentUserName = user.AgentUserName,
                AppointmentType = user.AppointmentType,
                AppointmentTypeName = user.AppointmentTypeName,
                BaseAppointmentType = user.BaseAppointmentType,
                BaseAppointmentTypeName = user.BaseAppointmentTypeName,
                Result = user.Result,
            }));
        }

        /// <summary>
        /// 取目标部门的上级部门链（含自身），带缓存
        /// </summary>
        private async Task<string> GetParentDeptIds(long departmentId, Dictionary<long, string> cache)
        {
            if (cache.TryGetValue(departmentId, out var cached))
            {
                return cached;
            }

            var parentDept = await _db.Queryable<DepartmentInfoEntity>()
                                      .With(SqlWith.NoLock)
                                      .ToParentListAsync(parent => parent.ParentId, departmentId);

            string parentDeptIds = JoinDeptIds(parentDept.Select(parent => parent.DepartmentId));
            cache[departmentId] = parentDeptIds;

            return parentDeptIds;
        }

        /// <summary>
        /// 步骤取人条件，批量查询后回填
        /// </summary>
        private sealed class StepUserRequest
        {
            /// <summary>
            /// 步骤审批信息（审批人待回填）
            /// </summary>
            public StepFlowItem Item { get; set; } = new StepFlowItem();

            /// <summary>
            /// 是否起始步骤（取申请人本人）
            /// </summary>
            public bool IsStart { get; set; }

            /// <summary>
            /// 取人过滤方式，为空表示该步骤无需查询
            /// </summary>
            public ReviewUserFilter? Filter { get; set; }

            /// <summary>
            /// 是否单审（只取身份优先级最高的一笔）
            /// </summary>
            public bool IsReview { get; set; }

            public bool IsAssignedUser { get; set; }

            public List<long> MissingUserIds { get; set; } = new List<long>();

            /// <summary>
            /// 是否校验审批权限（指定人、自定义点名及加审免校验）
            /// </summary>
            public bool RequireReviewAuth { get; set; } = true;

            /// <summary>
            /// 查不到人时是否标记步骤跳过
            /// </summary>
            public bool SkipWhenEmpty { get; set; }

            /// <summary>
            /// 精确匹配落空时是否自动降级
            /// </summary>
            public bool AllowDowngrade { get; set; } = true;

            /// <summary>
            /// 点名多人时是否只取其中身份优先级最高的一人（自定义点名的单审步骤）
            /// </summary>
            public bool PickOneAcrossUsers { get; set; }

            /// <summary>
            /// 沿申请人部门链自动指派
            /// </summary>
            public bool DowngradeFromApplicant { get; set; }

            /// <summary>
            /// 点名的审批人（指定人 / 自定义点名 / 加审）
            /// </summary>
            public List<long> UserIds { get; set; } = new List<long>();

            /// <summary>
            /// 目标部门（指定部门职级过滤 / 降级起点）
            /// </summary>
            public long DepartmentId { get; set; }

            public List<long> DepartmentCandidates { get; set; } = new();

            /// <summary>
            /// 目标职级排序（过滤 / 降级起点）
            /// </summary>
            public int PositionSort { get; set; }

            /// <summary>
            /// 目标部门级别排序（过滤 / 降级起点）
            /// </summary>
            public int DeptLevelSort { get; set; }
        }

        #endregion

        #region 查询各指派类型审批人员

        /// <summary>
        /// 查询起始步骤审批人员
        /// </summary>
        public async Task<List<UserReview>> GetStartReviewUser(long applicantUserId)
        {
            bool isChinese = _lang.Locale == "zh-CN";
            string userNameCol = isChinese ? "[user].UserNameCn" : "[user].UserNameEn";
            string agentNameCol = isChinese ? "agentusers.UserNameCn" : "agentusers.UserNameEn";
            string dicNameCol = isChinese ? "dic.DicNameCn" : "dic.DicNameEn";

            var (actual, agent, _, _, _, _, _, _) = ReviewUserSql.AppointmentEnumStrings();

            #region SQL

            string sql = $@"
            SELECT
                [user].UserId AS ReviewUserId,
                {userNameCol} AS ReviewUserName,
                agentusers.UserId AS AgentUserId,
                {agentNameCol} AS AgentUserName,
                CASE
                    WHEN agent.AgentUserId IS NOT NULL THEN @Agent
                    ELSE @Actual
                END AS AppointmentType,
                CASE
                    WHEN agent.AgentUserId IS NOT NULL
                        THEN (
                            SELECT {dicNameCol}
                            FROM Basic.DictionaryInfo dic
                            WHERE dic.DicType = 'AppointmentType'
                              AND dic.DicCode = @Agent
                        )
                    ELSE (
                        SELECT {dicNameCol}
                        FROM Basic.DictionaryInfo dic
                        WHERE dic.DicType = 'AppointmentType'
                          AND dic.DicCode = @Actual
                    )
                END AS AppointmentTypeName,
                @Actual AS BaseAppointmentType,
                (
                    SELECT {dicNameCol}
                    FROM Basic.DictionaryInfo dic
                    WHERE dic.DicType = 'AppointmentType'
                      AND dic.DicCode = @Actual
                ) AS BaseAppointmentTypeName
            FROM
                Basic.UserInfo [user]
            LEFT JOIN Basic.UserAgent agent
                ON [user].UserId = agent.SubstituteUserId
               AND agent.StartTime <= @Now
               AND agent.EndTime > @Now
            LEFT JOIN Basic.UserInfo agentusers
                ON agent.AgentUserId = agentusers.UserId
            WHERE
                [user].UserId = @ApplicantUserId";

            #endregion

            var result = await _db.Ado.SqlQueryAsync<UserReview>(sql, new[]
            {
                new SugarParameter("@ApplicantUserId", applicantUserId),
                new SugarParameter("@Now", DateTime.Now),
                new SugarParameter("@Actual", actual),
                new SugarParameter("@Agent", agent),
            });

            return result ?? new List<UserReview>();
        }

        /// <summary>
        /// 拼接部门Id；雪花 Id 需显式转 bigint，否则比较列被隐式转换走不了索引
        /// </summary>
        private static string JoinDeptIds(IEnumerable<long> deptIds) => string.Join(",", deptIds.Select(AsBigInt));

        private static string AsBigInt(long value) => $"CAST({value} AS BIGINT)";

        /// <summary>
        /// 批量精确匹配查询审批人，按 ComboKey 归属回各条件组
        /// </summary>
        private async Task<Dictionary<int, List<UserReview>>> QueryExactReviewUsersBatch(ReviewUserFilter filter, string parentDeptIds, bool isReview, string comboValues, bool requireReviewAuth = true)
        {
            var (actual, agent, concurrent, concurrentAgent, _, _, _, _) = ReviewUserSql.AppointmentEnumStrings();

            string sql = ReviewUserSql.ExactBatchSql(Projection, filter, parentDeptIds, comboValues, isReview, requireReviewAuth);

            var result = await _db.Ado.SqlQueryAsync<BatchUserReview>(sql, new[]
            {
                new SugarParameter("@Now", DateTime.Now),
                new SugarParameter("@Actual", actual),
                new SugarParameter("@Agent", agent),
                new SugarParameter("@Concurrent", concurrent),
                new SugarParameter("@ConcurrentAgent", concurrentAgent),
            });

            return (result ?? new List<BatchUserReview>())
                   .GroupBy(user => user.ComboKey)
                   .ToDictionary(group => group.Key, group => group.Cast<UserReview>().ToList());
        }

        /// <summary>
        /// 查询自动指派人员，组织架构优先提高职级，再提高部门级别
        /// </summary>
        private async Task<List<UserReview>> FindDowngradeReviewUsers(string parentDeptIds, int fromPositionSort, int fromDeptLevelSort, bool isReview, bool departmentFirst = false)
        {
            // 组织架构在提高部门级别后，从配置职级重新查找。
            int maxPositionSort = departmentFirst ? fromPositionSort : fromPositionSort - 1;
            if (maxPositionSort < 1 || fromDeptLevelSort < 1 || string.IsNullOrEmpty(parentDeptIds))
            {
                return new List<UserReview>();
            }

            var (_, _, _, _, autoActual, autoAgent, autoConcurrent, autoConcurrentAgent) = ReviewUserSql.AppointmentEnumStrings();

            string sql = ReviewUserSql.AutoRankedSql(
                Projection,
                parentDeptIds,
                topN: isReview ? "TOP 1" : "",
                orderBy: ReviewUserSql.BuildOrderBy(isReview, isAuto: true), departmentFirst: departmentFirst);

            var result = await _db.Ado.SqlQueryAsync<UserReview>(sql, new[]
            {
                new SugarParameter("@Now", DateTime.Now),
                new SugarParameter("@MaxPositionSort", maxPositionSort),
                new SugarParameter("@MaxDeptLevelSort", fromDeptLevelSort),
                new SugarParameter("@AutoActual", autoActual),
                new SugarParameter("@AutoAgent", autoAgent),
                new SugarParameter("@AutoConcurrent", autoConcurrent),
                new SugarParameter("@AutoConcurrentAgent", autoConcurrentAgent),
            });

            return result ?? new List<UserReview>();
        }

        #endregion

        #region 查询审批结果

        /// <summary>
        /// 回填交接后的实际审批人员
        /// </summary>
        private async Task<HashSet<(long StepId, long UserId)>> ApplyHandoverSnapshots(ApplyFormDetail form,
            FlowContext context, List<StepReview> steps, List<FormReviewRecordEntity> records, DateTime? roundStart)
        {
            var handovers = await _db.Queryable<FormReviewHandoverEntity>()
                                     .Where(log => log.FormId == form.FormId)
                                     .ToListAsync();
            var pendingTasks = await _db.Queryable<PendingReviewEntity>()
                                        .Where(task => task.FormId == form.FormId)
                                        .ToListAsync();

            // 获取待审批人的有效代理。
            var pendingUserIds = pendingTasks.Select(task => task.ReviewUserId).Distinct().ToList();
            var now = DateTime.Now;
            var agents = await _db.Queryable<UserAgentEntity>()
                                  .Where(agent => pendingUserIds.Contains(agent.SubstituteUserId) &&
                                      agent.StartTime <= now && agent.EndTime > now)
                                  .ToListAsync();

            var userIds = pendingUserIds
                .Concat(records.Select(record => record.OriginalUserId))
                .Concat(records.Select(record => record.OperationUserId))
                .Concat(agents.Select(agent => agent.AgentUserId))
                .Distinct()
                .ToList();
            var users = await _db.Queryable<UserInfoEntity>()
                                 .Where(user => userIds.Contains(user.UserId))
                                 .ToListAsync();
            var userMap = users.ToDictionary(user => user.UserId);

            var dictionaries = await _db.Queryable<DictionaryInfoEntity>()
                                        .Where(dic => dic.DicType == "AppointmentType")
                                        .ToListAsync();
            bool isChinese = _lang.Locale == "zh-CN";
            var appointmentNames = dictionaries
                .GroupBy(dic => dic.DicCode)
                .ToDictionary(group => group.Key,
                    group => isChinese ? group.First().DicNameCn : group.First().DicNameEn);

            // 起始步骤仍展示申请人。
            var reviewSteps = steps
                .Where(step => context.StepInfoMap.TryGetValue(step.StepId, out var info) && info.IsStartStep == 0)
                .ToList();

            return ReviewHandoverSnapshot.Apply(
                form.CurrentStepId, context.RuleStepSortMap, reviewSteps,
                handovers, pendingTasks, records, userMap, agents,
                appointmentNames, isChinese, roundStart);
        }

        /// <summary>
        /// 按审批记录填充各步骤人员的审批状态（纯内存计算）
        /// </summary>
        private static void FillUserReviewResult(long? currentStepId, Dictionary<long, int> stepOrderMap, List<StepReview> reviewFlow, List<FormReviewRecordEntity> effectiveRecords)
        {
            // 传入的已排除撤回前作废记录：驳回按时间倒序，核准按步骤分组
            var rejectRecords = effectiveRecords
                                .Where(record => record.ReviewResult == ReviewResult.Reject.ToEnumString())
                                .OrderByDescending(record => record.ReviewDateTime)
                                .ToList();

            var approvesByStep = effectiveRecords
                                 .Where(record => record.ReviewResult == ReviewResult.Approve.ToEnumString())
                                 .ToLookup(record => record.StepId);

            foreach (var flow in reviewFlow)
            {
                if (flow.Skip == 1)
                {
                    continue;
                }

                stepOrderMap.TryGetValue(flow.StepId, out int targetStepOrder);

                // 影响本步骤的最后一次驳回
                var lastRejectAffectingThisStep = rejectRecords.FirstOrDefault(record =>
                {
                    if (!record.RejectStepId.HasValue)
                    {
                        return true;
                    }

                    stepOrderMap.TryGetValue(record.RejectStepId.Value, out int rejectTargetOrder);

                    return rejectTargetOrder <= targetStepOrder;
                });

                DateTime? validAfter = lastRejectAffectingThisStep?.ReviewDateTime;

                bool isCurrentStep = currentStepId == flow.StepId;

                var stepApproves = approvesByStep[flow.StepId]
                                   .Where(record => validAfter == null || record.ReviewDateTime > validAfter.Value)
                                   .ToList();

                // 按人匹配核准记录，未完成的步骤不能整体标记核准
                foreach (var user in flow.StepReviewUser)
                {
                    bool userHasApproved = stepApproves.Any(record => record.OriginalUserId == user.ReviewUserId);

                    user.Result = userHasApproved
                        ? ReviewStatus.Approve.ToEnumString()
                        : isCurrentStep
                            ? ReviewStatus.UnderReview.ToEnumString()
                            : ReviewStatus.Unsigned.ToEnumString();
                }
            }
        }

        #endregion
    }
}
