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
    public class ExchangeRateService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<ExchangeRateService> _logger;
        private readonly SqlSugarScope _db;
        private readonly ExchangeRateRepository _exchangeRateRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "SystemBasicMgmt.SystemConfig.ExchangeRate";

        public ExchangeRateService(CurrentUser loginuser, ILogger<ExchangeRateService> logger, SqlSugarScope db, ExchangeRateRepository ExchangeRateRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _exchangeRateRepo = ExchangeRateRepo;
            _localization = localization;
        }

        /// <summary>
        /// 币别下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<CurrencyInfoDropDto>>> GetCurrencyInfoDrop()
        {
            var drop = await _exchangeRateRepo.GetCurrencyInfoDrop();
            return Result<List<CurrencyInfoDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 新增汇率对照信息
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> InsertExchangeRate(ExchangeRateUpsert upsert)
        {
            if (upsert.CurrencyCode == upsert.ExchangeCurrencyCode)
            {
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}IsRepeat"));
            }
            else
            {
                bool isExist = await _exchangeRateRepo.GetExchangeRateIsExist(upsert.CurrencyCode, upsert.ExchangeCurrencyCode, upsert.YearMonth);
                if (isExist)
                {
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}IsExist"));
                }
                else
                {
                    var entity = new ExchangeRateEntity()
                    {
                        CurrencyCode = upsert.CurrencyCode,
                        ExchangeCurrencyCode = upsert.ExchangeCurrencyCode,
                        ExchangeRate = upsert.ExchangeRate,
                        YearMonth = upsert.YearMonth,
                        Remark = upsert.Remark,
                        CreatedBy = _loginuser.UserId,
                        CreatedDate = DateTime.Now
                    };

                    var txResult = await _db.ExecuteInTranAsync(async () =>
                    {
                        var count = await _exchangeRateRepo.InsertExchangeRate(entity);
                        return new { count };
                    });
                    var count = txResult.count;

                    return count >= 1
                            ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}InsertSuccess"))
                            : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}InsertFailed"));
                }
            }
        }

        /// <summary>
        /// 删除汇率对照信息
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> DeleteExchangeRate(ExchangeRateUpsert upsert)
        {
            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                var count = await _exchangeRateRepo.DeleteExchangeRate(upsert.CurrencyCode, upsert.ExchangeCurrencyCode, upsert.YearMonth);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}DeleteSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
        }

        /// <summary>
        /// 修改汇率对照信息
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdateExchangeRate(ExchangeRateUpsert upsert)
        {
            if (upsert.CurrencyCode == upsert.ExchangeCurrencyCode)
            {
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}IsRepeat"));
            }
            else
            {
                var entity = new ExchangeRateEntity()
                {
                    CurrencyCode = upsert.CurrencyCode,
                    ExchangeCurrencyCode = upsert.ExchangeCurrencyCode,
                    ExchangeRate = upsert.ExchangeRate,
                    YearMonth = upsert.YearMonth,
                    Remark = upsert.Remark,
                    ModifiedBy = _loginuser.UserId,
                    ModifiedDate = DateTime.Now
                };

                var txResult = await _db.ExecuteInTranAsync(async () =>
                {
                    var count = await _exchangeRateRepo.UpdateExchangeRate(entity);
                    return new { count };
                });
                var count = txResult.count;

                return count >= 1
                        ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}UpdateSuccess"))
                        : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}UpdateFailed"));
            }
        }

        /// <summary>
        /// 查询汇率对照信息分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<ExchangeRateDto>> GetExchangeRatePage(GetExchangeRatePage getPage)
        {
            var page = await _exchangeRateRepo.GetExchangeRatePage(getPage);
            return page;
        }

        /// <summary>
        /// 查询汇率对照信息实体
        /// </summary>
        /// <param name="getEntity"></param>
        /// <returns></returns>
        public async Task<Result<ExchangeRateDto>> GetExchangeRateEntity(GetExchangeRateEntity getEntity)
        {
            var entity = await _exchangeRateRepo.GetExchangeRateEntity(getEntity);
            return Result<ExchangeRateDto>.Ok(entity, "");
        }
    }
}
