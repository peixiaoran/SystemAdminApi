using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewFlow.Dto;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 组织架构指派
    /// </summary>
    public sealed class OrgResolver(SqlSugarScope db) : IReviewUserResolver
    {
        public Assignment Type => Assignment.Org;

        public async Task<ReviewTarget?> ResolveAsync(ApplyFormDetail form, WorkflowStepEntity step, FlowContext? context)
        {
            var config = context == null
                ? await db.Queryable<WorkflowStepOrgEntity>().With(SqlWith.NoLock)
                    .FirstAsync(row => row.StepId == step.StepId)
                : context.OrgConfigMap.GetValueOrDefault(step.StepId);
            return config == null ? null : new ReviewTarget.Org(form.DeptId, config.DeptLeaveId, config.PositionId);
        }

        /// <summary>
        /// 申请人职级不低于配置职级时跳过
        /// </summary>
        internal static bool ShouldSkip(int applicantSort, int configuredSort) => applicantSort <= configuredSort;
    }
}
