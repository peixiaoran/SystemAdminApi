using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Commands;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Dto;
using SystemAdmin.Service.SystemBasicMgmt.SystemBasicData;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.SystemBasicMgmt.SystemBasicData
{
    /// <summary>
    /// 个人资料接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/SystemBasicMgmt/SystemBasicData/[controller]/[action]")]
    [ApiController]
    public class PersonalInfo : ControllerBase
    {
        private readonly PersonalInfoService _personalInfoService;
        public PersonalInfo(PersonalInfoService personalInfoService)
        {
            _personalInfoService = personalInfoService;
        }

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[个人信息] 职业下拉")]
        public Task<Result<List<UserLaborDropDto>>> GetLaborDrop()
            => _personalInfoService.GetLaborDrop();

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[个人信息] 部门下拉")]
        public Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
            => _personalInfoService.GetDepartmentDrop();

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[个人信息] 职级下拉")]
        public Task<Result<List<PositionDropDto>>> GetPositionDrop()
            => _personalInfoService.GetPositionDrop();

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[个人信息] 角色下拉")]
        public Task<Result<List<RoleInfoDropDto>>> GetRoleDrop()
            => _personalInfoService.GetRoleDrop();

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[个人信息] 上传用户头像")]
        public Task<Result<string>> UploadAvatar([FromForm] string userId, IFormFile file)
            => _personalInfoService.UploadAvatar(userId, file);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[个人信息] 查询个人信息实体")]
        public Task<Result<PersonalInfoDto>> GetPersonalInfoEntity()
            => _personalInfoService.GetPersonalInfoEntity();

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[个人信息] 修改个人信息")]
        public Task<Result<int>> UpdatePersonalInfo([FromBody] PersonalInfoUpsert upsert)
            => _personalInfoService.UpdatePersonalInfo(upsert);
    }
}
