using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Commands;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Dto;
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
        /// 校验交接类型
        /// </summary>
        internal static bool IsKind(string kind) => kind is "Pending" or "Assigned";

        /// <summary>
        /// 解析并校验交接人员Id
        /// </summary>
        internal static bool TryUsers(WorkflowHandoverCommand command, out long source, out long target)
        {
            source = target = 0;
            return IsKind(command.Kind) && long.TryParse(command.SourceUserId, out source) && source > 0 &&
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
            if (!IsKind(query.Kind) || !long.TryParse(query.SourceUserId, out long source) || source <= 0)
            {
                throw new BusinessException(Msg("InvalidUsers"));
            }
            return _repo.GetPreviewPage(query, source);
        }

        /// <summary>
        /// 执行待审任务或指定人员配置交接
        /// </summary>
        public async Task<Result<int>> Execute(WorkflowHandoverCommand command)
        {
            if (!TryUsers(command, out long source, out long target) || command.ExpectedCount <= 0)
            {
                return Result<int>.Failure(400, Msg("InvalidUsers"));
            }

            var notify = new List<(long FormId, long StepId)>();
            var result = await _db.ExecuteInTranAsync(async () =>
            {
                await ReviewTaskLock.AcquireAsync(_db, _localization, exclusive: true);
                var users = await _db.Queryable<UserInfoEntity>().With(SqlWith.UpdLock)
                    .Where(user => user.UserId == source || user.UserId == target).OrderBy(user => user.UserId).ToListAsync();
                bool sourceExists = users.Any(user => user.UserId == source);
                bool targetAvailable = users.Any(user => user.UserId == target && user.IsEmployed == 1 && user.IsFreeze == 0);
                if (!sourceExists || !targetAvailable)
                {
                    return Result<int>.Failure(400, Msg("Unavailable"));
                }

                if (command.Kind == "Pending")
                {
                    var tasks = await _pending.GetCurrentTasks(source);
                    int count = tasks.DistinctBy(task => (task.FormId, task.StepId)).Count();
                    if (count != command.ExpectedCount)
                    {
                        return Result<int>.Failure(409, Msg("Changed"));
                    }

                    await _pending.Handover(tasks, target, _user.UserId);
                    notify = tasks.Select(task => (task.FormId, task.StepId!.Value)).Distinct().ToList();
                    return Result<int>.Ok(count, Msg("Success"));
                }

                var configs = await _repo.GetAssigned(source);
                if (configs.Count != command.ExpectedCount)
                {
                    return Result<int>.Failure(409, Msg("Changed"));
                }

                await _repo.ReplaceAssigned(configs, source, target, _user.UserId);
                return Result<int>.Ok(configs.Count, Msg("Success"));
            });

            if (result.Code == 200 && notify.Count > 0)
            {
                await _forms.SendReviewHandoverNotificationsAsync(notify, target, departure: false);
            }
            return result;
        }
    }
}
