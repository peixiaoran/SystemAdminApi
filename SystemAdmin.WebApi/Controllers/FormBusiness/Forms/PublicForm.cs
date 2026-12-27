using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Dto;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Queries;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Upsert;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewFlow.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Service.FormBusiness.Forms;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.Forms
{
    /// <summary>
    /// 表单公共操作接口
    /// </summary>
    [JwtAuthorize]
    [Route("api/FormBusiness/Forms/[controller]/[action]")]
    [ApiController]
    public class PublicForm : ControllerBase
    {
        private readonly PublicFormService _publicFormService;
        public PublicForm(PublicFormService publicFormService)
        {
            _publicFormService = publicFormService;
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[表单公共接口] 邮件Token")]
        [AllowAnonymous]
        public async Task<Result<FormNotifyReturnDto>> GetFormNotifyToken([FromForm] string token)
        {
            return await _publicFormService.GetFormNotifyToken(Response, token);
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[表单公共接口] 上传附件")]
        public async Task<Result<List<FormAttachmentDto>>> UploadAttachment([FromForm] string formId, List<IFormFile> files)
        {
            return await _publicFormService.UploadAttachment(formId, files);
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[表单公共接口] 删除附件")]
        public async Task<Result<int>> DeleteAttachment([FromForm] string attachmentId, [FromForm] string attachmentPath)
        {
            return await _publicFormService.DeleteAttachment(attachmentId, attachmentPath);
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[表单公共接口] 部门树下拉")]
        public async Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
        {
            return await _publicFormService.GetDepartmentDrop();
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[表单公共接口] 查询加审用户分页")]
        public async Task<ResultPaged<AddReviewUserDto>> GetAddReviewUserPage([FromBody] GetAddReviewUserPage getPage)
        {
            return await _publicFormService.GetAddReviewUserPage(getPage);
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[表单公共接口] 新增加审")]
        public async Task<Result<int>> InsertFormAddReview([FromBody] FormAddReviewUpsert upsert)
        {
            return await _publicFormService.InsertFormAddReview(upsert);
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[表单公共接口] 覆盖加审")]
        public async Task<Result<int>> UpdateFormAddReview([FromBody] List<FormAddReviewUpsert> upserts)
        {
            return await _publicFormService.UpdateFormAddReview(upserts);
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[表单公共接口] 删除加审")]
        public async Task<Result<int>> DeleteFormAddReview([FromForm] string formId, [FromForm] string userId, [FromForm] int sortOrder)
        {
            return await _publicFormService.DeleteFormAddReview(formId, userId, sortOrder);
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[表单公共接口] 可驳回步骤")]
        public async Task<Result<List<RejectStepDrop>>> GetRejectStepDrop([FromForm] string formId)
        {
            return await _publicFormService.GetRejectStepDrop(formId);
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[表单公共接口] 表单流程")]
        public async Task<Result<FormReview>> GetFullReviewFlow([FromForm] string formId)
        {
            return await _publicFormService.GetFullReviewFlow(formId);
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[表单公共接口] 表单核准")]
        public async Task<Result<ReviewResultDto>> FromApprove([FromBody] ApproveForm reviewForm)
        {
            return await _publicFormService.FromApprove(reviewForm);
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[表单公共接口] 表单驳回")]
        public async Task<Result<ReviewResultDto>> FromReject([FromBody] RejectForm rejectForm)
        {
            return await _publicFormService.FromReject(rejectForm);
        }
    }
}
