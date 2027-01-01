using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewFlow.Dto;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 按加审顺序点名人员
    /// </summary>
    public sealed class AddReviewResolver(SqlSugarScope db) : IReviewUserResolver
    {
        public Assignment Type => Assignment.AddReview;

        public async Task<ReviewTarget?> ResolveAsync(ApplyFormDetail form, WorkflowStepEntity step, FlowContext? context)
        {
            int? order = context == null
                ? await GetSortOrderAsync(db, step.StepId)
                : context.AddReviewConfigMap.GetValueOrDefault(step.StepId)?.SortOrder;
            if (order == null) return null;
            var users = context?.AddReviewUserIds(order.Value)
                ?? await GetUsersAsync(db, form.FormId, order.Value);
            return new ReviewTarget.Users(users);
        }

        internal static Task<int?> GetSortOrderAsync(SqlSugarScope db, long stepId)
            => db.Queryable<WorkflowStepAddReviewEntity>().With(SqlWith.NoLock)
                .Where(row => row.StepId == stepId).Select(row => (int?)row.SortOrder).FirstAsync();

        internal static Task<List<long>> GetUsersAsync(SqlSugarScope db, long formId, int order)
            => db.Queryable<FormAddReviewEntity>().With(SqlWith.NoLock)
                .Where(row => row.FormId == formId && row.SortOrder == order)
                .Select(row => row.UserId).ToListAsync();
    }
}
