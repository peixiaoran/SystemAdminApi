using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Commands;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Queries;
using SystemAdmin.Service.SystemBasicMgmt.SystemMgmt;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.SystemBasicMgmt.SystemMgmt
{
    /// <summary>
    /// 角色资料接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/SystemBasicMgmt/SystemMgmt/[controller]/[action]")]
    [ApiController]
    public class RoleInfo : ControllerBase
    {
        private readonly RoleService _roleService;
        public RoleInfo(RoleService roleService)
        {
            _roleService = roleService;
        }

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[角色信息] 新增角色")]
        public Task<Result<int>> InsertRole([FromBody] RoleInfoUpsert upsert)
            => _roleService.InsertRole(upsert);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[角色信息] 删除角色")]
        public Task<Result<int>> DeleteRole([FromForm] string roleId)
            => _roleService.DeleteRole(roleId);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[角色信息] 修改角色")]
        public Task<Result<int>> UpdateRole([FromBody] RoleInfoUpsert upsert)
            => _roleService.UpdateRole(upsert);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[角色信息] 查询角色实体")]
        public Task<Result<RoleInfoDto>> GetRoleEntity([FromForm] string roleId)
            => _roleService.GetRoleEntity(roleId);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[角色信息] 查询角色分页")]
        public Task<ResultPaged<RoleInfoDto>> GetRolePage([FromBody] GetRoleInfoPage getPage)
            => _roleService.GetRolePage(getPage);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[角色信息] 查询角色模块菜单权限配置")]
        public Task<Result<List<RoleModuleDto>>> GetRolePermissionConfig([FromBody] GetRolePermissionConfig getConfig)
            => _roleService.GetRolePermissionConfig(getConfig);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[角色信息] 修改角色模块菜单权限配置")]
        public Task<Result<int>> UpdateRolePermissionConfig([FromBody] RolePermissionUpsert upsert)
            => _roleService.UpdateRolePermissionConfig(upsert);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[角色信息] 查询角色表单核查权限配置")]
        public Task<Result<List<RoleFormVerifyGroupDto>>> GetRoleFormVerifyConfig([FromBody] GetRoleFormVerifyConfig getConfig)
            => _roleService.GetRoleFormVerifyConfig(getConfig);

        [HttpPost]
        [Tags("系统基础管理-系统管理模块")]
        [EndpointSummary("[角色信息] 修改角色表单核查权限配置")]
        public Task<Result<int>> UpdateRoleFormVerifyConfig([FromBody] RoleFormVerifyUpsert upsert)
            => _roleService.UpdateRoleFormVerifyConfig(upsert);
    }
}
