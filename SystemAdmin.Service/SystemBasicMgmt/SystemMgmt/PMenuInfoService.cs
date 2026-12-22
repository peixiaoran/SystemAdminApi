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
    public class PMenuInfoService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<PMenuInfoService> _logger;
        private readonly SqlSugarScope _db;
        private readonly PMenuRepository _pMenuRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "SystemBasicMgmt.SystemMgmt.PMenu";

        public PMenuInfoService(CurrentUser loginuser, ILogger<PMenuInfoService> logger, SqlSugarScope db, PMenuRepository pMenuRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _pMenuRepo = pMenuRepo;
            _localization = localization;
        }

        /// <summary>
        /// 模块下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<ModuleDropDto>>> GetModuleDrop()
        {
            var drop = await _pMenuRepo.GetModuleDrop();
            return Result<List<ModuleDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 新增一级菜单
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> InsertPMenu(MenuInfoUpsert upsert)
        {
            var entity = new MenuInfoEntity
            {
                MenuId = SnowFlakeSingle.Instance.NextId(),
                ParentMenuId = 0,
                ModuleId = long.Parse(upsert.ModuleId),
                MenuNameCn = upsert.MenuNameCn,
                MenuNameEn = upsert.MenuNameEn,
                MenuCode = upsert.MenuCode,
                MenuType = MenuType.PrimaryMenu.ToEnumString(),
                RoutePath = upsert.RoutePath,
                MenuIcon = upsert.MenuIcon,
                SortOrder = upsert.SortOrder,
                Path = upsert.Path,
                CreatedBy = _loginuser.UserId,
                CreatedDate = DateTime.Now,
                Remark = upsert.Remark
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _pMenuRepo.InsertPMenu(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}InsertSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}InsertFailed"));
        }

        /// <summary>
        /// 删除一级菜单
        /// </summary>
        /// <param name="menuId"></param>
        /// <returns></returns>
        public async Task<Result<int>> DeletePMenu(string menuId)
        {
            if (!long.TryParse(menuId, out var id))
            {
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
            }

            var delPMenuCount = 0;
            await _db.ExecuteInTranAsync(async () =>
            {
                // 先清理子菜单及绑定，再删除一级菜单本身
                var sMenuIds = await _pMenuRepo.GetSMenuIds(id);
                await _pMenuRepo.DeleteRoleSMenu(sMenuIds);
                await _pMenuRepo.DeleteRolePMenu(id);
                await _pMenuRepo.DeleteSMenu(id);
                delPMenuCount = await _pMenuRepo.DeletePMenu(id);
            });

            return delPMenuCount >= 1
                    ? Result<int>.Ok(delPMenuCount, _localization.ReturnMsg($"{_this}DeleteSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
        }

        /// <summary>
        /// 修改一级菜单
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdatePMenu(MenuInfoUpsert upsert)
        {
            var entity = new MenuInfoEntity
            {
                MenuId = long.Parse(upsert.MenuId),
                ModuleId = long.Parse(upsert.ModuleId),
                MenuNameCn = upsert.MenuNameCn,
                MenuNameEn = upsert.MenuNameEn,
                RoutePath = upsert.RoutePath,
                MenuIcon = upsert.MenuIcon,
                SortOrder = upsert.SortOrder,
                Path = upsert.Path,
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = DateTime.Now,
                Redirect = upsert.Redirect,
                Remark = upsert.Remark
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _pMenuRepo.UpdatePMenu(entity);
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
        public async Task<Result<MenuInfoDto>> GetPMenuEntity(string menuId)
        {
            var entity = await _pMenuRepo.GetPMenuEntity(long.Parse(menuId));
            return Result<MenuInfoDto>.Ok(entity, "");
        }

        /// <summary>
        /// 查询一级菜单分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<MenuInfoDto>> GetPMenuPage(GetMenuInfoPage getPage)
        {
            var page = await _pMenuRepo.GetPMenuPage(getPage);
            return page;
        }
    }
}
