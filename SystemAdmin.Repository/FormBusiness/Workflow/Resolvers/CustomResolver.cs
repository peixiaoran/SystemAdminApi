using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewFlow.Dto;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 自定义角色或人员指派
    /// </summary>
    public sealed class CustomResolver(SqlSugarScope db, WorkflowCustomResolver personResolver) : IReviewUserResolver
    {
        public Assignment Type => Assignment.Custom;

        public async Task<ReviewTarget?> ResolveAsync(ApplyFormDetail form, WorkflowStepEntity step, FlowContext? context)
        {
            var config = context == null
                ? await db.Queryable<WorkflowStepCustomEntity>().With(SqlWith.NoLock)
                    .FirstAsync(row => row.StepId == step.StepId)
                : context.CustomConfigMap.GetValueOrDefault(step.StepId);
            if (config == null) return null;
            return await ResolveGuidanceAsync(personResolver, form.FormId, config.Guidance, step.ReviewMode);
        }

        internal static async Task<ReviewTarget?> ResolveGuidanceAsync(WorkflowCustomResolver personResolver, long formId, string guidance, string reviewMode)
        {
            var custom = await personResolver.Resolve(guidance, formId);
            if (custom == null) return null;
            return custom.UserIds.Count > 0
                ? new ReviewTarget.Users(custom.UserIds, PickOne: reviewMode == ReviewMode.Review.ToEnumString())
                : new ReviewTarget.Department(custom.DepartmentId, custom.PositionId, custom.DepartmentLevelId);
        }
    }
}
