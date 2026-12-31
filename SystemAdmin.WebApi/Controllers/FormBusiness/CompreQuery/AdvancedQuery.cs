using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Service.FormBusiness.CompreQuery;
using SystemAdmin.Service.FormBusiness.FormExport;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.CompreQuery
{
    /// <summary>
    /// 高级组合查询接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/FormBusiness/CompreQuery/[controller]/[action]")]
    [ApiController]
    public class AdvancedQuery : ControllerBase
    {
        private readonly AdvancedQueryService _advancedQueryService;
        private readonly FormPrintService _formPrintService;
        private readonly FormQueryExcelService _formQueryExcelService;

        public AdvancedQuery(AdvancedQueryService advancedQueryService, FormPrintService formPrintService, FormQueryExcelService formQueryExcelService)
        {
            _advancedQueryService = advancedQueryService;
            _formPrintService = formPrintService;
            _formQueryExcelService = formQueryExcelService;
        }

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[高级组合查询] 表单组别下拉")]
        public Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
            => _advancedQueryService.GetFormGroupDrop();

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[高级组合查询] 表单类别下拉")]
        public Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop([FromForm] string formGroupId)
            => _advancedQueryService.GetFormTypeDrop(formGroupId);

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[高级组合查询] 表单状态下拉")]
        public Task<Result<List<FormStatusDropDto>>> GetFormStatusDrop()
            => _advancedQueryService.GetFormStatusDrop();

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[高级组合查询] 查询表单分页")]
        public Task<ResultPaged<FormQueryDto>> GetAdvancedQueryPage([FromBody] GetAdvancedQueryPage getpage)
            => _advancedQueryService.GetAdvancedQueryPage(getpage);

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[高级组合查询] 导出表单")]
        public async Task<IActionResult> PrintFormPdf([FromForm] string formId)
        {
            var result = await _formPrintService.ExportForm(formId, checkPermission: false);
            if (!result.Succeeded)
            {
                return new ObjectResult(result);
            }
            return File(result.Data!.FileStream, result.Data.ContentType, result.Data.FileName);
        }

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[高级组合查询] 导出Excel")]
        public async Task<IActionResult> ExportAdvancedQueryExcel([FromBody] GetAdvancedQueryPage getpage)
        {
            var result = await _formQueryExcelService.ExportAdvancedQueryExcel(getpage);
            if (!result.Succeeded)
            {
                return new ObjectResult(result);
            }
            return File(result.Data!.FileStream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.Data.FileName);
        }
    }
}
