using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.HR.Reports.Dto;
using SystemAdmin.Model.HR.Reports.Queries;
using SystemAdmin.Service.HR.Reports;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.HR.Reports;

[JwtAuthorize]
[RoutingAuthorize]
[Route("api/HR/Reports/[controller]/[action]")]
[ApiController]
[Tags("人事管理-人事统计报表")]
public class Structure(StructureService service) : ControllerBase
{
    private const string ExcelMime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpPost]
    [EndpointSummary("查询人员结构统计筛选项")]
    public Task<Result<StructureFilterDto>> GetFilterOptions()
        => service.GetFilterOptions();

    [HttpPost]
    [EndpointSummary("按筛选条件查询人员结构统计")]
    public Task<Result<StructureDto>> GetStructure([FromBody] GetStructureQuery filter)
        => service.GetReport(filter);

    [HttpPost]
    [EndpointSummary("导出人员结构统计 Excel")]
    public async Task<IActionResult> ExportExcel([FromBody] GetStructureQuery filter)
        => File(await service.ExportExcel(filter), ExcelMime, "Structure.xlsx");
}
