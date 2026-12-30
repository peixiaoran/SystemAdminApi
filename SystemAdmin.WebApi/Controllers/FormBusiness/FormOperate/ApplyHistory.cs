using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.FormOperate.Dto;
using SystemAdmin.Model.FormBusiness.FormOperate.Queries;
using SystemAdmin.Service.FormBusiness.FormExport;
using SystemAdmin.Service.FormBusiness.FormOperate;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.FormOperate
{
    /// <summary>
    /// 申请记录接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/FormBusiness/FormOperate/[controller]/[action]")]
    [ApiController]
    public class ApplyHistory : ControllerBase
    {
        private readonly ApplyHistoryService _appHistoryService;
        private readonly FormPrintService _formPrintService;
        private readonly FormHistoryExcelService _formHistoryExcelService;
        public ApplyHistory(ApplyHistoryService appHistoryService, FormPrintService formPrintService, FormHistoryExcelService formExcelService)
        {
            _appHistoryService = appHistoryService;
            _formPrintService = formPrintService;
            _formHistoryExcelService = formExcelService;
        }

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[申请历史记录] 表单组别下拉")]
        public Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
            => _appHistoryService.GetFormGroupDrop();

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[申请历史记录] 表单类别下拉")]
        public Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop([FromForm] string formGroupId)
            => _appHistoryService.GetFormTypeDrop(formGroupId);

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[申请历史记录] 查询申请记录分页")]
        public Task<ResultPaged<FormHistoryDto>> GetApplyHistoryPage([FromBody] GetApplyHistoryPage getpage)
            => _appHistoryService.GetApplyHistoryPage(getpage);

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[申请历史记录] 查询待审批人")]
        public Task<Result<List<FormPendingUserDto>>> GetFormPendingUsers([FromForm] string formId)
            => _appHistoryService.GetFormPendingUsers(formId);

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[申请历史记录] 表单撤回")]
        public Task<Result<int>> WithdrawForm([FromForm] string formId)
            => _appHistoryService.WithdrawForm(formId);

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[申请历史记录] 表单撤回并作废")]
        public Task<Result<int>> WithdrawAndVoidForm([FromForm] string formId)
            => _appHistoryService.WithdrawAndVoidForm(formId);

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[申请历史记录] 导出表单")]
        public async Task<IActionResult> PrintFormPdf([FromForm] string formId)
        {
            var result = await _formPrintService.ExportForm(formId);
            if (result.Code != 200)
            {
                return StatusCode(result.Code, result);
            }
            return File(result.Data!.FileStream, result.Data.ContentType, result.Data.FileName);
        }

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[申请历史记录] 批量导出表单")]
        public async Task<IActionResult> PrintFormPdfBatch([FromBody] List<string> formIds)
        {
            var result = await _formPrintService.PrintFormPdfBatch(formIds);
            if (result.Code != 200)
            {
                return StatusCode(result.Code, result);
            }
            return File(result.Data!.FileStream, "application/zip", result.Data.FileName);
        }

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[申请历史记录] 导出Excel")]
        public async Task<IActionResult> ExportApplyHistoryExcel([FromBody] GetApplyHistoryPage getpage)
        {
            var result = await _formHistoryExcelService.ExportApplyHistoryExcel(getpage);
            if (result.Code != 200)
            {
                return StatusCode(result.Code, result);
            }
            return File(result.Data!.FileStream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.Data.FileName);
        }
    }
}
