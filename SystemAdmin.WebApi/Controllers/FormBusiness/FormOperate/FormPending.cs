using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.FormOperate.Dto;
using SystemAdmin.Model.FormBusiness.FormOperate.Queries;
using SystemAdmin.Service.FormBusiness.FormOperate;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.FormOperate
{
    /// <summary>
    /// 待审表单接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/FormBusiness/FormOperate/[controller]/[action]")]
    [ApiController]
    public class FormPending : ControllerBase
    {
        private readonly FormPendingService _formPendingService;
        public FormPending(FormPendingService formPendingService)
        {
            _formPendingService = formPendingService;
        }

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[待审表单列表] 表单组别下拉")]
        public Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
            => _formPendingService.GetFormGroupDrop();

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[待审表单列表] 表单类别下拉")]
        public Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop([FromForm] string formGroupId)
            => _formPendingService.GetFormTypeDrop(formGroupId);

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[待审表单列表] 查询待送审分页")]
        public Task<ResultPaged<FormPendingDto>> GetPendingSubmitPage([FromBody] GetFormPendingPage getpage)
            => _formPendingService.GetPendingSubmitPage(getpage);

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[待审表单列表] 查询待审批分页")]
        public Task<ResultPaged<FormPendingDto>> GetPendingReviewPage([FromBody] GetFormPendingPage getpage)
            => _formPendingService.GetPendingReviewPage(getpage);

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[待审表单列表] 查询待审批人")]
        public Task<Result<List<FormPendingUserDto>>> GetFormPendingUsers([FromForm] string formId)
            => _formPendingService.GetFormPendingUsers(formId);

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[待审表单列表] 表单作废")]
        public Task<Result<int>> VoidedForm([FromForm] string formId)
            => _formPendingService.VoidedForm(formId);
    }
}
