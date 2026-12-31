using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Service.FormBusiness.CompreQuery;
using SystemAdmin.Service.FormBusiness.FormExport;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.CompreQuery
{
    /// <summary>
    /// 综合统计报表接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/FormBusiness/CompreQuery/[controller]/[action]")]
    [ApiController]
    public class StatisticsReport : ControllerBase
    {
        private readonly StatisticsReportService _statisticsReportService;
        private readonly FormQueryExcelService _formQueryExcelService;

        public StatisticsReport(StatisticsReportService statisticsReportService, FormQueryExcelService formQueryExcelService)
        {
            _statisticsReportService = statisticsReportService;
            _formQueryExcelService = formQueryExcelService;
        }

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[综合统计报表] 表单组别下拉")]
        public Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
            => _statisticsReportService.GetFormGroupDrop();

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[综合统计报表] 表单类别下拉")]
        public Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop([FromForm] string formGroupId)
            => _statisticsReportService.GetFormTypeDrop(formGroupId);

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[综合统计报表] 查询统计报表")]
        public Task<Result<StatisticsReportDto>> GetStatisticsReport([FromBody] GetStatisticsReportQuery getquery)
            => _statisticsReportService.GetStatisticsReport(getquery);

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[综合统计报表] 导出Excel")]
        public async Task<IActionResult> ExportStatisticsReportExcel([FromBody] GetStatisticsReportQuery getquery)
        {
            var result = await _formQueryExcelService.ExportStatisticsReportExcel(getquery);
            if (!result.Succeeded)
            {
                return new ObjectResult(result);
            }
            return File(result.Data!.FileStream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.Data.FileName);
        }
    }
}
