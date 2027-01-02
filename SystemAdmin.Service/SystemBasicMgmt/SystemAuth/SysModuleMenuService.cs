using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.SystemBasicMgmt.SystemAuth.Dto;
using SystemAdmin.Repository.SystemBasicMgmt.SystemAuth;

namespace SystemAdmin.Service.SystemBasicMgmt.SystemAuth
{
    /// <summary>
    /// 模块菜单权限服务类
    /// </summary>
    public class SysModuleMenuService
    {
        private readonly CurrentUser _loginuser;
        private readonly SysModuleMenuRepository _sysModuleMenuRepo;

        public SysModuleMenuService(CurrentUser loginuser, SysModuleMenuRepository sysModuleMenuRepo)
        {
            _loginuser = loginuser;
            _sysModuleMenuRepo = sysModuleMenuRepo;
        }

        /// <summary>
        /// 查询模块列表
        /// </summary>
        public async Task<Result<List<SysModuleInfoDto>>> GetModuleList()
        {
            var moduleList = await _sysModuleMenuRepo.GetModuleList(_loginuser.UserId);
            return Result<List<SysModuleInfoDto>>.Ok(moduleList, "");
        }

        /// <summary>
        /// 查询当前用户可访问的路由路径（模块路径 + 菜单路径）
        /// </summary>
        public async Task<Result<List<string>>> GetUserRoutePathList()
        {
            var modulePathList = await _sysModuleMenuRepo.GetModulePathList(_loginuser.UserId);
            var menuPathList = await _sysModuleMenuRepo.GetMenuPathList(_loginuser.UserId);
            var pathList = modulePathList.Concat(menuPathList)
                                         .Where(path => !string.IsNullOrWhiteSpace(path))
                                         .Distinct()
                                         .ToList();
            return Result<List<string>>.Ok(pathList, "");
        }

        /// <summary>
        /// 查询菜单树
        /// </summary>
        public async Task<Result<List<SysMenuInfoDto>>> GetMenuTreeList(string moduleId)
        {
            var menuTree = await _sysModuleMenuRepo.GetMenuTreeList(long.Parse(moduleId), _loginuser.UserId);
            return Result<List<SysMenuInfoDto>>.Ok(menuTree, "");
        }
    }
}
