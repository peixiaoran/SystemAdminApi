using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Queries;
using SystemAdmin.Service.SystemBasicMgmt.SystemMgmt;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.SystemBasicMgmt.SystemMgmt
{
    /// <summary>
    /// 主菜单接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/SystemBasicMgmt/SystemMgmt/[controller]/[action]")]
    [ApiController]
    public class PMenuInfo : ControllerBase
    {
        private readonly PMenuInfoService _pMenuInfoService;
        public PMenuInfo(PMenuInfoService pMenuInfoService)
        {
            _pMenuInfoService = pMenuInfoService;
        }

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[一级菜单信息] 模块下拉")]
        public Task<Result<List<ModuleDropDto>>> GetModuleDrop()
            => _pMenuInfoService.GetModuleDrop();

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[一级菜单信息] 新增一级菜单")]
        public Task<Result<int>> InsertPMenu([FromBody] MenuInfoUpsert upsert)
            => _pMenuInfoService.InsertPMenu(upsert);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[一级菜单信息] 删除一级菜单")]
        public Task<Result<int>> DeletePMenu([FromForm] string menuId)
            => _pMenuInfoService.DeletePMenu(menuId);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[一级菜单信息] 修改一级菜单")]
        public Task<Result<int>> UpdatePMenu([FromBody] MenuInfoUpsert upsert)
            => _pMenuInfoService.UpdatePMenu(upsert);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[一级菜单信息] 查询一级菜单实体")]
        public Task<Result<MenuInfoDto>> GetPMenuEntity([FromForm] string menuId)
            => _pMenuInfoService.GetPMenuEntity(menuId);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[一级菜单信息] 查询一级菜单分页")]
        public Task<ResultPaged<MenuInfoDto>> GetPMenuPage([FromBody] GetMenuInfoPage getPage)
            => _pMenuInfoService.GetPMenuPage(getPage);
    }
}
