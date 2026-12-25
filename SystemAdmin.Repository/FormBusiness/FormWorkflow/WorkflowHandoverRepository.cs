using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.FormOperate.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Dto;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Queries;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;
using SystemAdmin.Repository.FormBusiness.Workflow;

namespace SystemAdmin.Repository.FormBusiness.FormWorkflow
{
    /// <summary>
    /// 审批人员交接仓储
    /// </summary>
    public class WorkflowHandoverRepository
    {
        /// <summary>
        /// 数据库上下文
        /// </summary>
        private readonly SqlSugarScope _db;
        /// <summary>
        /// 当前语言
        /// </summary>
        private readonly Language _lang;
        /// <summary>
        /// 待审批任务交接仓储
        /// </summary>
        private readonly FormReviewHandoverRepository _pending;
        /// <summary>
        /// 初始化交接仓储
        /// </summary>
        public WorkflowHandoverRepository(SqlSugarScope db, Language lang, FormReviewHandoverRepository pending)
        {
            _db = db;
            _lang = lang;
            _pending = pending;
        }

        /// <summary>
        /// 构建交接人员查询
        /// </summary>
        internal ISugarQueryable<UserInfoPageDto> UsersQuery(WorkflowHandoverUserQuery query, long exclude)
            => _db.Queryable<UserInfoEntity>()
                  .LeftJoin<DepartmentInfoEntity>((user, dept) => user.DepartmentId == dept.DepartmentId)
                  .LeftJoin<PositionInfoEntity>((user, dept, position) => user.PositionId == position.PositionId)
                  .Where(user => user.UserId != exclude)
                  .WhereIF(query.OnlyAvailable, user => user.IsEmployed == 1 && user.IsFreeze == 0)
                  .WhereIF(!string.IsNullOrWhiteSpace(query.UserNo), user => user.UserNo.Contains(query.UserNo))
                  .WhereIF(!string.IsNullOrWhiteSpace(query.UserName), user => user.UserNameCn.Contains(query.UserName) || user.UserNameEn.Contains(query.UserName))
                  .OrderBy(user => user.UserNo)
                  .OrderBy(user => user.UserId)
                  .Select((user, dept, position) => new UserInfoPageDto
                  {
                      UserId = user.UserId,
                      UserNo = user.UserNo,
                      UserNameCn = user.UserNameCn,
                      UserNameEn = user.UserNameEn,
                      DepartmentName = _lang.IsChinese ? dept.DepartmentNameCn : dept.DepartmentNameEn,
                      PositionName = _lang.IsChinese ? position.PositionNameCn : position.PositionNameEn,
                      IsEmployed = user.IsEmployed,
                      IsFreeze = user.IsFreeze
                  });

        /// <summary>
        /// 分页查询交接人员
        /// </summary>
        public async Task<ResultPaged<UserInfoPageDto>> GetUsersPage(WorkflowHandoverUserQuery query, long exclude)
        {
            RefAsync<int> total = 0;
            var rows = await UsersQuery(query, exclude).ToPageListAsync(query.PageIndex, query.PageSize, total);
            return ResultPaged<UserInfoPageDto>.Ok(rows, total, "");
        }

        /// <summary>
        /// 构建交接影响范围查询
        /// </summary>
        internal ISugarQueryable<WorkflowHandoverItemDto> PreviewQuery(long source)
        {
            var tasks = _pending.CurrentTasksQuery(source);
            return tasks.MergeTable()
                        .InnerJoin<FormInstanceEntity>((task, form) => task.FormId == form.FormId)
                        .InnerJoin<WorkflowStepEntity>((task, form, step) => task.StepId == step.StepId)
                        .InnerJoin<FormTypeEntity>((task, form, step, type) => step.FormTypeId == type.FormTypeId)
                        .LeftJoin<UserInfoEntity>((task, form, step, type, applicant) => form.ApplicantUserId == applicant.UserId)
                        .LeftJoin<DepartmentInfoEntity>((task, form, step, type, applicant, dept) => applicant.DepartmentId == dept.DepartmentId)
                        .Select((task, form, step, type, applicant, dept) => new WorkflowHandoverItemDto
                        {
                            FormId = task.FormId,
                            StepId = step.StepId,
                            FormNo = form.FormNo,
                            FormTypeName = _lang.IsChinese ? type.FormTypeNameCn : type.FormTypeNameEn,
                            StepName = _lang.IsChinese ? step.StepNameCn : step.StepNameEn,
                            ReviewMode = step.ReviewMode,
                            ApplyUserName = _lang.IsChinese ? applicant.UserNameCn : applicant.UserNameEn,
                            ApplyUserDeptName = _lang.IsChinese ? dept.DepartmentNameCn : dept.DepartmentNameEn
                        })
                        .Distinct()
                        .MergeTable()
                        .OrderBy(row => row.FormId)
                        .OrderBy(row => row.StepId);
        }

        /// <summary>
        /// 分页查询交接影响范围
        /// </summary>
        public async Task<ResultPaged<WorkflowHandoverItemDto>> GetPreviewPage(WorkflowHandoverQuery query, long source)
        {
            RefAsync<int> total = 0;
            var rows = await PreviewQuery(source).ToPageListAsync(query.PageIndex, query.PageSize, total);
            return ResultPaged<WorkflowHandoverItemDto>.Ok(rows, total, "");
        }

        /// <summary>
        /// 保存待审任务交接记录及明细，须在事务内调用
        /// </summary>
        public async Task SavePendingRecord(WorkflowHandoverRecordEntity record, List<PendingReviewEntity> tasks)
        {
            var keys = tasks.Where(task => task.StepId.HasValue)
                            .Select(task => (task.FormId, StepId: task.StepId!.Value))
                            .Distinct()
                            .OrderBy(key => key.FormId)
                            .ThenBy(key => key.StepId)
                            .ToList();
            var formIds = keys.Select(key => key.FormId).Distinct().ToList();
            var stepIds = keys.Select(key => key.StepId).Distinct().ToList();
            var formMap = await LoadHandoverForms(formIds);
            var stepMap = await LoadHandoverSteps(stepIds);

            var details = keys.Select(key =>
            {
                formMap.TryGetValue(key.FormId, out var form);
                stepMap.TryGetValue(key.StepId, out var step);
                return new WorkflowHandoverRecordDetailEntity
                {
                    HandoverRecordId = record.HandoverRecordId,
                    FormId = key.FormId,
                    StepId = key.StepId,
                    FormNo = form?.FormNo ?? string.Empty,
                    FormTypeNameCn = step?.FormTypeNameCn ?? string.Empty,
                    FormTypeNameEn = step?.FormTypeNameEn ?? string.Empty,
                    StepNameCn = step?.StepNameCn ?? string.Empty,
                    StepNameEn = step?.StepNameEn ?? string.Empty,
                    ReviewMode = step?.ReviewMode ?? string.Empty,
                    ApplyUserNameCn = form?.ApplyUserNameCn ?? string.Empty,
                    ApplyUserNameEn = form?.ApplyUserNameEn ?? string.Empty,
                    ApplyUserDeptNameCn = form?.ApplyUserDeptNameCn ?? string.Empty,
                    ApplyUserDeptNameEn = form?.ApplyUserDeptNameEn ?? string.Empty
                };
            }).ToList();

            await _db.Insertable(record).ExecuteCommandAsync();
            if (details.Count > 0)
                await _db.Insertable(details).ExecuteCommandAsync();
        }

        /// <summary>
        /// 加载待审任务涉及的表单信息
        /// </summary>
        private async Task<Dictionary<long, WorkflowHandoverRecordDetailEntity>> LoadHandoverForms(List<long> formIds)
        {
            if (formIds.Count == 0)
                return new Dictionary<long, WorkflowHandoverRecordDetailEntity>();
            var forms = await _db.Queryable<FormInstanceEntity>()
                                 .With(SqlWith.NoLock)
                                 .LeftJoin<UserInfoEntity>((form, applicant) => form.ApplicantUserId == applicant.UserId)
                                 .LeftJoin<DepartmentInfoEntity>((form, applicant, dept) => applicant.DepartmentId == dept.DepartmentId)
                                 .Where((form, applicant, dept) => formIds.Contains(form.FormId))
                                 .Select((form, applicant, dept) => new WorkflowHandoverRecordDetailEntity
                                 {
                                     FormId = form.FormId,
                                     FormNo = form.FormNo,
                                     ApplyUserNameCn = applicant.UserNameCn,
                                     ApplyUserNameEn = applicant.UserNameEn,
                                     ApplyUserDeptNameCn = dept.DepartmentNameCn,
                                     ApplyUserDeptNameEn = dept.DepartmentNameEn
                                 })
                                 .ToListAsync();
            return forms.ToDictionary(form => form.FormId);
        }

        /// <summary>
        /// 加载待审任务涉及的步骤信息
        /// </summary>
        private async Task<Dictionary<long, WorkflowHandoverRecordDetailEntity>> LoadHandoverSteps(List<long> stepIds)
        {
            if (stepIds.Count == 0)
                return new Dictionary<long, WorkflowHandoverRecordDetailEntity>();
            var steps = await _db.Queryable<WorkflowStepEntity>()
                                 .With(SqlWith.NoLock)
                                 .InnerJoin<FormTypeEntity>((step, type) => step.FormTypeId == type.FormTypeId)
                                 .Where((step, type) => stepIds.Contains(step.StepId))
                                 .Select((step, type) => new WorkflowHandoverRecordDetailEntity
                                 {
                                     StepId = step.StepId,
                                     FormTypeNameCn = type.FormTypeNameCn,
                                     FormTypeNameEn = type.FormTypeNameEn,
                                     StepNameCn = step.StepNameCn,
                                     StepNameEn = step.StepNameEn,
                                     ReviewMode = step.ReviewMode
                                 })
                                 .ToListAsync();
            return steps.ToDictionary(step => step.StepId);
        }

        /// <summary>
        /// 分页查询交接记录
        /// </summary>
        public async Task<ResultPaged<WorkflowHandoverRecordDto>> GetRecordPage(WorkflowHandoverRecordQuery query)
        {
            var sourceUserNo = query.SourceUserNo?.Trim() ?? string.Empty;
            var targetUserNo = query.TargetUserNo?.Trim() ?? string.Empty;
            ISugarQueryable<WorkflowHandoverRecordEntity> recordQuery = _db.Queryable<WorkflowHandoverRecordEntity>().With(SqlWith.NoLock);
            if (!string.IsNullOrEmpty(sourceUserNo))
            {
                var sourceIds = await FindUserIds(sourceUserNo);
                if (sourceIds.Count == 0)
                    return ResultPaged<WorkflowHandoverRecordDto>.Ok(new List<WorkflowHandoverRecordDto>(), 0, "");
                recordQuery = recordQuery.Where(record => sourceIds.Contains(record.SourceUserId));
            }
            if (!string.IsNullOrEmpty(targetUserNo))
            {
                var targetIds = await FindUserIds(targetUserNo);
                if (targetIds.Count == 0)
                    return ResultPaged<WorkflowHandoverRecordDto>.Ok(new List<WorkflowHandoverRecordDto>(), 0, "");
                recordQuery = recordQuery.Where(record => targetIds.Contains(record.TargetUserId));
            }

            RefAsync<int> total = 0;
            var rows = await recordQuery
                .OrderByDescending(record => record.HandoverDate)
                .OrderByDescending(record => record.HandoverRecordId)
                .ToPageListAsync(query.PageIndex, query.PageSize, total);
            var userIds = rows.SelectMany(record => new[] { record.SourceUserId, record.TargetUserId, record.OperationUserId })
                              .Distinct()
                              .ToList();
            var userMap = await GetUserMap(userIds);

            var records = rows.Select(record =>
            {
                userMap.TryGetValue(record.SourceUserId, out var source);
                userMap.TryGetValue(record.TargetUserId, out var target);
                userMap.TryGetValue(record.OperationUserId, out var operation);
                return new WorkflowHandoverRecordDto
                {
                    HandoverRecordId = record.HandoverRecordId,
                    Kind = record.Kind,
                    SourceUserNo = source?.UserNo ?? string.Empty,
                    SourceUserName = GetUserName(source),
                    TargetUserNo = target?.UserNo ?? string.Empty,
                    TargetUserName = GetUserName(target),
                    AffectedCount = record.AffectedCount,
                    OperationUserNo = operation?.UserNo ?? string.Empty,
                    OperationUserName = GetUserName(operation),
                    HandoverDate = record.HandoverDate
                };
            }).ToList();
            return ResultPaged<WorkflowHandoverRecordDto>.Ok(records, total, "");
        }

        /// <summary>
        /// 按工号查找用户Id
        /// </summary>
        private async Task<List<long>> FindUserIds(string userNo)
            => await _db.Queryable<UserInfoEntity>()
                        .With(SqlWith.NoLock)
                        .Where(user => user.UserNo.Contains(userNo))
                        .Select(user => user.UserId)
                        .ToListAsync();

        /// <summary>
        /// 按Id加载用户
        /// </summary>
        private async Task<Dictionary<long, UserInfoEntity>> GetUserMap(List<long> userIds)
        {
            if (userIds.Count == 0)
                return new Dictionary<long, UserInfoEntity>();
            var users = await _db.Queryable<UserInfoEntity>()
                                 .With(SqlWith.NoLock)
                                 .Where(user => userIds.Contains(user.UserId))
                                 .ToListAsync();
            return users.ToDictionary(user => user.UserId);
        }

        /// <summary>
        /// 按当前语言取用户姓名
        /// </summary>
        private string GetUserName(UserInfoEntity? user)
            => user == null ? string.Empty : (_lang.IsChinese ? user.UserNameCn : user.UserNameEn);

        /// <summary>
        /// 分页查询交接记录明细
        /// </summary>
        public async Task<ResultPaged<WorkflowHandoverItemDto>> GetRecordDetailPage(WorkflowHandoverRecordDetailQuery query, long recordId)
        {
            RefAsync<int> total = 0;
            var rows = await _db.Queryable<WorkflowHandoverRecordDetailEntity>()
                                .With(SqlWith.NoLock)
                                .Where(detail => detail.HandoverRecordId == recordId)
                                .OrderBy(detail => detail.FormId)
                                .OrderBy(detail => detail.StepId)
                                .Select(detail => new WorkflowHandoverItemDto
                                {
                                    FormId = detail.FormId,
                                    StepId = detail.StepId,
                                    FormNo = detail.FormNo,
                                    FormTypeName = _lang.IsChinese ? detail.FormTypeNameCn : detail.FormTypeNameEn,
                                    StepName = _lang.IsChinese ? detail.StepNameCn : detail.StepNameEn,
                                    ReviewMode = detail.ReviewMode,
                                    ApplyUserName = _lang.IsChinese ? detail.ApplyUserNameCn : detail.ApplyUserNameEn,
                                    ApplyUserDeptName = _lang.IsChinese ? detail.ApplyUserDeptNameCn : detail.ApplyUserDeptNameEn
                                })
                                .ToPageListAsync(query.PageIndex, query.PageSize, total);
            return ResultPaged<WorkflowHandoverItemDto>.Ok(rows, total, "");
        }

        /// <summary>
        /// 查询用户有效代理和兼任关系
        /// </summary>
        public async Task<WorkflowHandoverRelationDto> GetUserRelations(long userId)
        {
            var now = DateTime.Now;
            var agentRows = await _db.Queryable<UserAgentEntity>()
                                     .With(SqlWith.NoLock)
                                     .Where(agent => (agent.SubstituteUserId == userId || agent.AgentUserId == userId) &&
                                         agent.StartTime < agent.EndTime && agent.EndTime > now)
                                     .OrderBy(agent => agent.StartTime)
                                     .ToListAsync();
            var otherIds = agentRows.Select(agent => agent.SubstituteUserId == userId ? agent.AgentUserId : agent.SubstituteUserId)
                .Where(id => id != userId).Distinct().ToList();
            var userMap = await GetUserMap(otherIds);

            var relations = new WorkflowHandoverRelationDto();
            foreach (var agent in agentRows)
            {
                long otherId = agent.SubstituteUserId == userId ? agent.AgentUserId : agent.SubstituteUserId;
                if (otherId == userId || !userMap.TryGetValue(otherId, out var other)) continue;
                relations.Agents.Add(new WorkflowHandoverAgentDto
                {
                    Direction = agent.SubstituteUserId == userId ? "Passive" : "Proactive",
                    UserNo = other.UserNo,
                    UserName = GetUserName(other),
                    StartTime = agent.StartTime,
                    EndTime = agent.EndTime
                });
            }

            relations.PartTimes = await _db.Queryable<UserPartTimeEntity>()
                                           .With(SqlWith.NoLock)
                                           .InnerJoin<DepartmentInfoEntity>((partTime, dept) => partTime.PartTimeDeptId == dept.DepartmentId)
                                           .InnerJoin<PositionInfoEntity>((partTime, dept, position) => partTime.PartTimePositionId == position.PositionId)
                                           .Where((partTime, dept, position) => partTime.UserId == userId &&
                                               partTime.StartTime < partTime.EndTime && partTime.EndTime > now)
                                           .OrderBy((partTime, dept, position) => partTime.StartTime)
                                           .Select((partTime, dept, position) => new WorkflowHandoverPartTimeDto
                                           {
                                               DepartmentName = _lang.IsChinese ? dept.DepartmentNameCn : dept.DepartmentNameEn,
                                               PositionName = _lang.IsChinese ? position.PositionNameCn : position.PositionNameEn,
                                               StartTime = partTime.StartTime,
                                               EndTime = partTime.EndTime
                                           })
                                           .ToListAsync();
            return relations;
        }
    }
}
