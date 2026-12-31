using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Service.FormBusiness.CompreQuery;
using SystemAdmin.Service.FormBusiness.FormExport;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.CompreQuery
{
    /// <summary>
    /// 流程在途监控接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/FormBusiness/CompreQuery/[controller]/[action]")]
    [ApiController]
    public class WorkflowMonitor : ControllerBase
    {
        private readonly WorkflowMonitorService _workflowMonitorService;
        private readonly FormQueryExcelService _formQueryExcelService;

        public WorkflowMonitor(WorkflowMonitorService workflowMonitorService, FormQueryExcelService formQueryExcelService)
        {
            _workflowMonitorService = workflowMonitorService;
            _formQueryExcelService = formQueryExcelService;
        }

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[流程在途监控] 表单组别下拉")]
        public Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
            => _workflowMonitorService.GetFormGroupDrop();

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[流程在途监控] 表单类别下拉")]
        public Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop([FromForm] string formGroupId)
            => _workflowMonitorService.GetFormTypeDrop(formGroupId);

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[流程在途监控] 查询流程在途分页")]
        public Task<ResultPaged<WorkflowMonitorDto>> GetWorkflowMonitorPage([FromBody] GetWorkflowMonitorPage getpage)
            => _workflowMonitorService.GetWorkflowMonitorPage(getpage);

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[流程在途监控] 导出Excel")]
        public async Task<IActionResult> ExportWorkflowMonitorExcel([FromBody] GetWorkflowMonitorPage getpage)
        {
            var result = await _formQueryExcelService.ExportWorkflowMonitorExcel(getpage);
            if (!result.Succeeded)
            {
                return new ObjectResult(result);
            }
            return File(result.Data!.FileStream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.Data.FileName);
        }
    }
}
