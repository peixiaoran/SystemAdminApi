using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.SystemBasicMgmt.SystemAuth.Dto;
using SystemAdmin.Service.SystemBasicMgmt.SystemAuth;

namespace SystemAdmin.WebApi.Controllers.SystemBasicMgmt.SystemAuth
{
    /// <summary>
    /// 模块菜单权限接口
    /// </summary>
    [JwtAuthorize]
    [Route("api/SystemBasicMgmt/SystemAuth/[controller]/[action]")]
    [ApiController]
    public class SysModuleMenu : ControllerBase
    {
        private readonly SysModuleMenuService _sysModuleMenuService;

        public SysModuleMenu(SysModuleMenuService sysModuleMenuService)
        {
            _sysModuleMenuService = sysModuleMenuService;
        }

        [HttpPost]
        [Tags("系统基础管理-Auth")]
        [EndpointSummary("[模块菜单] 查询模块")]
        public Task<Result<List<SysModuleInfoDto>>> GetModuleList()
            => _sysModuleMenuService.GetModuleList();

        [HttpPost]
        [Tags("系统基础管理-Auth")]
        [EndpointSummary("[模块菜单] 查询当前用户可访问的路由路径")]
        public Task<Result<List<string>>> GetUserRoutePathList()
            => _sysModuleMenuService.GetUserRoutePathList();

        [HttpPost]
        [Tags("系统基础管理-Auth")]
        [EndpointSummary("[模块菜单] 查询菜单树")]
        public Task<Result<List<SysMenuInfoDto>>> GetMenuTreeList([FromForm] string moduleId)
            => _sysModuleMenuService.GetMenuTreeList(moduleId);
    }
}
