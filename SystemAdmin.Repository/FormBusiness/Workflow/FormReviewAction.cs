using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormOperate.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Upsert;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewAction.Dto;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewFlow.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 表单签核、驳回、撤回
    /// </summary>
    public class FormReviewAction
    {
        private readonly CurrentUser _loginuser;
        private readonly SqlSugarScope _db;
        private readonly WorkflowCustomResolver _personResolver;
        private readonly WorkflowStepCompletion _stepcomletion;
        private readonly LocalizationService _localization;
        private readonly string _form = "FormBusiness.Forms.";

        public FormReviewAction(
            CurrentUser loginuser,
            SqlSugarScope db,
            WorkflowCustomResolver personResolver,
            WorkflowStepCompletion stepcomletion,
            LocalizationService localization)
        {
            _loginuser = loginuser;
            _db = db;
            _personResolver = personResolver;
            _stepcomletion = stepcomletion;
            _localization = localization;
        }

        #region 表单核准

        /// <summary>
        /// 表单核准
        /// </summary>
        /// <returns>Code=200 时 Data=false 表示核准后停在含当前操作人且未自动签核的步骤，需再次手动签核；否则为 true</returns>
        public async Task<Result<bool>> FromApprove(ApproveForm approveForm)
        {
            long formId = long.Parse(approveForm.FormId);
            var (stepInfo, ruleId) = await GetCurrentStepInfo(formId);
            if (stepInfo == null)
            {
                return Result<bool>.Failure(400, _localization.ReturnMsg($"{_form}ReviewAlreadyHandled"));
            }

            // 手动核准
            var processResult = await ProcessApprove(formId, stepInfo, ReviewType.Manual, approveForm.Comment);
            if (processResult.Code != 200)
            {
                return processResult;
            }

            // 会审尚有其他人未签，不推进流程
            if (processResult.Data)
            {
                return Result<bool>.Ok(true);
            }

            // 步骤完成后执行业务 Guidance
            var guidanceResult = await ExecuteStepGuidance(formId);
            if (guidanceResult.Code != 200)
            {
                return guidanceResult;
            }

            var nextStep = await GetNextStep(ruleId, stepInfo.StepId);

            if (nextStep.NextStepId == null)
            {
                await ApproveForm(formId);
                return Result<bool>.Ok(true);
            }

            await AdvanceCurrentStep(formId, nextStep.NextStepId);

            // 按刚完成步骤的配置自动核准下一步
            return await AutoApprove(formId, nextStep.HistoryAutomatic);
        }

        /// <summary>
        /// 手动核准
        /// </summary>
        /// <returns>Code=200 时 Data=true 表示当前步骤还有剩余待审批人</returns>
        public async Task<Result<bool>> ProcessApprove(long formId, WorkflowStepEntity stepInfo, ReviewType reviewType, string? comment)
        {
            var selfAppointments = await GetSelfReviewAppointments(formId, stepInfo);

            // 自定义、加审可能找不到人
            if (selfAppointments.Count > 0)
            {
                // 登录用户可能是代理人，取其归属人
                long selfOriginalUserId = await GetSelfPendingOriginalUserId(formId, stepInfo.StepId);

                // 待签一次性消费：本步骤还有待签却没有本人的，说明已被另一个页面签掉
                var claimed = await ClaimPendingReview(formId, stepInfo.StepId);
                if (claimed is { Count: 0 })
                {
                    return Result<bool>.Failure(400, _localization.ReturnMsg($"{_form}ReviewAlreadyHandled"));
                }

                selfAppointments = KeepClaimedAppointments(selfAppointments, claimed);

                await ApproveStepByMode(formId, stepInfo, selfOriginalUserId, selfAppointments, comment, reviewType, _loginuser.UserId);

                await _db.Updateable<FormInstanceEntity>()
                         .SetColumns(instance => instance.FormStatus == FormStatus.UnderReview.ToEnumString())
                         .Where(instance => instance.FormId == formId)
                         .ExecuteCommandAsync();

                // 每有一人完成签核即执行过程导向 Guidance，不等待会签其余人员
                var processGuidanceResult = await ExecuteStepProcessGuidance(formId);
                if (processGuidanceResult.Code != 200)
                {
                    return processGuidanceResult;
                }
            }

            return Result<bool>.Ok(await HasPendingReview(formId, stepInfo.StepId));
        }

        /// <summary>
        /// 自动核准后续步骤
        /// </summary>
        /// <param name="formId"></param>
        /// <param name="historyAutomatic">上一步是否开启历史自动审批（1是 0否）</param>
        /// <returns>Data=false 表示当前操作人仍需手动签核</returns>
        public async Task<Result<bool>> AutoApprove(long formId, int historyAutomatic)
        {
            while (true)
            {
                var (stepInfo, ruleId) = await GetCurrentStepInfo(formId);

                // 已核准/已作废，没有可自动签核的步骤
                if (stepInfo == null)
                {
                    return Result<bool>.Ok(true);
                }

                // 当前步骤的规则配置
                var currentRuleStep = await GetNextStep(ruleId, stepInfo.StepId);

                bool hasReviewers = await EnsurePendingReviewExists(formId, stepInfo.StepId, stepInfo);
                bool shouldSkip = stepInfo.Assignment == Assignment.OrgFunction.ToEnumString()
                    ? !hasReviewers
                    : await ShouldSkipStep(formId, stepInfo);

                if (shouldSkip)
                {
                    await DeletePendingReview(formId, stepInfo.StepId);

                    // 跳过也视为完成，仍执行 Guidance
                    var skippedGuidanceResult = await ExecuteStepGuidance(formId);
                    if (skippedGuidanceResult.Code != 200)
                    {
                        return skippedGuidanceResult;
                    }

                    if (currentRuleStep.NextStepId == null)
                    {
                        await ApproveForm(formId);

                        return Result<bool>.Ok(true);
                    }

                    await AdvanceCurrentStep(formId, currentRuleStep.NextStepId);
                    continue;
                }

                bool stepCompleted = false;

                // 历史自动审批
                if (historyAutomatic == 1)
                {
                    var historyResult = await HistoryAutoApprove(formId, stepInfo);
                    if (historyResult.Code != 200)
                    {
                        return historyResult;
                    }

                    stepCompleted = historyResult.Data;
                }

                if (!stepCompleted)
                {
                    long selfPendingUserId = await GetSelfPendingOriginalUserId(formId, stepInfo.StepId);

                    // 后续步骤无需当前操作人签核
                    if (selfPendingUserId == 0)
                    {
                        return Result<bool>.Ok(true);
                    }

                    // 当前操作人仍需手动签核
                    return Result<bool>.Ok(false);
                }

                var guidanceResult = await ExecuteStepGuidance(formId);
                if (guidanceResult.Code != 200)
                {
                    return guidanceResult;
                }

                if (currentRuleStep.NextStepId == null)
                {
                    await ApproveForm(formId);

                    return Result<bool>.Ok(true);
                }

                // 按本步骤配置继续自动核准
                historyAutomatic = currentRuleStep.HistoryAutomatic;
                await AdvanceCurrentStep(formId, currentRuleStep.NextStepId);
            }
        }

        /// <summary>
        /// 历史自动审批：待签人与本轮人工核准记录有交集（含代理人）则自动签核
        /// </summary>
        /// <returns>Data=true 表示本步骤已无待签</returns>
        private async Task<Result<bool>> HistoryAutoApprove(long formId, WorkflowStepEntity stepInfo)
        {
            var pendings = await _db.Queryable<PendingReviewEntity>()
                                    .With(SqlWith.UpdLock)
                                    .Where(pending => pending.FormId == formId && pending.StepId == stepInfo.StepId)
                                    .ToListAsync();

            if (pendings.Count == 0)
            {
                return Result<bool>.Ok(false);
            }

            var historyUserIds = await GetHistoryApprovalUserIds(formId);
            if (historyUserIds.Count == 0)
            {
                return Result<bool>.Ok(false);
            }

            // 待签归属人的当前有效代理人
            var ownerIds = pendings.Select(pending => pending.ReviewUserId).Distinct().ToList();
            var agents = await _db.Queryable<UserAgentEntity>()
                                  .With(SqlWith.NoLock)
                                  .Where(agent => ownerIds.Contains(agent.SubstituteUserId) &&
                                                  agent.StartTime <= DateTime.Now &&
                                                  agent.EndTime > DateTime.Now)
                                  .OrderBy(agent => agent.AgentUserId)
                                  .ToListAsync();

            var agentMap = agents.GroupBy(agent => agent.SubstituteUserId)
                                 .ToDictionary(group => group.Key, group => group.Select(agent => agent.AgentUserId).Distinct().ToList());

            var matched = new List<(PendingReviewEntity Pending, UserAppointment Appointment)>();
            foreach (var pending in pendings.GroupBy(item => item.ReviewUserId).Select(group => group.First()))
            {
                if (historyUserIds.Contains(pending.ReviewUserId))
                {
                    matched.Add((pending, new UserAppointment
                    {
                        ReviewUserId = pending.ReviewUserId,
                        AppointmentType = pending.AppointmentType,
                    }));
                    continue;
                }

                long agentUserId = 0;
                if (agentMap.TryGetValue(pending.ReviewUserId, out var agentIds))
                {
                    foreach (var id in agentIds)
                    {
                        if (historyUserIds.Contains(id))
                        {
                            agentUserId = id;
                            break;
                        }
                    }
                }

                if (agentUserId != 0)
                {
                    matched.Add((pending, new UserAppointment
                    {
                        ReviewUserId = pending.ReviewUserId,
                        AgentUserId = agentUserId,
                        AppointmentType = pending.AppointmentType.ToAgentAppointment(),
                    }));
                }
            }

            if (matched.Count == 0)
            {
                return Result<bool>.Ok(false);
            }

            // 会审签核所有命中者，单审/或审只签一人
            var targets = stepInfo.ReviewMode == ReviewMode.AndReview.ToEnumString()
                ? matched
                : matched.Take(1).ToList();

            foreach (var (pending, appointment) in targets)
            {
                long operatorUserId = appointment.AgentUserId ?? appointment.ReviewUserId;

                await ApproveStepByMode(formId, stepInfo, pending.ReviewUserId, new List<UserAppointment> { appointment }, string.Empty, ReviewType.Automatic, operatorUserId);
            }

            // 执行过程导向 Guidance
            var processGuidanceResult = await ExecuteStepProcessGuidance(formId);
            if (processGuidanceResult.Code != 200)
            {
                return processGuidanceResult;
            }

            return Result<bool>.Ok(!await HasPendingReview(formId, stepInfo.StepId));
        }

        /// <summary>
        /// 本轮（最后一次撤回或驳回之后）人工核准过的审批人，含归属人与实际操作人
        /// </summary>
        private async Task<HashSet<long>> GetHistoryApprovalUserIds(long formId)
        {
            var records = await _db.Queryable<FormReviewRecordEntity>()
                                   .With(SqlWith.NoLock)
                                   .Where(record => record.FormId == formId)
                                   .Select(record => new FormReviewRecordEntity
                                   {
                                       ReviewResult = record.ReviewResult,
                                       ReviewType = record.ReviewType,
                                       OriginalUserId = record.OriginalUserId,
                                       OperationUserId = record.OperationUserId,
                                       ReviewDateTime = record.ReviewDateTime,
                                   }).ToListAsync();

            string reject = ReviewResult.Reject.ToEnumString();
            string approve = ReviewResult.Approve.ToEnumString();
            string manual = ReviewType.Manual.ToEnumString();

            // 撤回作废此前的记录；有驳回则以最晚驳回为起点
            DateTime? roundStart = ReviewRound.Start(records.Select(record => (record.ReviewResult, record.ReviewDateTime)));
            DateTime? lastReject = records.Where(record => record.ReviewResult == reject)
                                          .Select(record => (DateTime?)record.ReviewDateTime)
                                          .Max();
            if (lastReject.HasValue && (roundStart == null || lastReject.Value > roundStart.Value))
            {
                roundStart = lastReject;
            }

            return records.Where(record => record.ReviewResult == approve
                                        && record.ReviewType == manual
                                        && ReviewRound.IsEffective(record.ReviewDateTime, roundStart))
                          .SelectMany(record => new[] { record.OriginalUserId, record.OperationUserId })
                          .ToHashSet();
        }


        /// <summary>
        /// 按审批方式（单审/或审/会审）落当前操作人的核准记录并清理待审批人
        /// </summary>
        private async Task ApproveStepByMode(long formId, WorkflowStepEntity stepInfo, long selfOriginalUserId, List<UserAppointment> selfAppointments, string? comment, ReviewType reviewType, long operatorUserId)
        {
            string reviewMode = stepInfo.ReviewMode;

            if (reviewMode == ReviewMode.Review.ToEnumString())
            {
                await DeletePendingReview(formId, stepInfo.StepId);

                await InsertReviewRecords(formId, stepInfo.StepId, ReviewResult.Approve, null, selfAppointments, comment, reviewType, operatorUserId);
            }
            else if (reviewMode == ReviewMode.OrReview.ToEnumString())
            {
                // 或审：一人签核即完成，其余待审批人补自动核准记录
                var otherPendings = await _db.Queryable<PendingReviewEntity>()
                                             .With(SqlWith.NoLock)
                                             .Where(pending =>
                                                 pending.FormId == formId &&
                                                 pending.StepId == stepInfo.StepId &&
                                                 pending.ReviewUserId != selfOriginalUserId)
                                             .ToListAsync();

                await DeletePendingReview(formId, stepInfo.StepId);

                await InsertReviewRecords(formId, stepInfo.StepId, ReviewResult.Approve, null, selfAppointments, comment, reviewType, operatorUserId);

                if (otherPendings.Count > 0)
                {
                    foreach (var otherUserPendings in otherPendings.GroupBy(pending => pending.ReviewUserId))
                    {
                        long otherUserId = otherUserPendings.Key;
                        // 按本次实际待签补记录；交接后不能重新按配置找回原审批人。
                        var otherAppointments = otherUserPendings.Select(pending => new UserAppointment
                        {
                            ReviewUserId = pending.ReviewUserId,
                            AppointmentType = pending.AppointmentType,
                        }).DistinctBy(user => (user.ReviewUserId, user.AppointmentType)).ToList();

                        await InsertReviewRecords(formId, stepInfo.StepId, ReviewResult.Approve, null, otherAppointments, string.Empty, ReviewType.Automatic, otherUserId);
                    }
                }
            }
            else if (reviewMode == ReviewMode.AndReview.ToEnumString())
            {
                // 会审：其余审批人继续等待。
                await DeletePendingReview(formId, stepInfo.StepId, selfOriginalUserId);

                await InsertReviewRecords(formId, stepInfo.StepId, ReviewResult.Approve, null, selfAppointments, comment, reviewType, operatorUserId);
            }
        }

        #endregion

        #region 待审批人操作

        /// <summary>
        /// 初始化指定步骤的待审批人
        /// </summary>
        public async Task<bool> EnsurePendingReviewExists(long formId, long stepId, WorkflowStepEntity? stepInfo = null)
        {
            bool hasPending = await HasPendingReview(formId, stepId);
            if (hasPending)
            {
                return true;
            }

            // 调用方已取得步骤时直接复用
            stepInfo ??= await _db.Queryable<WorkflowStepEntity>()
                                  .Where(step => step.StepId == stepId)
                                  .FirstAsync();

            var reviewUser = await GetActualConStepReviewUser(formId, stepInfo);
            if (reviewUser.Count == 0) return false;

            // 始终存实/兼归属人
            var pendingRecords = reviewUser
                                 .Select(review => new PendingReviewEntity
                                 {
                                     FormId = formId,
                                     StepId = stepId,
                                     ReviewUserId = review.ReviewUserId,
                                     AppointmentType = review.AppointmentType,
                                 }).ToList();
            await _db.Insertable(pendingRecords).ExecuteCommandAsync();
            return true;
        }

        /// <summary>
        /// 取本人签核身份；已生成待签时由 GetStepReviewUser 统一按待签解析。
        /// </summary>
        private Task<List<UserAppointment>> GetSelfReviewAppointments(long formId, WorkflowStepEntity stepInfo)
            => GetStepReviewUser(formId, stepInfo, _loginuser.UserId);

        /// <summary>
        /// 取登录用户在待审批人中对应的归属人 UserId，无匹配返回 0
        /// </summary>
        private async Task<long> GetSelfPendingOriginalUserId(long formId, long stepId)
        {
            return await _db.Queryable<PendingReviewEntity>()
                            .With(SqlWith.NoLock)
                            .LeftJoin<UserAgentEntity>((pending, agent) =>
                                pending.ReviewUserId == agent.SubstituteUserId &&
                                agent.StartTime <= DateTime.Now &&
                                agent.EndTime > DateTime.Now)
                            .Where((pending, agent) =>
                                pending.FormId == formId &&
                                pending.StepId == stepId &&
                                (pending.ReviewUserId == _loginuser.UserId ||
                                 agent.AgentUserId == _loginuser.UserId))
                            .Select((pending, agent) => pending.ReviewUserId)
                            .FirstAsync();
        }

        /// <summary>
        /// 删除步骤待审批人；传入 reviewUserId 时只删除该归属人的记录
        /// </summary>
        private async Task<int> DeletePendingReview(long formId, long stepId, long? reviewUserId = null)
        {
            var deleteable = _db.Deleteable<PendingReviewEntity>()
                                .Where(pending => pending.FormId == formId && pending.StepId == stepId);

            if (reviewUserId.HasValue)
            {
                deleteable = deleteable.Where(pending => pending.ReviewUserId == reviewUserId.Value);
            }

            return await deleteable.ExecuteCommandAsync();
        }

        /// <summary>
        /// 一次消费本人及全部可代理身份的待签
        /// </summary>
        /// <returns>null 该步骤无任何待签（历史数据，按规则放行）；空 有待签但无本人的（已被签掉）；否则为本次消费的待签</returns>
        private async Task<List<PendingReviewEntity>?> ClaimPendingReview(long formId, long stepId)
        {
            var stepPendings = await _db.Queryable<PendingReviewEntity>()
                                        .With(SqlWith.UpdLock)
                                        .Where(pending => pending.FormId == formId && pending.StepId == stepId)
                                        .ToListAsync();

            if (stepPendings.Count == 0)
            {
                return null;
            }

            var reviewUserIds = await ReviewAudience.ValidReviewUserIdsAsync(_db, _loginuser.UserId);

            var selfPendings = stepPendings.Where(pending => reviewUserIds.Contains(pending.ReviewUserId)).ToList();

            foreach (var reviewUserId in selfPendings.Select(pending => pending.ReviewUserId).Distinct())
            {
                await DeletePendingReview(formId, stepId, reviewUserId);
            }

            return selfPendings;
        }

        /// <summary>
        /// 只保留本次实际消费到待签的身份：会审时被代理人已先签，代理人再签只记自己那份
        /// </summary>
        private List<UserAppointment> KeepClaimedAppointments(List<UserAppointment> appointments, List<PendingReviewEntity>? claimed)
        {
            // 历史数据无待签，按规则放行
            if (claimed == null)
            {
                return appointments;
            }

            var claimedUserIds = claimed.Select(pending => pending.ReviewUserId).ToHashSet();
            var kept = appointments.Where(appointment => claimedUserIds.Contains(appointment.ReviewUserId)).ToList();

            // 规则身份与待签对不上（组织变动）时以待签为准
            return kept.Count > 0 ? kept : ToSelfAppointments(claimed);
        }

        /// <summary>
        /// 待签记录转为登录用户的签核身份：本人为实/兼身份，被代理人的转为代理身份
        /// </summary>
        private List<UserAppointment> ToSelfAppointments(IEnumerable<PendingReviewEntity> pendings)
        {
            return pendings.DistinctBy(pending => (pending.ReviewUserId, pending.AppointmentType))
                           .Select(pending => pending.ReviewUserId == _loginuser.UserId
                               ? new UserAppointment { ReviewUserId = pending.ReviewUserId, AppointmentType = pending.AppointmentType }
                               : new UserAppointment { ReviewUserId = pending.ReviewUserId, AgentUserId = _loginuser.UserId, AppointmentType = pending.AppointmentType.ToAgentAppointment() })
                           .ToList();
        }

        /// <summary>
        /// 步骤是否还有待审批人
        /// </summary>
        private async Task<bool> HasPendingReview(long formId, long stepId)
        {
            return await _db.Queryable<PendingReviewEntity>()
                            .With(SqlWith.NoLock)
                            .Where(pending => pending.FormId == formId && pending.StepId == stepId)
                            .AnyAsync();
        }

        #endregion

        #region 查询步骤全部审批人身份

        /// <summary>
        /// 查询步骤全部审批人身份（含代理人）
        /// </summary>
        public Task<List<UserAppointment>> GetStepReviewUser(long formId, WorkflowStepEntity stepInfo, long? reviewUserId = null)
            => GetStepReviewUserCore(formId, stepInfo, reviewUserId, withAgent: true);

        /// <summary>
        /// 查询步骤全部审批人身份（仅实/兼，初始化待审批人用）
        /// </summary>
        public Task<List<UserAppointment>> GetActualConStepReviewUser(long formId, WorkflowStepEntity stepInfo, long? reviewUserId = null)
            => GetStepReviewUserCore(formId, stepInfo, reviewUserId, withAgent: false);

        private async Task<List<UserAppointment>> GetStepReviewUserCore(long formId, WorkflowStepEntity stepInfo, long? reviewUserId, bool withAgent)
        {
            if (withAgent)
            {
                // 已生成的待签优先；人工交接不回写流程配置。
                var pending = await _db.Queryable<PendingReviewEntity>()
                                       .Where(task => task.FormId == formId && task.StepId == stepInfo.StepId).ToListAsync();
                if (pending.Count > 0)
                {
                    var ownerIds = pending.Select(task => task.ReviewUserId).Distinct().ToList();
                    var agents = await _db.Queryable<UserAgentEntity>()
                                          .InnerJoin<UserInfoEntity>((agent, user) => agent.AgentUserId == user.UserId)
                                          .Where((agent, user) => ownerIds.Contains(agent.SubstituteUserId) && agent.StartTime <= DateTime.Now &&
                                              agent.EndTime > DateTime.Now && user.IsEmployed == 1 && user.IsFreeze == 0)
                                          .Select((agent, user) => agent).ToListAsync();
                    return ReviewAudience.FromPending(pending, agents, reviewUserId);
                }
            }

            // 只取申请人与所属部门，上级部门链仅组织架构指派才查
            var formDetail = await _db.Queryable<FormInstanceEntity>()
                                      .With(SqlWith.NoLock)
                                      .InnerJoin<UserInfoEntity>((instance, user) => instance.ApplicantUserId == user.UserId)
                                      .Where((instance, user) => instance.FormId == formId)
                                      .Select((instance, user) => new ApplyFormDetail
                                      {
                                          FormId = instance.FormId,
                                          UserId = user.UserId,
                                          DeptId = user.DepartmentId,
                                      }).FirstAsync();

            List<UserAppointment> result;

            if (stepInfo.IsStartStep == 1)
            {
                result = withAgent
                    ? await GetStartReviewUser(formDetail.UserId)
                    : await GetActualConStartReviewUser(formDetail.UserId);
            }
            else if (stepInfo.Assignment == Assignment.Org.ToEnumString())
            {
                var orgInfo = await _db.Queryable<WorkflowStepOrgEntity>()
                                       .With(SqlWith.NoLock)
                                       .Where(steporg => steporg.StepId == stepInfo.StepId)
                                       .FirstAsync();
                var applyParentDept = await _db.Queryable<DepartmentInfoEntity>()
                                               .With(SqlWith.NoLock)
                                               .ToParentListAsync(dept => dept.ParentId, formDetail.DeptId);
                result = await GetOrgReviewUserCore(applyParentDept, orgInfo.DeptLeaveId, orgInfo.PositionId, stepInfo.ReviewMode, withAgent);
            }
            else if (stepInfo.Assignment == Assignment.OrgFunction.ToEnumString())
            {
                var config = await _db.Queryable<WorkflowStepOrgFunctionEntity>()
                    .FirstAsync(row => row.StepId == stepInfo.StepId);
                if (config == null) return new List<UserAppointment>();

                var candidates = await OrgFunctionResolver.Resolve(_db, formDetail.DeptId, [config]);
                result = new List<UserAppointment>();
                if (candidates.TryGetValue(stepInfo.StepId, out var departmentIds))
                {
                    foreach (var departmentId in departmentIds)
                    {
                        result = await GetDeptUserReviewUserCore(departmentId, config.PositionId,
                            stepInfo.ReviewMode, withAgent, allowDowngrade: false);
                        if (result.Count > 0) break;
                    }
                }
            }
            else if (stepInfo.Assignment == Assignment.DeptUser.ToEnumString())
            {
                var deptUserInfo = await _db.Queryable<WorkflowStepDeptUserEntity>()
                    .With(SqlWith.NoLock)
                    .FirstAsync(row => row.StepId == stepInfo.StepId);
                if (deptUserInfo == null) return new List<UserAppointment>();
                result = await GetDeptUserReviewUserCore(deptUserInfo.DepartmentId, deptUserInfo.PositionId, stepInfo.ReviewMode, withAgent);
            }
            else if (stepInfo.Assignment == Assignment.AssignedUser.ToEnumString())
            {
                var userConfigs = await _db.Queryable<WorkflowStepUserEntity>()
                                           .With(SqlWith.NoLock)
                                           .Where(stepuser => stepuser.StepId == stepInfo.StepId)
                                           .OrderBy(stepuser => stepuser.UserId)
                                           .ToListAsync();
                result = new List<UserAppointment>();
                foreach (var config in userConfigs)
                {
                    result.AddRange(await GetUserReviewUserCore(config.UserId, withAgent));
                }
                result = result.DistinctBy(user => (user.ReviewUserId, user.AgentUserId, user.AppointmentType)).ToList();
            }
            else if (stepInfo.Assignment == Assignment.Custom.ToEnumString())
            {
                var customInfo = await _db.Queryable<WorkflowStepCustomEntity>()
                                          .With(SqlWith.NoLock)
                                          .Where(stepcustom => stepcustom.StepId == stepInfo.StepId)
                                          .FirstAsync();
                result = await GetCustomReviewUserCore(formDetail.FormId, customInfo.Guidance, stepInfo.ReviewMode, withAgent);
            }
            else if (stepInfo.Assignment == Assignment.AddReview.ToEnumString())
            {
                int? addReviewSortOrder = await GetAddReviewSortOrder(stepInfo.StepId);

                result = addReviewSortOrder == null
                    ? new List<UserAppointment>()
                    : await GetAddReviewAppointments(formId, addReviewSortOrder.Value, withAgent);
            }
            else
            {
                return new List<UserAppointment>();
            }

            // 只返回匹配该人的记录
            if (reviewUserId.HasValue)
            {
                result = result.Where(user => user.ReviewUserId == reviewUserId.Value || user.AgentUserId == reviewUserId.Value).ToList();
            }

            return result;
        }

        #endregion

        #region 加审

        /// <summary>
        /// 查询加审步骤的加审顺序，未配规则返回 null
        /// </summary>
        public async Task<int?> GetAddReviewSortOrder(long stepId)
        {
            return await _db.Queryable<WorkflowStepAddReviewEntity>()
                            .With(SqlWith.NoLock)
                            .Where(stepaddreview => stepaddreview.StepId == stepId)
                            .Select(stepaddreview => (int?)stepaddreview.SortOrder)
                            .FirstAsync();
        }

        /// <summary>
        /// 查询表单上该加审顺序的加审人Id
        /// </summary>
        public async Task<List<long>> GetAddReviewUserIds(long formId, int addReviewSortOrder)
        {
            return await _db.Queryable<FormAddReviewEntity>()
                            .With(SqlWith.NoLock)
                            .Where(addreview => addreview.FormId == formId && addreview.SortOrder == addReviewSortOrder)
                            .Select(addreview => addreview.UserId)
                            .ToListAsync();
        }

        /// <summary>
        /// 查询加审人身份（点名指派，查不到即略过，不降级）
        /// </summary>
        private async Task<List<UserAppointment>> GetAddReviewAppointments(long formId, int addReviewSortOrder, bool withAgent)
        {
            var result = new List<UserAppointment>();

            foreach (long addReviewUserId in await GetAddReviewUserIds(formId, addReviewSortOrder))
            {
                // 取身份优先级最高一笔，避免专兼职重复；加审不校验审批权限
                var appointments = await QueryExactAppointments(ReviewUserFilter.User, parentDeptIds: string.Empty, isReview: true, withAgent, requireReviewAuth: false,
                    new SugarParameter("@UserId", addReviewUserId));

                result.AddRange(appointments);
            }

            return result;
        }

        #endregion

        #region 查询各指派类型审批人身份

        /// <summary>
        /// 查询起始步骤审批人身份（含代理人）
        /// </summary>
        public async Task<List<UserAppointment>> GetStartReviewUser(long applicantUserId)
        {
            var (actual, agent, _, _, _, _, _, _) = ReviewUserSql.AppointmentEnumStrings();

            #region SQL

            string sql = @"
            SELECT TOP 1
                t.ReviewUserId,
                t.AgentUserId,
                t.AppointmentType
            FROM (
                SELECT
                    [user].UserId AS ReviewUserId,
                    ISNULL(agentuser.UserId, 0) AS AgentUserId,
                    CASE
                        WHEN agent.AgentUserId IS NOT NULL THEN @Agent
                        ELSE @Actual
                    END AS AppointmentType,
                    [user].HireDate
                FROM
                    Basic.UserInfo [user]
                LEFT JOIN Basic.UserAgent agent
                    ON [user].UserId = agent.SubstituteUserId
                   AND agent.StartTime <= @Now
                   AND agent.EndTime > @Now
                LEFT JOIN Basic.UserInfo agentuser
                    ON agent.AgentUserId = agentuser.UserId
                WHERE
                    [user].UserId = @ApplicantUserId
            ) t";

            #endregion

            var result = await _db.Ado.SqlQueryAsync<UserAppointment>(sql, new[]
            {
                new SugarParameter("@Now", DateTime.Now),
                new SugarParameter("@Actual", actual),
                new SugarParameter("@Agent", agent),
                new SugarParameter("@ApplicantUserId", applicantUserId),
            });

            return result ?? new List<UserAppointment>();
        }

        /// <summary>
        /// 查询起始步骤审批人身份（仅实身份）
        /// </summary>
        public async Task<List<UserAppointment>> GetActualConStartReviewUser(long applicantUserId)
        {
            var (actual, _, _, _, _, _, _, _) = ReviewUserSql.AppointmentEnumStrings();

            #region SQL

            string sql = @"
            SELECT TOP 1
                t.ReviewUserId,
                t.AppointmentType
            FROM (
                SELECT
                    [user].UserId AS ReviewUserId,
                    @Actual AS AppointmentType,
                    [user].HireDate
                FROM
                    Basic.UserInfo [user]
                WHERE
                    [user].UserId = @ApplicantUserId
            ) t";

            #endregion

            var result = await _db.Ado.SqlQueryAsync<UserAppointment>(sql, new[]
            {
                new SugarParameter("@Actual", actual),
                new SugarParameter("@ApplicantUserId", applicantUserId),
            });

            return result ?? new List<UserAppointment>();
        }

        /// <summary>
        /// 查询审批人身份 - 按组织架构
        /// </summary>
        private async Task<List<UserAppointment>> GetOrgReviewUserCore(List<DepartmentInfoEntity> applyParentDept, long deptLeaveId, long positionId, string reviewMode, bool withAgent)
        {
            int deptLevelSort = await _db.Queryable<DepartmentLevelEntity>()
                                         .With(SqlWith.NoLock)
                                         .Where(deptlevel => deptlevel.DepartmentLevelId == deptLeaveId)
                                         .Select(deptlevel => deptlevel.SortOrder)
                                         .FirstAsync();

            int positionSort = await _db.Queryable<PositionInfoEntity>()
                                        .With(SqlWith.NoLock)
                                        .Where(position => position.PositionId == positionId)
                                        .Select(position => position.SortOrder)
                                        .FirstAsync();

            string parentDeptIds = string.Join(",", applyParentDept.Select(dept => dept.DepartmentId));
            bool isReview = reviewMode == ReviewMode.Review.ToEnumString();

            var exactResult = await QueryExactAppointments(ReviewUserFilter.Org, parentDeptIds, isReview, withAgent, requireReviewAuth: true,
                new SugarParameter("@DeptLevelSort", deptLevelSort),
                new SugarParameter("@PositionSort", positionSort));

            if (exactResult.Any())
            {
                return exactResult;
            }

            return await FindDowngradeAppointments(parentDeptIds, positionSort, deptLevelSort, isReview, withAgent);
        }

        /// <summary>
        /// 查询审批人身份 - 按指定部门职级
        /// </summary>
        private async Task<List<UserAppointment>> GetDeptUserReviewUserCore(long departmentId, long positionId, string reviewMode, bool withAgent, bool allowDowngrade = true)
        {
            int positionSort = await _db.Queryable<PositionInfoEntity>()
                                        .With(SqlWith.NoLock)
                                        .Where(position => position.PositionId == positionId)
                                        .Select(position => position.SortOrder)
                                        .FirstAsync();

            bool isReview = reviewMode == ReviewMode.Review.ToEnumString();

            var exactResult = await QueryExactAppointments(ReviewUserFilter.Dept, parentDeptIds: string.Empty, isReview, withAgent, requireReviewAuth: true,
                new SugarParameter("@DepartmentId", departmentId),
                new SugarParameter("@PositionSort", positionSort));

            if (exactResult.Any() || !allowDowngrade)
            {
                return exactResult;
            }

            // 精确匹配无人时才查部门级别，降级沿目标部门的上级部门链查找
            int deptLevelSort = await GetDeptLevelSort(departmentId);
            return await FindDowngradeByDept(departmentId, positionSort, deptLevelSort, isReview, withAgent);
        }

        /// <summary>
        /// 查询部门的部门级别排序
        /// </summary>
        private async Task<int> GetDeptLevelSort(long departmentId)
        {
            return await _db.Queryable<DepartmentInfoEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<DepartmentLevelEntity>((dept, deptlevel) => dept.DepartmentLevelId == deptlevel.DepartmentLevelId)
                            .Where((dept, deptlevel) => dept.DepartmentId == departmentId)
                            .Select((dept, deptlevel) => deptlevel.SortOrder)
                            .FirstAsync();
        }

        /// <summary>
        /// 沿指定部门的上级部门链自动降级查询审批人身份
        /// </summary>
        private async Task<List<UserAppointment>> FindDowngradeByDept(long departmentId, int positionSort, int deptLevelSort, bool isReview, bool withAgent)
        {
            var targetParentDept = await _db.Queryable<DepartmentInfoEntity>()
                                            .With(SqlWith.NoLock)
                                            .ToParentListAsync(parent => parent.ParentId, departmentId);
            string parentDeptIds = string.Join(",", targetParentDept.Select(parent => parent.DepartmentId));

            return await FindDowngradeAppointments(parentDeptIds, positionSort, deptLevelSort, isReview, withAgent);
        }

        /// <summary>
        /// 查询审批人身份 - 按指定人
        /// </summary>
        private async Task<List<UserAppointment>> GetUserReviewUserCore(long userId, bool withAgent)
        {
            // 每名指定人员取一个优先身份，逐人降级；无需审批权限。
            const bool isReview = true;

            var exactResult = await QueryExactAppointments(ReviewUserFilter.User, parentDeptIds: string.Empty, isReview, withAgent, requireReviewAuth: false,
                new SugarParameter("@UserId", userId));

            if (exactResult.Any())
            {
                return exactResult;
            }

            // 精确匹配无人时才查指定人的职级与部门级别，用于自动降级
            var target = await _db.Queryable<UserInfoEntity>()
                                  .With(SqlWith.NoLock)
                                  .InnerJoin<PositionInfoEntity>((user, position) => user.PositionId == position.PositionId)
                                  .InnerJoin<DepartmentInfoEntity>((user, position, dept) => user.DepartmentId == dept.DepartmentId)
                                  .InnerJoin<DepartmentLevelEntity>((user, position, dept, deptlevel) => dept.DepartmentLevelId == deptlevel.DepartmentLevelId)
                                  .Where((user, position, dept, deptlevel) => user.UserId == userId)
                                  .Select((user, position, dept, deptlevel) => new
                                  {
                                      user.DepartmentId,
                                      PositionSort = position.SortOrder,
                                      DeptLevelSort = deptlevel.SortOrder,
                                  }).FirstAsync();

            if (target == null) return new List<UserAppointment>();

            return await FindDowngradeByDept(target.DepartmentId, target.PositionSort, target.DeptLevelSort, isReview, withAgent);
        }

        /// <summary>
        /// 查询审批人身份 - 按自定义（含代理人）
        /// </summary>
        public Task<List<UserAppointment>> GetCustomReviewUser(long formId, string guidance, string reviewMode)
            => GetCustomReviewUserCore(formId, guidance, reviewMode, withAgent: true);

        private async Task<List<UserAppointment>> GetCustomReviewUserCore(long formId, string guidance, string reviewMode, bool withAgent)
        {
            var custom = await _personResolver.Resolve(guidance, formId);

            if (custom == null)
            {
                return new List<UserAppointment>();
            }

            // 解析器点名人员：按步骤审批方式取人
            if (custom.UserIds.Count > 0)
            {
                return await GetCustomUserAppointments(custom.UserIds, reviewMode, withAgent);
            }

            // 解析器定位到「部门 + 职级」角色，复用部门职级指派的取人逻辑
            return await GetDeptUserReviewUserCore(custom.DepartmentId, custom.PositionId, reviewMode, withAgent);
        }

        /// <summary>
        /// 查询自定义点名人员身份：每人取身份优先级最高一笔（实 &gt; 代 &gt; 兼 &gt; 兼代），
        /// 单审再从中取优先级最高的一人，或审/会审取全部；点名指派查不到即略过、不降级、不校验审批权限
        /// </summary>
        private async Task<List<UserAppointment>> GetCustomUserAppointments(List<long> userIds, string reviewMode, bool withAgent)
        {
            var result = new List<UserAppointment>();

            foreach (long userId in userIds)
            {
                var appointments = await QueryExactAppointments(ReviewUserFilter.User, parentDeptIds: string.Empty, isReview: true, withAgent, requireReviewAuth: false,
                    new SugarParameter("@UserId", userId));

                result.AddRange(appointments);
            }

            if (reviewMode == ReviewMode.Review.ToEnumString() && result.Count > 1)
            {
                // 稳定排序：同优先级保留配置顺序
                return result.OrderBy(user => ReviewUserSql.AppointmentPriority(user.AppointmentType))
                             .Take(1)
                             .ToList();
            }

            return result;
        }

        /// <summary>
        /// 精确匹配查询审批人身份
        /// </summary>
        private async Task<List<UserAppointment>> QueryExactAppointments(ReviewUserFilter filter, string parentDeptIds, bool isReview, bool withAgent, bool requireReviewAuth, params SugarParameter[] filterParams)
        {
            var (actual, agent, concurrent, concurrentAgent, _, _, _, _) = ReviewUserSql.AppointmentEnumStrings();
            var projection = withAgent ? ReviewUserProjection.Appointment : ReviewUserProjection.AppointmentNoAgent;

            string sql = ReviewUserSql.ExactSql(
                projection,
                filter,
                parentDeptIds,
                topN: isReview ? "TOP 1" : "",
                orderBy: ReviewUserSql.BuildOrderBy(isReview, isAuto: false),
                requireReviewAuth: requireReviewAuth);

            var parameters = new List<SugarParameter>
            {
                new SugarParameter("@Actual", actual),
                new SugarParameter("@Concurrent", concurrent),
                new SugarParameter("@Now", DateTime.Now),
            };
            if (withAgent)
            {
                parameters.Add(new SugarParameter("@Agent", agent));
                parameters.Add(new SugarParameter("@ConcurrentAgent", concurrentAgent));
            }
            parameters.AddRange(filterParams);

            var result = await _db.Ado.SqlQueryAsync<UserAppointment>(sql, parameters.ToArray());
            return result ?? new List<UserAppointment>();
        }

        /// <summary>
        /// 自动降级查询审批人身份：职级自高向低、部门级别自内向外取第一个有人的组合
        /// </summary>
        private async Task<List<UserAppointment>> FindDowngradeAppointments(string parentDeptIds, int fromPositionSort, int fromDeptLevelSort, bool isReview, bool withAgent)
        {
            // 降级从低一级职级开始
            int maxPositionSort = fromPositionSort - 1;
            if (maxPositionSort < 1 || fromDeptLevelSort < 1 || string.IsNullOrEmpty(parentDeptIds))
            {
                return new List<UserAppointment>();
            }

            var (_, _, _, _, autoActual, autoAgent, autoConcurrent, autoConcurrentAgent) = ReviewUserSql.AppointmentEnumStrings();
            var projection = withAgent ? ReviewUserProjection.Appointment : ReviewUserProjection.AppointmentNoAgent;

            string sql = ReviewUserSql.AutoRankedSql(
                projection,
                parentDeptIds,
                topN: isReview ? "TOP 1" : "",
                orderBy: ReviewUserSql.BuildOrderBy(isReview, isAuto: true));

            var parameters = new List<SugarParameter>
            {
                new SugarParameter("@MaxPositionSort", maxPositionSort),
                new SugarParameter("@MaxDeptLevelSort", fromDeptLevelSort),
                new SugarParameter("@AutoActual", autoActual),
                new SugarParameter("@AutoConcurrent", autoConcurrent),
                new SugarParameter("@Now", DateTime.Now),
            };
            if (withAgent)
            {
                parameters.Add(new SugarParameter("@AutoAgent", autoAgent));
                parameters.Add(new SugarParameter("@AutoConcurrentAgent", autoConcurrentAgent));
            }

            var result = await _db.Ado.SqlQueryAsync<UserAppointment>(sql, parameters.ToArray());
            return result ?? new List<UserAppointment>();
        }

        #endregion

        #region 步骤跳过 & 推进 & 状态更新

        /// <summary>
        /// 检查当前步骤是否应跳过
        /// </summary>
        public async Task<bool> ShouldSkipStep(long formId, WorkflowStepEntity stepInfo)
        {
            if (stepInfo.Assignment == Assignment.OrgFunction.ToEnumString())
            {
                return (await GetStepReviewUser(formId, stepInfo)).Count == 0;
            }

            // 加审步骤
            if (stepInfo.Assignment == Assignment.AddReview.ToEnumString())
            {
                int? addReviewSortOrder = await GetAddReviewSortOrder(stepInfo.StepId);

                if (addReviewSortOrder == null)
                {
                    return true;
                }

                var reviewUsers = await GetAddReviewAppointments(formId, addReviewSortOrder.Value, withAgent: true);

                // 找不到人即跳过
                return !reviewUsers.Any();
            }

            // 自定义审批人
            if (stepInfo.Assignment == Assignment.Custom.ToEnumString())
            {
                var customInfo = await _db.Queryable<WorkflowStepCustomEntity>()
                                          .With(SqlWith.NoLock)
                                          .Where(custom => custom.StepId == stepInfo.StepId)
                                          .FirstAsync();

                var reviewUsers = await GetCustomReviewUser(formId, customInfo.Guidance, stepInfo.ReviewMode);

                // 找不到人即跳过
                return !reviewUsers.Any();
            }

            // 组织架构：申请人部门层级不足即跳过
            if (stepInfo.Assignment != Assignment.Org.ToEnumString())
            {
                return false;
            }

            int applicantDeptLevelSort = await _db.Queryable<FormInstanceEntity>()
                                                  .With(SqlWith.NoLock)
                                                  .InnerJoin<UserInfoEntity>((instance, user) => instance.ApplicantUserId == user.UserId)
                                                  .InnerJoin<DepartmentInfoEntity>((instance, user, dept) => user.DepartmentId == dept.DepartmentId)
                                                  .InnerJoin<DepartmentLevelEntity>((instance, user, dept, deptlevel) => dept.DepartmentLevelId == deptlevel.DepartmentLevelId)
                                                  .Where((instance, user, dept, deptlevel) => instance.FormId == formId)
                                                  .Select((instance, user, dept, deptlevel) => deptlevel.SortOrder)
                                                  .FirstAsync();

            int configDeptLevelSort = await _db.Queryable<WorkflowStepOrgEntity>()
                                               .With(SqlWith.NoLock)
                                               .InnerJoin<DepartmentLevelEntity>((steporg, deptlevel) => steporg.DeptLeaveId == deptlevel.DepartmentLevelId)
                                               .Where((steporg, deptlevel) => steporg.StepId == stepInfo.StepId)
                                               .Select((steporg, deptlevel) => deptlevel.SortOrder)
                                               .FirstAsync();

            return applicantDeptLevelSort < configDeptLevelSort;
        }

        /// <summary>
        /// 取当前步骤对应的流程规则
        /// </summary>
        public async Task<WorkflowRuleStepEntity> GetNextStep(long? ruleId, long currentStepId)
        {
            return await _db.Queryable<WorkflowRuleStepEntity>()
                            .With(SqlWith.NoLock)
                            .Where(rulestep => rulestep.RuleId == ruleId && rulestep.CurrentStepId == currentStepId)
                            .FirstAsync();
        }

        /// <summary>
        /// 推进表单下一步骤
        /// </summary>
        public async Task AdvanceCurrentStep(long formId, long? nextStepId)
        {
            await _db.Updateable<FormInstanceEntity>()
                     .SetColumns(instance => new FormInstanceEntity
                     {
                         CurrentStepId = nextStepId,
                     }).Where(instance => instance.FormId == formId)
                     .ExecuteCommandAsync();
        }

        /// <summary>
        /// 更改表单为已核准
        /// </summary>
        public async Task ApproveForm(long formId)
        {
            await _db.Updateable<FormInstanceEntity>()
                     .SetColumns(instance => new FormInstanceEntity
                     {
                         FormStatus = FormStatus.Approved.ToEnumString(),
                         CurrentStepId = null,
                     }).Where(instance => instance.FormId == formId)
                     .ExecuteCommandAsync();

            // 核准后清空待签
            await _db.Deleteable<PendingReviewEntity>()
                     .Where(pending => pending.FormId == formId)
                     .ExecuteCommandAsync();
        }

        /// <summary>
        /// 获取表单当前步骤信息，同时返回 FormInstance 的 RuleId
        /// </summary>
        public async Task<(WorkflowStepEntity? stepInfo, long? ruleId)> GetCurrentStepInfo(long formId)
        {
            var entity = await _db.Queryable<FormInstanceEntity>()
                                  .With(SqlWith.NoLock)
                                  .InnerJoin<WorkflowStepEntity>((instance, step) => instance.CurrentStepId == step.StepId)
                                  .Where((instance, step) => instance.FormId == formId)
                                  .Select((instance, step) => new
                                  {
                                      RuleId = instance.RuleId,
                                      StepInfo = step,
                                  }).FirstAsync();

            // 无当前步骤（已核准/已作废）时无步骤可审
            return entity == null ? (null, null) : (entity.StepInfo, entity.RuleId);
        }

        /// <summary>
        /// 执行当前步骤的结论导向 Guidance：步骤所有人签核完成（或跳过）后执行一次
        /// </summary>
        public async Task<Result<bool>> ExecuteStepGuidance(long formId)
        {
            var guidance = await GetRuleStepGuidance(formId, rulestep => rulestep.ConclusionGuidance);

            if (string.IsNullOrEmpty(guidance))
            {
                return Result<bool>.Ok(true);
            }

            return await _stepcomletion.Resolve(guidance, formId);
        }

        /// <summary>
        /// 执行当前步骤的过程导向 Guidance：每有一人完成签核即执行，不等待会签其余人员
        /// </summary>
        public async Task<Result<bool>> ExecuteStepProcessGuidance(long formId)
        {
            var guidance = await GetRuleStepGuidance(formId, rulestep => rulestep.ProcessGuidance);

            if (string.IsNullOrEmpty(guidance))
            {
                return Result<bool>.Ok(true);
            }

            return await _stepcomletion.Resolve(guidance, formId);
        }

        /// <summary>
        /// 查询当前步骤在规则中配置的 Guidance（按指定字段取值）
        /// </summary>
        private async Task<string?> GetRuleStepGuidance(long formId, Func<WorkflowRuleStepEntity, string?> selector)
        {
            var rulestep = await _db.Queryable<FormInstanceEntity>()
                                    .With(SqlWith.NoLock)
                                    .InnerJoin<WorkflowRuleStepEntity>((instance, rulestep) => rulestep.RuleId == instance.RuleId && rulestep.CurrentStepId == instance.CurrentStepId)
                                    .Where((instance, rulestep) => instance.FormId == formId)
                                    .Select((instance, rulestep) => rulestep)
                                    .FirstAsync();

            return rulestep == null ? null : selector(rulestep);
        }

        #endregion

        #region 表单驳回

        /// <summary>
        /// 表单驳回（仅执行数据库流程，不发送邮件）
        /// </summary>
        /// <param name="rejectStepId">已解析的步骤Id，解析由调用方负责</param>
        public async Task<Result<bool>> FromReject(RejectForm rejectForm, long rejectStepId)
        {
            long formId = long.Parse(rejectForm.FormId);

            // 当前步骤与规则一次取回，后续校验不再重复读 FormInstance
            var (currentStep, ruleId) = await GetCurrentStepInfo(formId);

            // 按流程结构校验，不复用前端下拉口径
            if (currentStep == null || !await CanRejectTo(formId, ruleId, currentStep.StepId, rejectStepId))
            {
                return Result<bool>.Failure(400, _localization.ReturnMsg($"{_form}RejectStepInvalid"));
            }

            var selfAppointments = await GetSelfReviewAppointments(formId, currentStep);

            // 待签一次性消费：本步骤还有待签却没有本人的，说明已被另一个页面驳回
            var claimed = await ClaimPendingReview(formId, currentStep.StepId);
            if (claimed is { Count: 0 })
            {
                return Result<bool>.Failure(400, _localization.ReturnMsg($"{_form}ReviewAlreadyHandled"));
            }

            selfAppointments = KeepClaimedAppointments(selfAppointments, claimed);

            // 清空该表单所有待审批人
            await _db.Deleteable<PendingReviewEntity>()
                     .Where(pending => pending.FormId == formId)
                     .ExecuteCommandAsync();

            await InsertReviewRecords(
                formId,
                currentStep.StepId,
                ReviewResult.Reject,
                rejectStepId,
                selfAppointments,
                rejectForm.Comment,
                ReviewType.Manual,
                _loginuser.UserId);

            // 状态与当前步骤一次更新，避免中间状态
            await _db.Updateable<FormInstanceEntity>()
                     .SetColumns(instance => new FormInstanceEntity
                     {
                         FormStatus = FormStatus.Rejected.ToEnumString(),
                         CurrentStepId = rejectStepId,
                     }).Where(instance => instance.FormId == formId)
                     .ExecuteCommandAsync();

            // 目标步骤无人可审时视为无效驳回，避免单据卡死
            if (!await EnsurePendingReviewExists(formId, rejectStepId))
            {
                return Result<bool>.Failure(400, _localization.ReturnMsg($"{_form}RejectStepInvalid"));
            }

            // Data=false：驳回到的步骤包含当前操作人
            return Result<bool>.Ok(await GetSelfPendingOriginalUserId(formId, rejectStepId) == 0);
        }

        /// <summary>
        /// 驳回目标步骤是否合法：本单规则内、排序在当前步骤之前，且不是会被跳过的步骤
        /// </summary>
        private async Task<bool> CanRejectTo(long formId, long? ruleId, long currentStepId, long rejectStepId)
        {
            // 不按步骤自身排序：只认本单规则内排序更小的步骤
            var ruleSteps = await _db.Queryable<WorkflowRuleStepEntity>()
                                     .With(SqlWith.NoLock)
                                     .Where(rulestep => rulestep.RuleId == ruleId
                                                     && (rulestep.CurrentStepId == currentStepId
                                                         || rulestep.CurrentStepId == rejectStepId))
                                     .ToListAsync();

            var currentRuleStep = ruleSteps.FirstOrDefault(item => item.CurrentStepId == currentStepId);
            var rejectRuleStep = ruleSteps.FirstOrDefault(item => item.CurrentStepId == rejectStepId);

            // 当前步骤不在规则内时没有可驳回的步骤；起始步骤排序最小，自然也落空
            if (currentRuleStep == null || rejectRuleStep == null
                || rejectRuleStep.SortOrder >= currentRuleStep.SortOrder)
            {
                return false;
            }

            // 会被跳过的步骤不能作驳回目标；起始步骤即退回申请人，不参与跳过判断
            var rejectStep = await _db.Queryable<WorkflowStepEntity>()
                                      .With(SqlWith.NoLock)
                                      .Where(step => step.StepId == rejectStepId)
                                      .FirstAsync();

            return rejectStep != null && (rejectStep.IsStartStep == 1 || !await ShouldSkipStep(formId, rejectStep));
        }

        #endregion

        #region 表单作废

        /// <summary>
        /// 表单作废并清空待签
        /// </summary>
        public async Task<int> VoidForm(long formId, long loginUserId)
        {
            int count = await _db.Updateable<FormInstanceEntity>()
                                 .SetColumns(instance => new FormInstanceEntity
                                 {
                                     FormStatus = FormStatus.Voided.ToEnumString(),
                                     CurrentStepId = null,
                                     ModifiedBy = loginUserId,
                                     ModifiedDate = DateTime.Now,
                                 }).Where(instance => instance.FormId == formId)
                                 .ExecuteCommandAsync();

            if (count >= 1)
            {
                await _db.Deleteable<PendingReviewEntity>()
                         .Where(pending => pending.FormId == formId)
                         .ExecuteCommandAsync();
            }

            return count;
        }

        #endregion

        #region 审批日志记录

        /// <summary>
        /// 审批日志记录
        /// </summary>
        public async Task<int> InsertReviewRecords(long formId, long stepId, ReviewResult result, long? rejectStepId, List<UserAppointment> appointments, string? comment, ReviewType reviewType, long operatorUserId)
        {
            if (!appointments.Any())
            {
                return 0;
            }

            var records = appointments.Select(appoint =>
            {
                bool isAgentOp = appoint.AgentUserId != null && appoint.AgentUserId == operatorUserId;

                // 代理操作记代理人 + 代理身份；本人操作记归属人 + 实/兼身份
                string appointmentCode;
                long reviewUserId;

                if (isAgentOp)
                {
                    appointmentCode = appoint.AppointmentType; // 已是代理身份
                    reviewUserId = operatorUserId;
                }
                else
                {
                    appointmentCode = appoint.AppointmentType.ToActualAppointment();
                    reviewUserId = appoint.ReviewUserId;
                }

                return new FormReviewRecordEntity
                {
                    FormId = formId,
                    StepId = stepId,
                    ReviewResult = result.ToEnumString(),
                    RejectStepId = rejectStepId,
                    Comment = comment,
                    ReviewType = reviewType.ToEnumString(),
                    AppointmentType = appointmentCode,
                    OriginalUserId = appoint.ReviewUserId,
                    OperationUserId = reviewUserId,
                    ReviewDateTime = DateTime.Now
                };
            }).ToList();

            return await _db.Insertable(records).ExecuteCommandAsync();
        }

        #endregion
    }
}
