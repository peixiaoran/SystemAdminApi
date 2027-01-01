using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Upsert;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewAction.Dto;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 表单审批操作
    /// </summary>
    public interface IFormReviewAction
    {
        /// <summary>
        /// 核准表单
        /// </summary>
        Task<Result<bool>> FromApprove(ApproveForm approveForm);

        /// <summary>
        /// 驳回表单
        /// </summary>
        Task<Result<bool>> FromReject(RejectForm rejectForm, long rejectStepId);

        /// <summary>
        /// 查询步骤审批人及代理人
        /// </summary>
        Task<List<UserAppointment>> GetStepReviewUser(long formId, WorkflowStepEntity stepInfo, long? reviewUserId = null);

        /// <summary>
        /// 作废表单
        /// </summary>
        Task<int> VoidForm(long formId, long loginUserId);

        /// <summary>
        /// 写入审批记录
        /// </summary>
        Task<int> InsertReviewRecords(long formId, long stepId, ReviewResult result, long? rejectStepId, List<UserAppointment> appointments, string? comment, ReviewType reviewType, long operatorUserId);
    }
}
