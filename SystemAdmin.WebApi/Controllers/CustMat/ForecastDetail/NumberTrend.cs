using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.CustMat.RollingForecast.Dto;
using SystemAdmin.Model.CustMat.RollingForecast.Queries;
using SystemAdmin.Service.CustMat.ForecastDetail;
using SystemAdmin.WebApi.Attributes;
using SalesUserDropDto = SystemAdmin.Model.CustMat.SalesMgmt.Dto.SalesUserDropDto;

namespace SystemAdmin.WebApi.Controllers.CustMat.ForecastDetail
{
    /// <summary>
    /// 料号趋势接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/CustMat/ForecastDetail/[controller]/[action]")]
    [ApiController]
    public class NumberTrend : ControllerBase
    {
        private readonly NumberTrendService _numberTrendService;

        public NumberTrend(NumberTrendService numberTrendService)
        {
            _numberTrendService = numberTrendService;
        }

        [HttpPost]
        [Tags("客户生产订单-料号预测明细")]
        [EndpointSummary("[料号趋势] 查询料号分页")]
        public Task<ResultPaged<SalesNumberDto>> GetSalesNumberPage([FromBody] GetSalesNumberPage getPage)
            => _numberTrendService.GetSalesNumberPage(getPage);

        [HttpPost]
        [Tags("客户生产订单-料号预测明细")]
        [EndpointSummary("[料号趋势] 业务人员下拉")]
        public Task<Result<List<SalesUserDropDto>>> GetSalesUserDrop()
            => _numberTrendService.GetSalesUserDrop();

        [HttpPost]
        [Tags("客户生产订单-料号预测明细")]
        [EndpointSummary("[料号趋势] 版本下拉框")]
        public Task<Result<List<ForecastVersionDropDto>>> GetForecastVersionDrop()
            => _numberTrendService.GetForecastVersionDrop();

        [HttpPost]
        [Tags("客户生产订单-料号预测明细")]
        [EndpointSummary("[料号趋势] 料号版本用量")]
        public Task<Result<NumberTrendDto>> GetNumberTrend([FromBody] GetNumberTrend query)
            => _numberTrendService.GetNumberTrend(query);
    }
}
