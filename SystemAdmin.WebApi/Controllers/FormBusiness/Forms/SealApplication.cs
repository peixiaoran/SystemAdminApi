using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.Forms.SealApplication.Commands;
using SystemAdmin.Model.FormBusiness.Forms.SealApplication.Dto;
using SystemAdmin.Service.FormBusiness.FormExport;
using SystemAdmin.Service.FormBusiness.Forms;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.Forms
{
    /// <summary>
    /// 用印申请单接口
    /// </summary>
    [JwtAuthorize]
    [Route("api/FormBusiness/Forms/[controller]/[action]")]
    [ApiController]
    public class SealApplication : ControllerBase
    {
        private readonly SealApplicationService _sealApplicationService;
        private readonly FormPrintService _formPrintService;

        public SealApplication(SealApplicationService sealApplicationService, FormPrintService formPrintService)
        {
            _sealApplicationService = sealApplicationService;
            _formPrintService = formPrintService;
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[用印申请单] 查询下拉选项")]
        public async Task<Result<SealDropDto>> GetSealDrop()
        {
            return await _sealApplicationService.GetSealDrop();
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[用印申请单] 初始化用印申请单")]
        public async Task<Result<SealApplicationDto>> InitSealApplication([FromForm] string formTypeId)
        {
            return await _sealApplicationService.InitSealApplication(formTypeId);
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[用印申请单] 查询用印申请单明细")]
        public async Task<Result<SealApplicationDto>> GetSealApplication([FromForm] string formId, [FromForm] string type)
        {
            return await _sealApplicationService.GetSealApplication(formId, type);
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[用印申请单] 保存用印申请单")]
        public async Task<Result<int>> SaveSealApplication([FromBody] SealApplicationSave save)
        {
            return await _sealApplicationService.SaveSealApplication(save);
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[用印申请单] 用印申请单送审校验")]
        public async Task<Result<bool>> ValidateSealApplication([FromBody] SealApplicationSave save)
        {
            return await _sealApplicationService.ValidateSealApplication(save);
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[用印申请单] 打印PDF")]
        public async Task<IActionResult> PrintFormPdf([FromForm] string formId)
        {
            if (!long.TryParse(formId, out _))
            {
                return BadRequest();
            }

            var form = await _sealApplicationService.GetSealApplication(formId, "View");
            if (form.Code != 200)
            {
                return StatusCode(form.Code, form);
            }

            var result = await _formPrintService.PrintFormPdf(formId);
            if (result.Code != 200)
            {
                return StatusCode(result.Code, result);
            }

            return File(result.Data!.FileStream, result.Data.ContentType, result.Data.FileName);
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[用印申请单] 上传保管人用印单附件")]
        public async Task<Result<List<SealCustodianAttachmentDto>>> UploadCustodianAttachment([FromForm] string formId, List<IFormFile> files)
        {
            return await _sealApplicationService.UploadCustodianAttachment(formId, files);
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[用印申请单] 删除保管人用印单附件")]
        public async Task<Result<int>> DeleteCustodianAttachment([FromForm] string attachmentId)
        {
            return await _sealApplicationService.DeleteCustodianAttachment(attachmentId);
        }
    }
}
