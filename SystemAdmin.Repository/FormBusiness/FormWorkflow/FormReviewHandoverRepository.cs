using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.Model.FormBusiness.FormOperate.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewAction.Entity;

namespace SystemAdmin.Repository.FormBusiness.FormWorkflow
{
    /// <summary>
    /// 审批交接数据访问类
    /// </summary>
    public class FormReviewHandoverRepository
    {
        /// <summary>
        /// 数据库上下文
        /// </summary>
        private readonly SqlSugarScope _db;
        /// <summary>
        /// 初始化待审批任务交接仓储
        /// </summary>
        public FormReviewHandoverRepository(SqlSugarScope db) => _db = db;

        /// <summary>
        /// 查询当前待审批任务，不含申请人待提交任务
        /// </summary>
        public Task<List<PendingReviewEntity>> GetCurrentTasks(long userId) => CurrentTasksQuery(userId).ToListAsync();

        /// <summary>
        /// 构建当前待审批任务查询
        /// </summary>
        internal ISugarQueryable<PendingReviewEntity> CurrentTasksQuery(long userId)
        {
            string reviewing = FormStatus.UnderReview.ToEnumString();
            string rejected = FormStatus.Rejected.ToEnumString();
            return _db.Queryable<PendingReviewEntity>()
                      .InnerJoin<FormInstanceEntity>((pending, form) => pending.FormId == form.FormId && pending.StepId == form.CurrentStepId)
                      .InnerJoin<WorkflowStepEntity>((pending, form, step) => pending.StepId == step.StepId)
                      .Where((pending, form, step) => pending.ReviewUserId == userId && step.IsStartStep == 0 &&
                          (form.FormStatus == reviewing || form.FormStatus == rejected))
                      .Select((pending, form, step) => pending);
        }

        /// <summary>
        /// 交接待审批任务，须在事务及排他任务锁内调用
        /// </summary>
        public async Task Handover(List<PendingReviewEntity> tasks, long toUserId, long operatorUserId)
        {
            var now = DateTime.Now;
            foreach (var task in tasks.DistinctBy(task => (task.FormId, task.StepId, task.ReviewUserId)))
            {
                // 接手人已在待签时保留原身份，否则继承原审批身份。
                bool alreadyPending = await _db.Queryable<PendingReviewEntity>()
                                               .Where(pending => pending.FormId == task.FormId &&
                                                   pending.StepId == task.StepId &&
                                                   pending.ReviewUserId == toUserId)
                                               .AnyAsync();
                await _db.Deleteable<PendingReviewEntity>()
                         .Where(pending => pending.FormId == task.FormId &&
                             pending.StepId == task.StepId &&
                             pending.ReviewUserId == task.ReviewUserId)
                         .ExecuteCommandAsync();
                if (!alreadyPending)
                {
                    // 接手人此前签过也需再次确认。
                    await _db.Insertable(new PendingReviewEntity
                    {
                        FormId = task.FormId,
                        StepId = task.StepId,
                        ReviewUserId = toUserId,
                        AppointmentType = task.AppointmentType
                    }).ExecuteCommandAsync();
                }

                await _db.Insertable(new FormReviewHandoverEntity
                {
                    HandoverId = SnowFlakeSingle.Instance.NextId(),
                    FormId = task.FormId,
                    StepId = task.StepId!.Value,
                    FromUserId = task.ReviewUserId,
                    ToUserId = toUserId,
                    FromAppointmentType = task.AppointmentType,
                    OperationUserId = operatorUserId,
                    HandoverDate = now
                }).ExecuteCommandAsync();
                await _db.Deleteable<FormNotifyTokenEntity>()
                         .Where(token => token.FormId == task.FormId && token.ReviewUserId == task.ReviewUserId)
                         .ExecuteCommandAsync();
            }
        }
    }
}
