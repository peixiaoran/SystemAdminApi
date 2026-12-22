using Microsoft.Extensions.Logging;
using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Commands;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Queries;
using SystemAdmin.Repository.SystemBasicMgmt.SystemMgmt;

namespace SystemAdmin.Service.SystemBasicMgmt.SystemMgmt
{
    public class RoleService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<RoleService> _logger;
        private readonly SqlSugarScope _db;
        private readonly RoleRepository _roleRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "SystemBasicMgmt.SystemMgmt.Role";

        public RoleService(CurrentUser loginuser, ILogger<RoleService> logger, SqlSugarScope db, RoleRepository roleRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _roleRepo = roleRepo;
            _localization = localization;
        }

        /// <summary>
        /// 新增角色
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> InsertRole(RoleInfoUpsert upsert)
        {
            var entity = new RoleInfoEntity
            {
                RoleId = SnowFlakeSingle.Instance.NextId(),
                RoleCode = upsert.RoleCode,
                RoleNameCn = upsert.RoleNameCn,
                RoleNameEn = upsert.RoleNameEn,
                Description = upsert.Description,
                CreatedBy = _loginuser.UserId,
                CreatedDate = DateTime.Now
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _roleRepo.InsertRole(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}InsertSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}InsertFailed"));
        }

        /// <summary>
        /// 删除角色
        /// </summary>
        /// <param name="roleId"></param>
        /// <returns></returns>
        public async Task<Result<int>> DeleteRole(string roleId)
        {
            // 查询角色是否被使用
            bool isRoleUsed = await _roleRepo.GetUserRoleIsExist(long.Parse(roleId));
            if (!isRoleUsed)
            {

                var txResult = await _db.ExecuteInTranAsync(async () =>
                {
                    // 删除角色
                    int delRoleCount = await _roleRepo.DeleteRole(long.Parse(roleId));
                    // 删除角色模块绑定
                    int delRoleModuleCount = await _roleRepo.DeleteRoleModule(long.Parse(roleId));
                    // 删除角色菜单绑定
                    int delRoleMenuCount = await _roleRepo.DeleteRoleMenu(long.Parse(roleId));

                    return new { delRoleCount };
                });
                var delRoleCount = txResult.delRoleCount;
                return delRoleCount >= 1
                        ? Result<int>.Ok(delRoleCount, _localization.ReturnMsg($"{_this}DeleteSuccess"))
                        : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
            }
            else
            {
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}RoleUsed"));
            }
        }

        /// <summary>
        /// 修改角色
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdateRole(RoleInfoUpsert upsert)
        {
            var entity = new RoleInfoEntity
            {
                RoleId = long.Parse(upsert.RoleId),
                RoleCode = upsert.RoleCode,
                RoleNameCn = upsert.RoleNameCn,
                RoleNameEn = upsert.RoleNameEn,
                Description = upsert.Description,
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = DateTime.Now
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _roleRepo.UpdateRole(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}UpdateSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}UpdateFailed"));
        }

        /// <summary>
        /// 查询角色实体
        /// </summary>
        /// <param name="roleId"></param>
        /// <returns></returns>
        public async Task<Result<RoleInfoDto>> GetRoleEntity(string roleId)
        {
            var entity = await _roleRepo.GetRoleEntity(long.Parse(roleId));
            return Result<RoleInfoDto>.Ok(entity, "");
        }

        /// <summary>
        /// 查询角色分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<RoleInfoDto>> GetRolePage(GetRoleInfoPage getPage)
        {
            return await _roleRepo.GetRolePage(getPage);
        }

        /// <summary>
        /// 查询角色模块菜单权限配置
        /// </summary>
        /// <param name="getConfig"></param>
        /// <returns></returns>
        public async Task<Result<List<RoleModuleDto>>> GetRolePermissionConfig(GetRolePermissionConfig getConfig)
        {
            var list = await _roleRepo.GetRolePermissionConfig(long.Parse(getConfig.RoleId));
            return Result<List<RoleModuleDto>>.Ok(list, "");
        }

        /// <summary>
        /// 修改角色模块菜单权限配置
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdateRolePermissionConfig(RolePermissionUpsert upsert)
        {
            var roleId = long.Parse(upsert.RoleId);
            var selectedModuleIds = upsert.SelectedModuleIds
                                           .Where(moduleId => long.TryParse(moduleId, out _))
                                           .Select(long.Parse)
                                           .Distinct()
                                           .ToList();

            // 只保留已选模块下的菜单，避免取消模块后仍残留该模块的菜单绑定
            var allowedMenuIds = (await _roleRepo.GetMenuIds(selectedModuleIds)).ToHashSet();
            var selectedMenuIds = upsert.SelectedMenuIds
                                         .Where(menuId => long.TryParse(menuId, out _))
                                         .Select(long.Parse)
                                         .Distinct()
                                         .Where(allowedMenuIds.Contains)
                                         .ToList();

            var userId = _loginuser.UserId;
            var now = DateTime.Now;

            await _db.ExecuteInTranAsync(async () =>
            {
                await _roleRepo.DeleteRoleModule(roleId);
                await _roleRepo.DeleteRoleMenu(roleId);

                var roleModuleList = selectedModuleIds
                    .Select(moduleId => new RoleModuleEntity
                    {
                        RoleId = roleId,
                        ModuleId = moduleId,
                        CreatedBy = userId,
                        CreatedDate = now,
                        ModifiedBy = userId,
                        ModifiedDate = now
                    }).ToList();
                await _roleRepo.InsertRoleModule(roleModuleList);

                var roleMenuList = selectedMenuIds
                    .Select(menuId => new RoleMenuEntity
                    {
                        RoleId = roleId,
                        MenuId = menuId,
                        CreatedBy = userId,
                        CreatedDate = now,
                        ModifiedBy = userId,
                        ModifiedDate = now
                    }).ToList();
                await _roleRepo.InsertRoleMenu(roleMenuList);
            });

            return Result<int>.Ok(selectedModuleIds.Count, _localization.ReturnMsg($"{_this}RolePermissionUpdateSuccess"));
        }
    }
}
