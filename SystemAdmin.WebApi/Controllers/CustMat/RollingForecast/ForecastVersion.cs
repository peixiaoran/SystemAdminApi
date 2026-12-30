using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.CustMat.RollingForecast.Commands;
using SystemAdmin.Model.CustMat.RollingForecast.Dto;
using SystemAdmin.Model.CustMat.RollingForecast.Queries;
using SystemAdmin.Service.CustMat.RollingForecast;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.CustMat.RollingForecast
{
    /// <summary>
    /// 预测版本接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/CustMat/RollingForecast/[controller]/[action]")]
    [ApiController]
    public class ForecastVersion : ControllerBase
    {
        private readonly ForecastVersionService _forecastVersionService;
        public ForecastVersion(ForecastVersionService forecastVersionService)
        {
            _forecastVersionService = forecastVersionService;
        }

        [HttpPost]
        [Tags("客户生产订单-料号滚动预测")]
        [EndpointSummary("[预测版本] 新增预测版本")]
        public Task<Result<int>> InsertForecastVersion([FromBody] ForecastVersionUpsert upsert)
            => _forecastVersionService.InsertForecastVersion(upsert);

        [HttpPost]
        [Tags("客户生产订单-料号滚动预测")]
        [EndpointSummary("[预测版本] 删除预测版本")]
        public Task<Result<int>> DeleteForecastVersion([FromForm] string versionId)
            => _forecastVersionService.DeleteForecastVersion(versionId);

        [HttpPost]
        [Tags("客户生产订单-料号滚动预测")]
        [EndpointSummary("[预测版本] 解锁预测版本")]
        public Task<Result<int>> UnlockForecastVersion([FromForm] string versionId)
            => _forecastVersionService.UnlockForecastVersion(versionId);

        [HttpPost]
        [Tags("客户生产订单-料号滚动预测")]
        [EndpointSummary("[预测版本] 锁定预测版本")]
        public Task<Result<int>> LockForecastVersion([FromForm] string versionId)
            => _forecastVersionService.LockForecastVersion(versionId);

        [HttpPost]
        [Tags("客户生产订单-料号滚动预测")]
        [EndpointSummary("[预测版本] 修改预测版本")]
        public Task<Result<int>> UpdateForecastVersion([FromBody] ForecastVersionUpsert upsert)
            => _forecastVersionService.UpdateForecastVersion(upsert);

        [HttpPost]
        [Tags("客户生产订单-料号滚动预测")]
        [EndpointSummary("[预测版本] 查询预测版本实体")]
        public Task<Result<ForecastVersionDto>> GetForecastVersionEntity([FromForm] string versionId)
            => _forecastVersionService.GetForecastVersionEntity(versionId);

        [HttpPost]
        [Tags("客户生产订单-料号滚动预测")]
        [EndpointSummary("[预测版本] 查询预测版本分页")]
        public Task<ResultPaged<ForecastVersionDto>> GetForecastVersionPage([FromBody] GetForecastVersionPage getPage)
            => _forecastVersionService.GetForecastVersionPage(getPage);
    }
}
