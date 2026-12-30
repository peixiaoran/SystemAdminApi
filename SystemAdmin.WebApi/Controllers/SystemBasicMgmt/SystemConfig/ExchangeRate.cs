using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Commands;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Queries;
using SystemAdmin.Service.SystemBasicMgmt.SystemConfig;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.SystemBasicMgmt.SystemConfig
{
    /// <summary>
    /// 汇率资料接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/SystemBasicMgmt/SystemConfig/[controller]/[action]")]
    [ApiController]
    public class ExchangeRate : ControllerBase
    {
        private readonly ExchangeRateService _exchangeRateService;

        public ExchangeRate(ExchangeRateService exchangeRateService)
        {
            _exchangeRateService = exchangeRateService;
        }

        [HttpPost]
        [Tags("系统基础管理-系统设定模块")]
        [EndpointSummary("[汇率对照] 币别下拉")]
        public Task<Result<List<CurrencyInfoDropDto>>> GetCurrencyInfoDrop()
            => _exchangeRateService.GetCurrencyInfoDrop();

        [HttpPost]
        [Tags("系统基础管理-系统设定模块")]
        [EndpointSummary("[汇率对照] 新增汇率对照")]
        public Task<Result<int>> InsertExchangeRate([FromBody] ExchangeRateUpsert upsert)
            => _exchangeRateService.InsertExchangeRate(upsert);

        [HttpPost]
        [Tags("系统基础管理-系统设定模块")]
        [EndpointSummary("[汇率对照] 删除汇率对照")]
        public Task<Result<int>> DeleteExchangeRate([FromBody] ExchangeRateUpsert upsert)
            => _exchangeRateService.DeleteExchangeRate(upsert);

        [HttpPost]
        [Tags("系统基础管理-系统设定模块")]
        [EndpointSummary("[汇率对照] 修改汇率对照")]
        public Task<Result<int>> UpdateExchangeRate([FromBody] ExchangeRateUpsert upsert)
            => _exchangeRateService.UpdateExchangeRate(upsert);

        [HttpPost]
        [Tags("系统基础管理-系统设定模块")]
        [EndpointSummary("[汇率对照] 查询汇率对照信息分页")]
        public Task<ResultPaged<ExchangeRateDto>> GetExchangeRatePage([FromBody] GetExchangeRatePage getPage)
            => _exchangeRateService.GetExchangeRatePage(getPage);

        [HttpPost]
        [Tags("系统基础管理-系统设定模块")]
        [EndpointSummary("[汇率对照] 查询汇率对照信息实体")]
        public Task<Result<ExchangeRateDto>> GetExchangeRateEntity([FromBody] GetExchangeRateEntity getEntity)
            => _exchangeRateService.GetExchangeRateEntity(getEntity);
    }
}
