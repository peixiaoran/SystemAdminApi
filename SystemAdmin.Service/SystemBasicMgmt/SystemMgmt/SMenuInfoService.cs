using Microsoft.Extensions.Logging;
using SqlSugar;
using SystemAdmin.Common.Enums.SystemBasicMgmt;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Queries;
using SystemAdmin.Repository.SystemBasicMgmt.SystemMgmt;

namespace SystemAdmin.Service.SystemBasicMgmt.SystemMgmt
{
    public class SMenuInfoService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<SMenuInfoService> _logger;
        private readonly SqlSugarScope _db;
        private readonly SMenuRepository _sMenuRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "SystemBasicMgmt.SystemMgmt.SMenu";

        public SMenuInfoService(CurrentUser loginuser, ILogger<SMenuInfoService> logger, SqlSugarScope db, SMenuRepository sMenuRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _sMenuRepo = sMenuRepo;
            _localization = localization;
        }

        /// <summary>
        /// 模块下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<ModuleDropDto>>> GetModuleDrop()
        {
            var drop = await _sMenuRepo.GetModuleDrop();
            return Result<List<ModuleDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 一级菜单下拉
        /// </summary>
        /// <param name="moduleId"></param>
        /// <returns></returns>
        public async Task<Result<List<MenuDropDto>>> GetPMenuDrop(string moduleId)
        {
            var drop = await _sMenuRepo.GetPMenuDrop(long.Parse(moduleId));
            return Result<List<MenuDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 新增菜单
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> InsertSMenu(MenuInfoUpsert upsert)
        {
            var entity = new MenuInfoEntity
            {
                MenuId = SnowFlakeSingle.Instance.NextId(),
                MenuCode = upsert.MenuCode,
                MenuNameCn = upsert.MenuNameCn,
                MenuNameEn = upsert.MenuNameEn,
                ParentMenuId = long.TryParse(upsert.ParentMenuId, out var iParentMenuId) ? iParentMenuId : null,
                ModuleId = long.Parse(upsert.ModuleId),
                MenuType = MenuType.SecondaryMenu.ToEnumString(),
                RoutePath = upsert.RoutePath,
                MenuIcon = upsert.MenuIcon,
                SortOrder = upsert.SortOrder,
                Path = upsert.Path,
                CreatedBy = _loginuser.UserId,
                CreatedDate = DateTime.Now,
                Redirect = upsert.Redirect,
                Remark = upsert.Remark
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _sMenuRepo.InsertSMenu(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}InsertSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}InsertFailed"));
        }

        /// <summary>
        /// 删除二级菜单
        /// </summary>
        /// <param name="menuId"></param>
        /// <returns></returns>
        public async Task<Result<int>> DeleteSMenu(string menuId)
        {
            if (!long.TryParse(menuId, out var id))
            {
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
            }

            var delSMenuCount = 0;
            await _db.ExecuteInTranAsync(async () =>
            {
                // 先清理角色菜单绑定，再删除二级菜单本身
                await _sMenuRepo.DeleteRoleSMenu(id);
                delSMenuCount = await _sMenuRepo.DeleteSMenu(id);
            });

            return delSMenuCount >= 1
                    ? Result<int>.Ok(delSMenuCount, _localization.ReturnMsg($"{_this}DeleteSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
        }

        /// <summary>
        /// 修改二级菜单
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdateSMenu(MenuInfoUpsert upsert)
        {
            var entity = new MenuInfoEntity
            {
                MenuId = long.Parse(upsert.MenuId),
                ModuleId = long.Parse(upsert.ModuleId),
                ParentMenuId = long.TryParse(upsert.ParentMenuId, out var iParentMenuId) ? iParentMenuId : null,
                MenuCode = upsert.MenuCode,
                MenuNameCn = upsert.MenuNameCn,
                MenuNameEn = upsert.MenuNameEn,
                Path = upsert.Path,
                MenuIcon = upsert.MenuIcon,
                SortOrder = upsert.SortOrder,
                RoutePath = upsert.RoutePath,
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = DateTime.Now,
                Redirect = upsert.Redirect,
                Remark = upsert.Remark
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _sMenuRepo.UpdateSMenu(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}UpdateSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}UpdateFailed"));
        }

        /// <summary>
        /// 查询菜单实体
        /// </summary>
        /// <param name="menuId"></param>
        /// <returns></returns>
        public async Task<Result<MenuInfoDto>> GetSMenuEntity(string menuId)
        {
            var entity = await _sMenuRepo.GetSMenuEntity(long.Parse(menuId));
            return Result<MenuInfoDto>.Ok(entity, "");
        }

        /// <summary>
        /// 查询菜单分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<MenuInfoDto>> GetSMenuPage(GetMenuInfoPage getPage)
        {
            var page = await _sMenuRepo.GetSMenuPage(getPage);
            return page;
        }
    }
}
