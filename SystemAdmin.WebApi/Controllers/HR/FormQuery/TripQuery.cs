using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.HR.FormQuery.Dto;
using SystemAdmin.Model.HR.FormQuery.Queries;
using SystemAdmin.Service.HR.FormQuery;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.HR.FormQuery;

[JwtAuthorize]
[RoutingAuthorize]
[Route("api/HR/FormQuery/[controller]/[action]")]
[ApiController]
[Tags("人事管理-人事表单查询")]
public class TripQuery(FormQueryService service) : ControllerBase
{
    private const string ExcelMime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpPost]
    [EndpointSummary("查询出差明细筛选项")]
    public Task<Result<FormQueryFilterDto>> GetFilterOptions()
        => service.GetTripQueryFilterOptions();

    [HttpPost]
    [EndpointSummary("分页查询出差明细")]
    public Task<ResultPaged<TripQueryDto>> GetTripQueryPage([FromBody] GetTripQueryPage filter)
        => service.GetTripQueryPage(filter);

    [HttpPost]
    [EndpointSummary("导出出差明细 Excel")]
    public async Task<IActionResult> ExportExcel([FromBody] GetTripQueryPage filter)
        => File(await service.ExportTripQueryExcel(filter), ExcelMime, "TripQuery.xlsx");
}
