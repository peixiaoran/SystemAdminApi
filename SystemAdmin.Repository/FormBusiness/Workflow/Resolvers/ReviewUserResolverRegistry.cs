using SystemAdmin.Common.Utilities;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewFlow.Dto;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 按步骤指派方式选择取人规则
    /// </summary>
    public sealed class ReviewUserResolverRegistry(IEnumerable<IReviewUserResolver> resolvers)
    {
        private readonly Dictionary<string, IReviewUserResolver> _resolvers =
            resolvers.ToDictionary(resolver => resolver.Type.ToEnumString());

        public Task<ReviewTarget?> ResolveAsync(ApplyFormDetail form, WorkflowStepEntity step, FlowContext? context = null)
            => _resolvers.TryGetValue(step.Assignment, out var resolver)
                ? resolver.ResolveAsync(form, step, context)
                : Task.FromResult<ReviewTarget?>(null);
    }
}
