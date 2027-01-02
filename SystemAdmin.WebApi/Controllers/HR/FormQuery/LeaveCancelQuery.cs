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
public class LeaveCancelQuery(FormQueryService service) : ControllerBase
{
    private const string ExcelMime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpPost]
    [EndpointSummary("查询销假明细筛选项")]
    public Task<Result<FormQueryFilterDto>> GetFilterOptions()
        => service.GetLeaveCancelQueryFilterOptions();

    [HttpPost]
    [EndpointSummary("分页查询销假明细")]
    public Task<ResultPaged<LeaveCancelQueryDto>> GetLeaveCancelQueryPage([FromBody] GetLeaveCancelQueryPage filter)
        => service.GetLeaveCancelQueryPage(filter);

    [HttpPost]
    [EndpointSummary("导出销假明细 Excel")]
    public async Task<IActionResult> ExportExcel([FromBody] GetLeaveCancelQueryPage filter)
        => File(await service.ExportLeaveCancelQueryExcel(filter), ExcelMime, "LeaveCancelQuery.xlsx");
}
