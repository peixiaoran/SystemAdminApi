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
        public async Task<Result<List<SysModuleInfoDto>>> GetModuleList()
        {
            return await _sysModuleMenuService.GetModuleList();
        }

        [HttpPost]
        [Tags("系统基础管理-Auth")]
        [EndpointSummary("[模块菜单] 查询菜单树")]
        public async Task<Result<List<SysMenuInfoDto>>> GetMenuTreeList([FromForm] string moduleId)
        {
            return await _sysModuleMenuService.GetMenuTreeList(moduleId);
        }
    }
}
