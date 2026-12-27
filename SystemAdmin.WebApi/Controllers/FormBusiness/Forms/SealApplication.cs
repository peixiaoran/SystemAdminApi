using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.Forms.SealApplication.Commands;
using SystemAdmin.Model.FormBusiness.Forms.SealApplication.Dto;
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

        public SealApplication(SealApplicationService sealApplicationService)
        {
            _sealApplicationService = sealApplicationService;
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
