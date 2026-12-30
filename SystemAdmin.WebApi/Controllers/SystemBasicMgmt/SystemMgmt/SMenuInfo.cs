using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Queries;
using SystemAdmin.Service.SystemBasicMgmt.SystemMgmt;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.SystemBasicMgmt.SystemMgmt
{
    /// <summary>
    /// 子菜单接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/SystemBasicMgmt/SystemMgmt/[controller]/[action]")]
    [ApiController]
    public class SMenuInfo : ControllerBase
    {
        private readonly SMenuInfoService _sMenuInfoService;
        public SMenuInfo(SMenuInfoService sMenuInfoService)
        {
            _sMenuInfoService = sMenuInfoService;
        }

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[二级菜单信息] 模块下拉")]
        public Task<Result<List<ModuleDropDto>>> GetModuleDrop()
            => _sMenuInfoService.GetModuleDrop();

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[二级菜单信息] 一级菜单下拉")]
        public Task<Result<List<MenuDropDto>>> GetPMenuDrop([FromForm] string moduleId)
            => _sMenuInfoService.GetPMenuDrop(moduleId);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[二级菜单信息] 新增二级菜单")]
        public Task<Result<int>> InsertSMenu([FromBody] MenuInfoUpsert upsert)
            => _sMenuInfoService.InsertSMenu(upsert);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[二级菜单信息] 删除二级菜单")]
        public Task<Result<int>> DeleteSMenu([FromForm] string menuId)
            => _sMenuInfoService.DeleteSMenu(menuId);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[二级菜单信息] 修改二级菜单")]
        public Task<Result<int>> UpdateSMenu([FromBody] MenuInfoUpsert upsert)
            => _sMenuInfoService.UpdateSMenu(upsert);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[二级菜单信息] 查询二级菜单实体")]
        public Task<Result<MenuInfoDto>> GetSMenuEntity([FromForm] string menuId)
            => _sMenuInfoService.GetSMenuEntity(menuId);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[二级菜单信息] 查询二级菜单分页")]
        public Task<ResultPaged<MenuInfoDto>> GetSMenuPage([FromBody] GetMenuInfoPage getPage)
            => _sMenuInfoService.GetSMenuPage(getPage);
    }
}
