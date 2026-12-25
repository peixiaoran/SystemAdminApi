using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Commands;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Dto;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Repository.FormBusiness.FormWorkflow;
using SystemAdmin.Repository.FormBusiness.Workflow;
using SystemAdmin.Service.FormBusiness.Forms;

namespace SystemAdmin.Service.FormBusiness.FormWorkflow
{
    /// <summary>
    /// 审批人员交接服务
    /// </summary>
    public class WorkflowHandoverService
    {
        /// <summary>
        /// 数据库上下文
        /// </summary>
        private readonly SqlSugarScope _db;
        /// <summary>
        /// 当前登录用户
        /// </summary>
        private readonly CurrentUser _user;
        /// <summary>
        /// 多语言服务
        /// </summary>
        private readonly LocalizationService _localization;
        /// <summary>
        /// 审批人员交接仓储
        /// </summary>
        private readonly WorkflowHandoverRepository _repo;
        /// <summary>
        /// 待审批任务交接仓储
        /// </summary>
        private readonly FormReviewHandoverRepository _pending;
        /// <summary>
        /// 公共表单服务
        /// </summary>
        private readonly PublicFormService _forms;
        /// <summary>
        /// 初始化交接服务
        /// </summary>
        public WorkflowHandoverService(SqlSugarScope db, CurrentUser user, LocalizationService localization,
            WorkflowHandoverRepository repo, FormReviewHandoverRepository pending, PublicFormService forms)
        {
            _db = db;
            _user = user;
            _localization = localization;
            _repo = repo;
            _pending = pending;
            _forms = forms;
        }

        /// <summary>
        /// 获取交接提示消息
        /// </summary>
        private string Msg(string key) => _localization.ReturnMsg("FormBusiness.FormWorkflow.Handover" + key);

        /// <summary>
        /// 解析并校验交接人员Id
        /// </summary>
        internal static bool TryUsers(WorkflowHandoverCommand command, out long source, out long target)
        {
            source = target = 0;
            return long.TryParse(command.SourceUserId, out source) && source > 0 &&
                long.TryParse(command.TargetUserId, out target) && target > 0 && source != target;
        }

        /// <summary>
        /// 分页查询交接人员
        /// </summary>
        public Task<ResultPaged<UserInfoPageDto>> GetUsersPage(WorkflowHandoverUserQuery query)
        {
            long exclude = 0;
            if (!string.IsNullOrWhiteSpace(query.ExcludeUserId) && (!long.TryParse(query.ExcludeUserId, out exclude) || exclude <= 0))
            {
                throw new BusinessException(Msg("InvalidUsers"));
            }
            return _repo.GetUsersPage(query, exclude);
        }

        /// <summary>
        /// 分页查询交接影响范围
        /// </summary>
        public Task<ResultPaged<WorkflowHandoverItemDto>> GetPreviewPage(WorkflowHandoverQuery query)
        {
            if (!long.TryParse(query.SourceUserId, out long source) || source <= 0)
            {
                throw new BusinessException(Msg("InvalidUsers"));
            }
            return _repo.GetPreviewPage(query, source);
        }

        /// <summary>
        /// 执行待审任务交接
        /// </summary>
        public async Task<Result<int>> Execute(WorkflowHandoverCommand command)
        {
            if (!TryUsers(command, out long source, out long target) || command.ExpectedCount <= 0)
            {
                return Result<int>.Failure(400, Msg("InvalidUsers"));
            }

            var selectedKeys = new HashSet<(long FormId, long StepId)>();
            foreach (var item in command.Items ?? new List<WorkflowHandoverSelectedItem>())
            {
                if (!long.TryParse(item.FormId, out long formId) || formId < 0 ||
                    !long.TryParse(item.StepId, out long stepId) || stepId <= 0 ||
                    !selectedKeys.Add((formId, stepId)))
                {
                    return Result<int>.Failure(400, Msg("SelectItems"));
                }
            }
            if (selectedKeys.Count == 0)
            {
                return Result<int>.Failure(400, Msg("SelectItems"));
            }

            var notify = new List<(long FormId, long StepId)>();
            var handoverDate = DateTime.Now;
            var result = await _db.ExecuteInTranAsync(async () =>
            {
                await ReviewTaskLock.AcquireAsync(_db, _localization, exclusive: true);
                var users = await _db.Queryable<UserInfoEntity>()
                                     .With(SqlWith.UpdLock)
                                     .Where(user => user.UserId == source || user.UserId == target)
                                     .OrderBy(user => user.UserId)
                                     .ToListAsync();
                bool sourceExists = users.Any(user => user.UserId == source);
                bool targetAvailable = users.Any(user => user.UserId == target && user.IsEmployed == 1 && user.IsFreeze == 0);
                if (!sourceExists || !targetAvailable)
                {
                    return Result<int>.Failure(400, Msg("Unavailable"));
                }

                var now = DateTime.Now;
                handoverDate = now;
                var tasks = await _pending.GetCurrentTasks(source);
                int totalCount = tasks.DistinctBy(task => (task.FormId, task.StepId)).Count();
                if (totalCount != command.ExpectedCount)
                {
                    return Result<int>.Failure(409, Msg("Changed"));
                }

                var selectedTasks = tasks.Where(task => task.StepId.HasValue &&
                    selectedKeys.Contains((task.FormId, task.StepId.Value))).ToList();
                int count = selectedTasks.DistinctBy(task => (task.FormId, task.StepId)).Count();
                if (count != selectedKeys.Count)
                {
                    return Result<int>.Failure(409, Msg("Changed"));
                }

                await _pending.Handover(selectedTasks, target, _user.UserId);
                await _repo.SavePendingRecord(new WorkflowHandoverRecordEntity
                {
                    HandoverRecordId = SnowFlakeSingle.Instance.NextId(),
                    Kind = "Pending",
                    SourceUserId = source,
                    TargetUserId = target,
                    AffectedCount = count,
                    OperationUserId = _user.UserId,
                    HandoverDate = now
                }, selectedTasks);
                notify = selectedTasks.Select(task => (task.FormId, task.StepId!.Value)).Distinct().ToList();
                return Result<int>.Ok(count, Msg("Success"));
            });

            if (result.Code == 200)
            {
                await _forms.SendWorkflowHandoverNotificationsAsync(new WorkflowHandoverNoticeDto
                {
                    SourceUserId = source,
                    TargetUserId = target,
                    OperationUserId = _user.UserId,
                    HandoverDate = handoverDate,
                    AffectedCount = result.Data,
                    Tasks = notify.Select(key => new WorkflowHandoverTaskKey { FormId = key.FormId, StepId = key.StepId }).ToList()
                });
            }
            return result;
        }

        /// <summary>
        /// 分页查询交接记录
        /// </summary>
        public Task<ResultPaged<WorkflowHandoverRecordDto>> GetRecordPage(WorkflowHandoverRecordQuery query)
            => _repo.GetRecordPage(query);

        /// <summary>
        /// 分页查询交接记录明细
        /// </summary>
        public Task<ResultPaged<WorkflowHandoverItemDto>> GetRecordDetailPage(WorkflowHandoverRecordDetailQuery query)
        {
            if (!long.TryParse(query.HandoverRecordId, out long recordId) || recordId <= 0)
            {
                throw new BusinessException(Msg("InvalidRecord"));
            }
            return _repo.GetRecordDetailPage(query, recordId);
        }

        /// <summary>
        /// 查询用户代理和兼任关系
        /// </summary>
        public async Task<Result<WorkflowHandoverRelationDto>> GetUserRelations(WorkflowHandoverRelationQuery query)
        {
            if (!long.TryParse(query.UserId, out long userId) || userId <= 0)
            {
                throw new BusinessException(Msg("InvalidUsers"));
            }
            return Result<WorkflowHandoverRelationDto>.Ok(await _repo.GetUserRelations(userId), "");
        }
    }
}
