using Microsoft.Extensions.Logging;
using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Queries;
using SystemAdmin.Repository.SystemBasicMgmt.SystemMgmt;

namespace SystemAdmin.Service.SystemBasicMgmt.SystemMgmt
{
    public class ModuleInfoService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<ModuleInfoService> _logger;
        private readonly SqlSugarScope _db;
        private readonly ModuleRepository _moduleRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "SystemBasicMgmt.SystemMgmt.Module";

        public ModuleInfoService(CurrentUser loginuser, ILogger<ModuleInfoService> logger, SqlSugarScope db, ModuleRepository moduleRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _moduleRepo = moduleRepo;
            _localization = localization;
        }

        /// <summary>
        /// 新增模块
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> InsertModule(ModuleInfoUpsert upsert)
        {
            var entity = new ModuleInfoEntity()
            {
                ModuleId = SnowFlakeSingle.Instance.NextId(),
                ModuleNameCn = upsert.ModuleNameCn,
                ModuleNameEn = upsert.ModuleNameEn,
                ModuleCode = upsert.ModuleCode,
                ModuleIcon = upsert.ModuleIcon,
                SortOrder = upsert.SortOrder,
                Path = upsert.Path,
                CreatedBy = _loginuser.UserId,
                CreatedDate = DateTime.Now,
                RemarkCh = upsert.RemarkCh,
                RemarkEn = upsert.RemarkEn
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _moduleRepo.InsertModule(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}InsertSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}InsertFailed"));
        }

        /// <summary>
        /// 删除模块
        /// </summary>
        /// <param name="moduleId"></param>
        /// <returns></returns>
        public async Task<Result<int>> DeleteModule(string moduleId)
        {
            if (!long.TryParse(moduleId, out var id))
            {
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
            }

            var delModuleCount = 0;
            await _db.ExecuteInTranAsync(async () =>
            {
                // 先清理子数据，再删除模块本身，避免存在外键约束时删除失败
                var menuIds = await _moduleRepo.GetModuleMenusIds(id);
                await _moduleRepo.DeleteRoleMenuId(menuIds);
                await _moduleRepo.DeleteRoleModule(id);
                await _moduleRepo.DeleteDictionary(id);
                await _moduleRepo.DeleteMenu(id);
                delModuleCount = await _moduleRepo.DeleteModule(id);
            });

            return delModuleCount >= 1
                    ? Result<int>.Ok(delModuleCount, _localization.ReturnMsg($"{_this}DeleteSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
        }

        /// <summary>
        /// 修改模块
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdateModule(ModuleInfoUpsert upsert)
        {
            var entity = new ModuleInfoEntity()
            {
                ModuleId = long.Parse(upsert.ModuleId),
                ModuleNameCn = upsert.ModuleNameCn,
                ModuleNameEn = upsert.ModuleNameEn,
                ModuleIcon = upsert.ModuleIcon,
                SortOrder = upsert.SortOrder,
                Path = upsert.Path,
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = DateTime.Now,
                RemarkCh = upsert.RemarkCh,
                RemarkEn = upsert.RemarkEn
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _moduleRepo.UpdateModule(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}UpdateSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}UpdateFailed"));
        }

        /// <summary>
        /// 查询模块实体
        /// </summary>
        /// <param name="moduleId"></param>
        /// <returns></returns>
        public async Task<Result<ModuleInfoDto>> GetModuleEntity(string moduleId)
        {
            ModuleInfoDto entity = await _moduleRepo.GetModuleEntity(long.Parse(moduleId));
            return Result<ModuleInfoDto>.Ok(entity, "");
        }

        /// <summary>
        /// 查询模块分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<ModuleInfoDto>> GetModulePage(GetModuleInfoPage getPage)
        {
            return await _moduleRepo.GetModulePage(getPage);
        }
    }
}
