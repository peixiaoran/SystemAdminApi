using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.Forms.LeaveRequest.Dto;
using SystemAdmin.Model.HR.BasicInfo.Commands;
using SystemAdmin.Model.HR.BasicInfo.Dto;
using SystemAdmin.Model.HR.BasicInfo.Queries;
using SystemAdmin.Service.HR.BasicInfo;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.HR.BasicInfo;

[JwtAuthorize]
[RoutingAuthorize]
[Route("api/HR/BasicInfo/[controller]/[action]")]
[ApiController]
[Tags("人事管理-人员年度假别")]
public class LeaveBalance(LeaveBalanceService service) : ControllerBase
{
    private const string ExcelMime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpPost]
    [EndpointSummary("下载当前语言的年度假别导入模板")]
    public async Task<IActionResult> DownloadTemplate()
        => File(await service.CreateExcelTemplate(), ExcelMime, "LeaveBalanceTemplate.xlsx");

    [HttpPost]
    [EndpointSummary("按时数批量新增或更新年度假别额度")]
    public Task<Result<int>> ImportExcel(IFormFile? file)
        => service.ImportExcel(file);

    [HttpPost]
    [EndpointSummary("按筛选条件导出年度假别明细")]
    public async Task<IActionResult> ExportExcel([FromBody] GetLeaveBalancePage filter)
        => File(await service.ExportExcel(filter), ExcelMime, "LeaveBalances.xlsx");

    [HttpPost]
    [EndpointSummary("分页查询人员年度假别")]
    public Task<ResultPaged<LeaveBalancePageDto>> GetLeaveBalancePage([FromBody] GetLeaveBalancePage filter)
        => service.GetPage(filter);

    [HttpPost]
    [EndpointSummary("按工号或姓名搜索在职人员")]
    public Task<Result<List<LeaveEmployeeDto>>> SearchEmployees([FromForm] string keyword)
        => service.SearchEmployees(keyword);

    [HttpPost]
    [EndpointSummary("查询全部假别字典项")]
    public Task<Result<List<LeaveTypeDropDto>>> GetLeaveTypeDrop()
        => service.GetLeaveTypeDrop();

    [HttpPost]
    [EndpointSummary("新增年度假别额度")]
    public Task<Result<int>> InsertLeaveBalance([FromBody] LeaveBalanceChange input)
        => service.Insert(input);

    [HttpPost]
    [EndpointSummary("调整年度假别额度")]
    public Task<Result<int>> UpdateLeaveBalance([FromBody] LeaveBalanceChange input)
        => service.Update([input]);

    [HttpPost]
    [EndpointSummary("批量调整同一人员同一年度的假别额度")]
    public Task<Result<int>> UpdateLeaveBalances([FromBody] List<LeaveBalanceChange> inputs)
        => service.Update(inputs);

    [HttpPost]
    [EndpointSummary("删除未使用的年度假别额度")]
    public Task<Result<int>> DeleteLeaveBalance([FromBody] LeaveBalanceChange input)
        => service.Delete(input);
}
