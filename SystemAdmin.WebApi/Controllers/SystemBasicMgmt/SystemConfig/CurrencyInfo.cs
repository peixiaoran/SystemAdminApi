using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Commands;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Queries;
using SystemAdmin.Service.SystemBasicMgmt.SystemConfig;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.SystemBasicMgmt.SystemConfig
{
    /// <summary>
    /// 币别资料接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/SystemBasicMgmt/SystemConfig/[controller]/[action]")]
    [ApiController]
    public class CurrencyInfo : ControllerBase
    {
        private readonly CurrencyInfoService _currencyInfoService;

        public CurrencyInfo(CurrencyInfoService currencyInfoService)
        {
            _currencyInfoService = currencyInfoService;
        }

        [HttpPost]
        [Tags("系统基础管理-系统设定模块")]
        [EndpointSummary("[币别信息] 新增币别信息")]
        public Task<Result<int>> InsertCurrencyInfo([FromBody] CurrencyInfoUpsert upsert)
            => _currencyInfoService.InsertCurrencyInfo(upsert);

        [HttpPost]
        [Tags("系统基础管理-系统设定模块")]
        [EndpointSummary("[币别信息] 删除币别信息")]
        public Task<Result<int>> DeleteCurrencyInfo([FromBody] CurrencyInfoUpsert upsert)
            => _currencyInfoService.DeleteCurrencyInfo(upsert);

        [HttpPost]
        [Tags("系统基础管理-系统设定模块")]
        [EndpointSummary("[币别信息] 修改币别信息")]
        public Task<Result<int>> UpdateCurrencyInfo([FromBody] CurrencyInfoUpsert upsert)
            => _currencyInfoService.UpdateCurrencyInfo(upsert);

        [HttpPost]
        [Tags("系统基础管理-系统设定模块")]
        [EndpointSummary("[币别信息] 查询币别实体")]
        public Task<Result<CurrencyInfoDto>> GetCurrencyInfoEntity([FromBody] GetCurrencyInfoEntity getEntity)
            => _currencyInfoService.GetCurrencyInfoEntity(getEntity);

        [HttpPost]
        [Tags("系统基础管理-系统设定模块")]
        [EndpointSummary("[币别信息] 查询币别分页")]
        public Task<ResultPaged<CurrencyInfoDto>> GetCurrencyInfoPage([FromBody] GetCurrencyInfoPage getPage)
            => _currencyInfoService.GetCurrencyInfoPage(getPage);
    }
}
