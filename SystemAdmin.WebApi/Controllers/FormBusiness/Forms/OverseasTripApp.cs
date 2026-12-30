using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.Forms.OverseasTripApp.Commands;
using SystemAdmin.Model.FormBusiness.Forms.OverseasTripApp.Dto;
using SystemAdmin.Service.FormBusiness.Forms;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.Forms
{
    /// <summary>
    /// 出差申请单接口
    /// </summary>
    [JwtAuthorize]
    [Route("api/FormBusiness/Forms/[controller]/[action]")]
    [ApiController]
    public class OverseasTripApp : ControllerBase
    {
        private readonly OverseasTripAppService _overseasTripAppService;
        public OverseasTripApp(OverseasTripAppService overseasTripAppService)
        {
            _overseasTripAppService = overseasTripAppService;
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[出差单] 交通方式下拉")]
        public Task<Result<List<TravelModeDropDto>>> GetTravelModeDrop()
            => _overseasTripAppService.GetTravelModeDrop();

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[出差单] 厂区下拉")]
        public Task<Result<List<SiteDropDto>>> GetSiteDrop()
            => _overseasTripAppService.GetSiteDrop();

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[出差单] 初始化出差单")]
        public Task<Result<OverseasTripAppDto>> InitOverseasTripApp([FromForm] string formTypeId)
            => _overseasTripAppService.InitOverseasTripApp(formTypeId);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[出差单] 查询出差单明细")]
        public Task<Result<OverseasTripAppDto>> GetOverseasTripApp([FromForm] string formId, [FromForm] string type)
            => _overseasTripAppService.GetOverseasTripApp(formId, type);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[出差单] 出差单送审校验")]
        public Task<Result<bool>> ValidateOverseasTripApp([FromForm] string formId)
            => _overseasTripAppService.ValidateOverseasTripApp(formId);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[出差单] 保存出差单")]
        public Task<Result<int>> SaveOverseasTripApp([FromBody] OverseasTripAppSave save)
            => _overseasTripAppService.SaveOverseasTripApp(save);
    }
}
