using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.CustMat.RollingForecast.Dto;
using SystemAdmin.Model.CustMat.RollingForecast.Queries;
using SystemAdmin.Model.CustMat.SalesMgmt.Dto;
using SystemAdmin.Service.CustMat.ForecastDetail;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.CustMat.ForecastDetail
{
    /// <summary>
    /// 预测周明细接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/CustMat/ForecastDetail/[controller]/[action]")]
    [ApiController]
    public class FoWeeklyDetail : ControllerBase
    {
        private readonly FoWeeklyDetailService _foWeeklyDetailService;

        public FoWeeklyDetail(FoWeeklyDetailService foWeeklyDetailService)
        {
            _foWeeklyDetailService = foWeeklyDetailService;
        }

        [HttpPost]
        [Tags("客户生产订单-料号预测明细")]
        [EndpointSummary("[预测周明细] 查询版本分页")]
        public Task<ResultPaged<ForecastVersionDto>> GetForecastVersionPage([FromBody] GetForecastVersionPage getPage)
            => _foWeeklyDetailService.GetForecastVersionPage(getPage);

        [HttpPost]
        [Tags("客户生产订单-料号预测明细")]
        [EndpointSummary("[预测周明细] 业务人员下拉")]
        public Task<Result<List<SalesUserDropDto>>> GetSalesUserDrop()
            => _foWeeklyDetailService.GetSalesUserDrop();

        [HttpPost]
        [Tags("客户生产订单-料号预测明细")]
        [EndpointSummary("[预测周明细] 查询预测周明细")]
        public Task<Result<FoWeeklyDetailDto>> GetFoWeeklyDetail([FromForm] string versionId, [FromForm] string? salesUserId)
            => _foWeeklyDetailService.GetFoWeeklyDetail(versionId, salesUserId);

        [HttpPost]
        [Tags("客户生产订单-料号预测明细")]
        [EndpointSummary("[预测周明细] 查询归档预测周明细")]
        public Task<Result<FoWeeklyDetailDto>> GetFoWeeklyArchiveDetail([FromForm] string versionId, [FromForm] string? salesUserId)
            => _foWeeklyDetailService.GetFoWeeklyArchiveDetail(versionId, salesUserId);

        [HttpPost]
        [Tags("客户生产订单-料号预测明细")]
        [EndpointSummary("[预测周明细] 导出预测周明细")]
        public async Task<IActionResult> ExportFoWeeklyDetail([FromForm] string versionId, [FromForm] string? salesUserId)
        {
            var (bytes, fileName) = await _foWeeklyDetailService.GetFoWeeklyDetailExcel(versionId, salesUserId);
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }
    }
}
