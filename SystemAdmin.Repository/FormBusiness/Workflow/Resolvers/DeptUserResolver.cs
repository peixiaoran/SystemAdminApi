using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewFlow.Dto;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 指定部门和职级
    /// </summary>
    public sealed class DeptUserResolver(SqlSugarScope db) : IReviewUserResolver
    {
        public Assignment Type => Assignment.DeptUser;

        public async Task<ReviewTarget?> ResolveAsync(ApplyFormDetail form, WorkflowStepEntity step, FlowContext? context)
        {
            var config = context == null
                ? await db.Queryable<WorkflowStepDeptUserEntity>().With(SqlWith.NoLock)
                    .FirstAsync(row => row.StepId == step.StepId)
                : context.DeptUserConfigMap.GetValueOrDefault(step.StepId);
            if (config == null) return null;

            var dept = context?.DeptMap.GetValueOrDefault(config.DepartmentId);
            if (context != null && dept == null) return null;
            return new ReviewTarget.Department(config.DepartmentId, config.PositionId, dept?.DepartmentLevelId);
        }
    }
}
