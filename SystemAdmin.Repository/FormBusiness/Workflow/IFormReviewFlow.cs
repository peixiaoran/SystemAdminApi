using SystemAdmin.Model.FormBusiness.Workflow.FormReviewFlow.Dto;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 审批流程查询
    /// </summary>
    public interface IFormReviewFlow
    {
        /// <summary>
        /// 查询完整审批流程
        /// </summary>
        Task<FormReview> GetFullReviewFlow(long formId);

        /// <summary>
        /// 查询可驳回步骤
        /// </summary>
        Task<List<RejectStepDrop>> GetRejectStepDrop(long formId);
    }
}
