using Microsoft.Extensions.Logging;
using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Commands;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Queries;
using SystemAdmin.Repository.SystemBasicMgmt.SystemConfig;

namespace SystemAdmin.Service.SystemBasicMgmt.SystemConfig
{
    public class CurrencyInfoService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<CurrencyInfoService> _logger;
        private readonly SqlSugarScope _db;
        private readonly CurrencyInfoRepository _currencyInfoRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "SystemBasicMgmt.SystemConfig.CurrencyInfo";

        public CurrencyInfoService(CurrentUser loginuser, ILogger<CurrencyInfoService> logger, SqlSugarScope db, CurrencyInfoRepository currencyInfoRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _currencyInfoRepo = currencyInfoRepo;
            _localization = localization;
        }

        /// <summary>
        /// 新增币别信息
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> InsertCurrencyInfo(CurrencyInfoUpsert upsert)
        {
            var entity = new CurrencyInfoEntity()
            {
                CurrencyId = SnowFlakeSingle.Instance.NextId(),
                CurrencyCode = upsert.CurrencyCode,
                CurrencyNameCn = upsert.CurrencyNameCn,
                CurrencyNameEn = upsert.CurrencyNameEn,
                SortOrder = upsert.SortOrder,
                CreatedBy = _loginuser.UserId,
                CreatedDate = DateTime.Now
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                var count = await _currencyInfoRepo.InsertCurrencyInfo(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}InsertSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}InsertFailed"));
        }

        /// <summary>
        /// 删除币别信息
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> DeleteCurrencyInfo(CurrencyInfoUpsert upsert)
        {
            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                var count = await _currencyInfoRepo.DeleteCurrencyInfo(long.Parse(upsert.CurrencyId));
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}DeleteSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
        }

        /// <summary>
        /// 修改币别信息
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdateCurrencyInfo(CurrencyInfoUpsert upsert)
        {
            var entity = new CurrencyInfoEntity()
            {
                CurrencyId = long.Parse(upsert.CurrencyId),
                CurrencyCode = upsert.CurrencyCode,
                CurrencyNameCn = upsert.CurrencyNameCn,
                CurrencyNameEn = upsert.CurrencyNameEn,
                SortOrder = upsert.SortOrder,
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = DateTime.Now
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                var count = await _currencyInfoRepo.UpdateCurrencyInfo(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}UpdateSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}UpdateFailed"));
        }

        /// <summary>
        /// 查询币别实体
        /// </summary>
        /// <param name="getEntity"></param>
        /// <returns></returns>
        public async Task<Result<CurrencyInfoDto>> GetCurrencyInfoEntity(GetCurrencyInfoEntity getEntity)
        {
            var entity = await _currencyInfoRepo.GetCurrencyInfoEntity(long.Parse(getEntity.CurrencyId));
            return Result<CurrencyInfoDto>.Ok(entity, "");
        }

        /// <summary>
        /// 查询币别分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<CurrencyInfoDto>> GetCurrencyInfoPage(GetCurrencyInfoPage getPage)
        {
            var page = await _currencyInfoRepo.GetCurrencyInfoPage(getPage);
            return page;
        }
    }
}
