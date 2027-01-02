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
public class LeaveQuery(FormQueryService service) : ControllerBase
{
    private const string ExcelMime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpPost]
    [EndpointSummary("查询请假明细筛选项")]
    public Task<Result<FormQueryFilterDto>> GetFilterOptions()
        => service.GetLeaveQueryFilterOptions();

    [HttpPost]
    [EndpointSummary("分页查询请假明细")]
    public Task<ResultPaged<LeaveQueryDto>> GetLeaveQueryPage([FromBody] GetLeaveQueryPage filter)
        => service.GetLeaveQueryPage(filter);

    [HttpPost]
    [EndpointSummary("导出请假明细 Excel")]
    public async Task<IActionResult> ExportExcel([FromBody] GetLeaveQueryPage filter)
        => File(await service.ExportLeaveQueryExcel(filter), ExcelMime, "LeaveQuery.xlsx");
}
