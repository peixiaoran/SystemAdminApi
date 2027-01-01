using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewFlow.Dto;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 指定员工，逐人自动指派
    /// </summary>
    public sealed class AssignedUserResolver(SqlSugarScope db) : IReviewUserResolver
    {
        public Assignment Type => Assignment.AssignedUser;

        public async Task<ReviewTarget?> ResolveAsync(ApplyFormDetail form, WorkflowStepEntity step, FlowContext? context)
        {
            var configs = context == null
                ? await db.Queryable<WorkflowStepUserEntity>().With(SqlWith.NoLock)
                    .Where(row => row.StepId == step.StepId).OrderBy(row => row.UserId).ToListAsync()
                : context.UserConfigMap.GetValueOrDefault(step.StepId);
            if (configs == null) return null;
            return new ReviewTarget.Users(configs.Select(row => row.UserId).Distinct().ToList(), FallbackPerUser: true);
        }
    }
}
