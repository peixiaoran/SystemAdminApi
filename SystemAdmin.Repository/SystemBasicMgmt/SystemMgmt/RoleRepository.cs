using Mapster;
using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Queries;

namespace SystemAdmin.Repository.SystemBasicMgmt.SystemMgmt
{
    /// <summary>
    /// 角色资料数据访问类
    /// </summary>
    public class RoleRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;

        public RoleRepository(SqlSugarScope db, Language lang)
        {
            _db = db;
            _lang = lang;
        }

        /// <summary>
        /// 新增角色
        /// </summary>
        public async Task<int> InsertRole(RoleInfoEntity entity)
        {
            return await _db.Insertable(entity).ExecuteCommandAsync();
        }

        /// <summary>
        /// 查询角色是否绑定用户
        /// </summary>
        public async Task<bool> GetUserRoleIsExist(long roleId)
        {
            return await _db.Queryable<UserRoleEntity>()
                            .With(SqlWith.NoLock)
                            .Where(role => role.RoleId == roleId)
                            .AnyAsync();
        }

        /// <summary>
        /// 删除角色
        /// </summary>
        public async Task<int> DeleteRole(long roleId)
        {
            return await _db.Deleteable<RoleInfoEntity>()
                            .Where(role => role.RoleId == roleId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 删除角色模块绑定
        /// </summary>
        public async Task<int> DeleteRoleModule(long roleId)
        {
            return await _db.Deleteable<RoleModuleEntity>()
                            .Where(role => role.RoleId == roleId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 删除角色菜单绑定
        /// </summary>
        public async Task<int> DeleteRoleMenu(long roleId)
        {
            return await _db.Deleteable<RoleMenuEntity>()
                            .Where(role => role.RoleId == roleId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 修改角色
        /// </summary>
        public async Task<int> UpdateRole(RoleInfoEntity entity)
        {
            return await _db.Updateable(entity)
                            .IgnoreColumns(role => new
                            {
                                role.CreatedBy,
                                role.CreatedDate,
                            }).Where(role => role.RoleId == entity.RoleId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 查询角色实体
        /// </summary>
        public async Task<RoleInfoDto> GetRoleEntity(long roleId)
        {
            var entity = await _db.Queryable<RoleInfoEntity>()
                                  .With(SqlWith.NoLock)
                                  .Where(role => role.RoleId == roleId)
                                  .FirstAsync();
            return entity.Adapt<RoleInfoDto>();
        }

        /// <summary>
        /// 查询角色分页
        /// </summary>
        public async Task<ResultPaged<RoleInfoDto>> GetRolePage(GetRoleInfoPage getPage)
        {
            RefAsync<int> totalCount = 0;
            var query = _db.Queryable<RoleInfoEntity>()
                           .With(SqlWith.NoLock);

            // 角色编码
            if (!string.IsNullOrEmpty(getPage.RoleCode))
            {
                query = query.Where(role => role.RoleCode.Contains(getPage.RoleCode));
            }
            // 角色名称
            if (!string.IsNullOrEmpty(getPage.RoleName))
            {
                query = query.Where(role =>
                    role.RoleNameCn.Contains(getPage.RoleName) ||
                    role.RoleNameEn.Contains(getPage.RoleName));
            }

            query = query.OrderBy(role => role.RoleCode);

            var rolePage = await query.ToPageListAsync(getPage.PageIndex, getPage.PageSize, totalCount);
            return ResultPaged<RoleInfoDto>.Ok(rolePage.Adapt<List<RoleInfoDto>>(), totalCount, "");
        }

        /// <summary>
        /// 查询角色模块菜单权限配置
        /// </summary>
        public async Task<List<RoleModuleDto>> GetRolePermissionConfig(long roleId)
        {
            var moduleList = await _db.Queryable<ModuleInfoEntity>()
                                      .With(SqlWith.NoLock)
                                      .LeftJoin<RoleModuleEntity>((module, rolemodule) => module.ModuleId == rolemodule.ModuleId && rolemodule.RoleId == roleId)
                                      .OrderBy((module, rolemodule) => module.SortOrder)
                                      .Select((module, rolemodule) => new RoleModuleDto
                                      {
                                          ModuleId = module.ModuleId,
                                          ModuleName = _lang.Locale == "zh-CN"
                                                       ? module.ModuleNameCn
                                                       : module.ModuleNameEn,
                                          IsChecked = SqlFunc.IsNull(rolemodule.RoleId, 0) > 0
                                      }).ToListAsync();

            var menuList = await _db.Queryable<MenuInfoEntity>()
                                    .With(SqlWith.NoLock)
                                    .LeftJoin<RoleMenuEntity>((menu, rolemenu) => menu.MenuId == rolemenu.MenuId && rolemenu.RoleId == roleId)
                                    .OrderBy((menu, rolemenu) => menu.SortOrder)
                                    .Select((menu, rolemenu) => new RoleMenuDto
                                    {
                                        ModuleId = menu.ModuleId,
                                        MenuId = menu.MenuId,
                                        ParentMenuId = menu.ParentMenuId,
                                        MenuName = _lang.Locale == "zh-CN"
                                                   ? menu.MenuNameCn
                                                   : menu.MenuNameEn,
                                        IsChecked = SqlFunc.IsNull(rolemenu.RoleId, 0) > 0
                                    }).ToListAsync();

            var menuGroups = menuList.GroupBy(menu => menu.ModuleId)
                                     .ToDictionary(group => group.Key, group => group.ToList());

            foreach (var module in moduleList)
            {
                if (menuGroups.TryGetValue(module.ModuleId, out var moduleMenus))
                {
                    module.MenuChildren = BuildMenuTree(moduleMenus);
                }
            }

            return moduleList;
        }

        /// <summary>
        /// 按父子关系组装菜单树
        /// </summary>
        private static List<RoleMenuDto> BuildMenuTree(List<RoleMenuDto> menuList)
        {
            var menuIds = menuList.Select(menu => menu.MenuId).ToHashSet();
            var childrenMap = menuList
                              .Where(menu => menu.ParentMenuId.HasValue && menuIds.Contains(menu.ParentMenuId.Value))
                              .GroupBy(menu => menu.ParentMenuId!.Value)
                              .ToDictionary(group => group.Key, group => group.ToList());

            foreach (var menu in menuList)
            {
                if (childrenMap.TryGetValue(menu.MenuId, out var children))
                {
                    menu.MenuChildren = children;
                }
            }

            return menuList
                  .Where(menu => !menu.ParentMenuId.HasValue || !menuIds.Contains(menu.ParentMenuId.Value))
                  .ToList();
        }

        /// <summary>
        /// 查询指定模块下的所有菜单Ids
        /// </summary>
        public async Task<List<long>> GetMenuIds(List<long> moduleIds)
        {
            if (moduleIds.Count == 0) return new List<long>();

            return await _db.Queryable<MenuInfoEntity>()
                            .With(SqlWith.NoLock)
                            .Where(menu => moduleIds.Contains(menu.ModuleId))
                            .Select(menu => menu.MenuId)
                            .ToListAsync();
        }

        /// <summary>
        /// 删除角色表单核查权限绑定
        /// </summary>
        public async Task<int> DeleteRoleFormVerify(long roleId)
        {
            return await _db.Deleteable<RoleFormVerifyEntity>()
                            .Where(roleformverify => roleformverify.RoleId == roleId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 查询角色表单核查权限配置
        /// </summary>
        public async Task<List<RoleFormVerifyGroupDto>> GetRoleFormVerifyConfig(long roleId)
        {
            var formGroups = await _db.Queryable<FormGroupEntity>()
                                      .With(SqlWith.NoLock)
                                      .OrderBy(formgroup => formgroup.SortOrder)
                                      .Select(formgroup => new RoleFormVerifyGroupDto
                                      {
                                          FormGroupId = formgroup.FormGroupId,
                                          FormGroupName = _lang.Locale == "zh-CN"
                                                          ? formgroup.FormGroupNameCn
                                                          : formgroup.FormGroupNameEn
                                      }).ToListAsync();

            var formTypes = await _db.Queryable<FormTypeEntity>()
                                     .With(SqlWith.NoLock)
                                     .LeftJoin<RoleFormVerifyEntity>((formtype, roleformverify) => formtype.FormTypeId == roleformverify.FormTypeId && roleformverify.RoleId == roleId)
                                     .OrderBy((formtype, roleformverify) => formtype.SortOrder)
                                     .Select((formtype, roleformverify) => new RoleFormVerifyTypeDto
                                     {
                                         FormGroupId = formtype.FormGroupId,
                                         FormTypeId = formtype.FormTypeId,
                                         FormTypeName = _lang.Locale == "zh-CN"
                                                        ? formtype.FormTypeNameCn
                                                        : formtype.FormTypeNameEn,
                                         IsChecked = SqlFunc.IsNull(roleformverify.RoleId, 0) > 0
                                     }).ToListAsync();

            var typeGroups = formTypes.GroupBy(formtype => formtype.FormGroupId)
                                      .ToDictionary(group => group.Key, group => group.ToList());

            return formGroups.Where(formgroup => typeGroups.ContainsKey(formgroup.FormGroupId))
                             .Select(formgroup =>
                             {
                                 formgroup.FormTypeChildren = typeGroups[formgroup.FormGroupId];
                                 return formgroup;
                             })
                             .ToList();
        }

        /// <summary>
        /// 查询指定表单类别Ids中存在的类别
        /// </summary>
        public async Task<List<long>> GetFormTypeIds(List<long> formTypeIds)
        {
            if (formTypeIds.Count == 0) return new List<long>();

            return await _db.Queryable<FormTypeEntity>()
                            .With(SqlWith.NoLock)
                            .Where(formtype => formTypeIds.Contains(formtype.FormTypeId))
                            .Select(formtype => formtype.FormTypeId)
                            .ToListAsync();
        }

        /// <summary>
        /// 新增角色表单核查权限绑定
        /// </summary>
        public async Task<int> InsertRoleFormVerify(List<RoleFormVerifyEntity> entityList)
        {
            if (entityList.Count == 0) return 0;

            return await _db.Insertable(entityList).ExecuteCommandAsync();
        }

        /// <summary>
        /// 新增角色模块绑定
        /// </summary>
        public async Task<int> InsertRoleModule(List<RoleModuleEntity> entityList)
        {
            if (entityList.Count == 0) return 0;

            return await _db.Insertable(entityList).ExecuteCommandAsync();
        }

        /// <summary>
        /// 新增角色菜单绑定
        /// </summary>
        public async Task<int> InsertRoleMenu(List<RoleMenuEntity> entityList)
        {
            if (entityList.Count == 0) return 0;

            return await _db.Insertable(entityList).ExecuteCommandAsync();
        }
    }
}
