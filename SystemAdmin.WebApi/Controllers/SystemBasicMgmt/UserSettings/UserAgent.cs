using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Commands;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Dto;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Queries;
using SystemAdmin.Service.SystemBasicMgmt.UserSettings;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.SystemBasicMgmt.UserSettings
{
    /// <summary>
    /// 用户代理接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/SystemBasicMgmt/UserSettings/[controller]/[action]")]
    [ApiController]
    public class UserAgent : ControllerBase
    {
        private readonly UserAgentService _userAgentService;
        public UserAgent(UserAgentService userAgentService)
        {
            _userAgentService = userAgentService;
        }

        [HttpPost]
        [Tags("系统基础管理-用户相关配置")]
        [EndpointSummary("[用户信息] 部门下拉")]
        public Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
            => _userAgentService.GetDepartmentDrop();

        [HttpPost]
        [Tags("系统基础管理-用户相关配置")]
        [EndpointSummary("[用户代理] 查询用户分页")]
        public Task<ResultPaged<UserAgentDto>> GetUserInfoPage([FromBody] GetUserAgentPage getPage)
            => _userAgentService.GetUserInfoPage(getPage);

        [HttpPost]
        [Tags("系统基础管理-用户相关配置")]
        [EndpointSummary("[用户代理] 查询可代理用户")]
        public Task<ResultPaged<UserAgentViewDto>> GetUserInfoAgentView([FromBody] GetUserAgentViewPage getPage)
            => _userAgentService.GetUserInfoAgentView(getPage);

        [HttpPost]
        [Tags("系统基础管理-用户相关配置")]
        [EndpointSummary("[用户代理] 新增用户代理人")]
        public Task<Result<int>> InsertUserAgent([FromBody] UserAgentUpsert upsert)
            => _userAgentService.InsertUserAgent(upsert);

        [HttpPost]
        [Tags("系统基础管理-用户相关配置")]
        [EndpointSummary("[用户代理] 删除用户代理人")]
        public Task<Result<int>> DeleteUserAgent([FromBody] UserAgentUpsert relation)
            => _userAgentService.DeleteUserAgent(relation);

        [HttpPost]
        [Tags("系统基础管理-用户相关配置")]
        [EndpointSummary("[用户代理] 查询用户代理了谁")]
        public Task<Result<List<UserAgentProactiveDto>>> GetUserAgentProactiveList([FromBody] GetUserAgentProactiveList getList)
            => _userAgentService.GetUserAgentProactiveList(getList);

        [HttpPost]
        [Tags("系统基础管理-用户相关配置")]
        [EndpointSummary("[用户代理] 查询用户被谁代理")]
        public Task<Result<List<UserAgentPassiveDto>>> GetUserAgentList([FromForm] string substituteUserId)
            => _userAgentService.GetUserAgentPassiveList(substituteUserId);
    }
}
