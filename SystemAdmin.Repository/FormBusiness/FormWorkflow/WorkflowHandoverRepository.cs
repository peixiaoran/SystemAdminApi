using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Dto;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Queries;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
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
                .OrderBy(user => user.UserNo).OrderBy(user => user.UserId)
                .Select((user, dept, position) => new UserInfoPageDto
                {
                    UserId = user.UserId, UserNo = user.UserNo, UserNameCn = user.UserNameCn, UserNameEn = user.UserNameEn,
                    DepartmentName = _lang.IsChinese ? dept.DepartmentNameCn : dept.DepartmentNameEn,
                    PositionName = _lang.IsChinese ? position.PositionNameCn : position.PositionNameEn,
                    IsEmployed = user.IsEmployed, IsFreeze = user.IsFreeze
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
        /// 构建指定人员配置查询
        /// </summary>
        internal ISugarQueryable<WorkflowStepUserEntity> AssignedQuery(long source)
        {
            string assigned = Assignment.AssignedUser.ToEnumString();
            return _db.Queryable<WorkflowStepUserEntity>()
                .InnerJoin<WorkflowStepEntity>((config, step) => config.StepId == step.StepId)
                .Where((config, step) => config.UserId == source && step.IsStartStep == 0 && step.Assignment == assigned)
                .Select((config, step) => config);
        }

        /// <summary>
        /// 构建交接影响范围查询
        /// </summary>
        internal ISugarQueryable<WorkflowHandoverItemDto> PreviewQuery(WorkflowHandoverQuery query, long source)
        {
            if (query.Kind == "Pending")
            {
                return _pending.CurrentTasksQuery(source).MergeTable()
                    .InnerJoin<FormInstanceEntity>((task, form) => task.FormId == form.FormId)
                    .InnerJoin<WorkflowStepEntity>((task, form, step) => task.StepId == step.StepId)
                    .InnerJoin<FormTypeEntity>((task, form, step, type) => step.FormTypeId == type.FormTypeId)
                    .Select((task, form, step, type) => new WorkflowHandoverItemDto
                    {
                        FormId = task.FormId, StepId = step.StepId, FormNo = form.FormNo,
                        FormTypeName = _lang.IsChinese ? type.FormTypeNameCn : type.FormTypeNameEn,
                        StepName = _lang.IsChinese ? step.StepNameCn : step.StepNameEn, ReviewMode = step.ReviewMode
                    }).Distinct().MergeTable().OrderBy(row => row.FormId).OrderBy(row => row.StepId);
            }

            return AssignedQuery(source).MergeTable()
                .InnerJoin<WorkflowStepEntity>((config, step) => config.StepId == step.StepId)
                .InnerJoin<FormTypeEntity>((config, step, type) => step.FormTypeId == type.FormTypeId)
                .Select((config, step, type) => new WorkflowHandoverItemDto
                {
                    FormId = 0, StepId = step.StepId, FormNo = "",
                    FormTypeName = _lang.IsChinese ? type.FormTypeNameCn : type.FormTypeNameEn,
                    StepName = _lang.IsChinese ? step.StepNameCn : step.StepNameEn, ReviewMode = step.ReviewMode
                }).MergeTable().OrderBy(row => row.StepId);
        }

        /// <summary>
        /// 分页查询交接影响范围
        /// </summary>
        public async Task<ResultPaged<WorkflowHandoverItemDto>> GetPreviewPage(WorkflowHandoverQuery query, long source)
        {
            RefAsync<int> total = 0;
            var rows = await PreviewQuery(query, source).ToPageListAsync(query.PageIndex, query.PageSize, total);
            return ResultPaged<WorkflowHandoverItemDto>.Ok(rows, total, "");
        }

        /// <summary>
        /// 查询原人员的指定审批配置
        /// </summary>
        public Task<List<WorkflowStepUserEntity>> GetAssigned(long source) => AssignedQuery(source).ToListAsync();

        /// <summary>
        /// 替换指定审批人员配置，保留当前待审
        /// </summary>
        public async Task ReplaceAssigned(List<WorkflowStepUserEntity> configs, long source, long target, long operatorId)
        {
            var now = DateTime.Now;
            foreach (var config in configs)
            {
                bool exists = await _db.Queryable<WorkflowStepUserEntity>()
                    .Where(row => row.StepId == config.StepId && row.UserId == target).AnyAsync();
                await _db.Deleteable<WorkflowStepUserEntity>()
                    .Where(row => row.StepId == config.StepId && row.UserId == source).ExecuteCommandAsync();
                if (!exists)
                {
                    await _db.Insertable(new WorkflowStepUserEntity
                    {
                        StepId = config.StepId,
                        UserId = target,
                        CreatedBy = operatorId,
                        CreatedDate = now
                    }).ExecuteCommandAsync();
                }

                await _db.Updateable<WorkflowStepEntity>()
                    .SetColumns(step => new WorkflowStepEntity { ModifiedBy = operatorId, ModifiedDate = now })
                    .Where(step => step.StepId == config.StepId).ExecuteCommandAsync();
            }
        }
    }
}
