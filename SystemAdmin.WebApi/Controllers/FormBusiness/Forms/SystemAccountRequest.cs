using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.Forms.OverseasTripApp.Dto;
using SystemAdmin.Model.FormBusiness.Forms.SystemAccountRequest.Commands;
using SystemAdmin.Model.FormBusiness.Forms.SystemAccountRequest.Dto;
using DepartmentDropDto = SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto.DepartmentDropDto;
using NationalityDropDto = SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto.NationalityDropDto;
using SystemAdmin.Service.FormBusiness.Forms;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.Forms
{
    /// <summary>
    /// 系统账号申请单接口
    /// </summary>
    [JwtAuthorize]
    [Route("api/FormBusiness/Forms/[controller]/[action]")]
    [ApiController]
    public class SystemAccountRequest : ControllerBase
    {
        private readonly SystemAccountRequestService _systemAccountRequestService;
        public SystemAccountRequest(SystemAccountRequestService systemAccountRequestService)
        {
            _systemAccountRequestService = systemAccountRequestService;
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[系统账号申请单] 厂区下拉")]
        public Task<Result<List<SiteDropDto>>> GetSiteDrop()
            => _systemAccountRequestService.GetSiteDrop();

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[系统账号申请单] 部门下拉")]
        public Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
            => _systemAccountRequestService.GetDepartmentDrop();

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[系统账号申请单] 国籍下拉")]
        public Task<Result<List<NationalityDropDto>>> GetNationalityDrop()
            => _systemAccountRequestService.GetNationalityDrop();

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[系统账号申请单] 系统下拉框")]
        public Task<Result<List<SystemDropDto>>> GetSystemDrop()
            => _systemAccountRequestService.GetSystemDrop();

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[系统账号申请单] 系统权限下拉框")]
        public Task<Result<List<PermissionsDropDto>>> GetPermissionsDrop([FromForm] string system, [FromForm] string site)
            => _systemAccountRequestService.GetPermissionsDrop(system, site);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[系统账号申请单] 初始化系统账号申请单")]
        public Task<Result<SystemAccountRequestDto>> InitSystemAccountRequest([FromForm] string formTypeId)
            => _systemAccountRequestService.InitSystemAccountRequest(formTypeId);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[系统账号申请单] 查询系统账号申请单明细")]
        public Task<Result<SystemAccountRequestDto>> GetSystemAccountRequest([FromForm] string formId, [FromForm] string type)
            => _systemAccountRequestService.GetSystemAccountRequest(formId, type);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[系统账号申请单] 保存系统账号申请单")]
        public Task<Result<int>> SaveSystemAccountRequest([FromBody] SystemAccountRequestSave save)
            => _systemAccountRequestService.SaveSystemAccountRequest(save);
    }
}
