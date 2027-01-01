using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewFlow.Dto;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 组织架构与职能指派
    /// </summary>
    public sealed class OrgFunctionAssignmentResolver(SqlSugarScope db) : IReviewUserResolver
    {
        public Assignment Type => Assignment.OrgFunction;

        public async Task<ReviewTarget?> ResolveAsync(ApplyFormDetail form, WorkflowStepEntity step, FlowContext? context)
        {
            var config = context == null
                ? await db.Queryable<WorkflowStepOrgFunctionEntity>().FirstAsync(row => row.StepId == step.StepId)
                : context.OrgFunctionConfigMap.GetValueOrDefault(step.StepId);
            if (config == null) return null;

            var candidates = context?.OrgFunctionDepartments
                ?? await OrgFunctionResolver.Resolve(db, form.DeptId, [config]);
            return candidates.TryGetValue(step.StepId, out var departments)
                ? new ReviewTarget.Function(departments, config.PositionId)
                : null;
        }
    }
}
