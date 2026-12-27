using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Queries;
using SystemAdmin.Service.SystemBasicMgmt.SystemConfig;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.SystemBasicMgmt.SystemConfig
{
    /// <summary>
    /// 用户登录日志接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/SystemBasicMgmt/SystemConfig/[controller]/[action]")]
    [ApiController]
    public class UserLoginLog : ControllerBase
    {
        private readonly UserLoginLogService _userLoginLogService;

        public UserLoginLog(UserLoginLogService userLoginLogService)
        {
            _userLoginLogService = userLoginLogService;
        }

        [HttpPost]
        [Tags("系统基础管理-系统设定模块")]
        [EndpointSummary("[用户登录日志] 查询登录日志分页")]
        public async Task<ResultPaged<UserLogOutDto>> GetUserLoginLogPage([FromBody] GetUserLoginLogPage getPage)
        {
            return await _userLoginLogService.GetUserLoginLogPage(getPage);
        }
    }
}
