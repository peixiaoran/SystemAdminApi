using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.FormOperate.Dto;
using SystemAdmin.Model.FormBusiness.FormOperate.Queries;
using SystemAdmin.Service.FormBusiness.FormExport;
using SystemAdmin.Service.FormBusiness.FormOperate;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.FormOperate
{
    /// <summary>
    /// 作废表单接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/FormBusiness/FormOperate/[controller]/[action]")]
    [ApiController]
    public class VoidedForm : ControllerBase
    {
        private readonly VoidedFormService _voidedFormService;
        private readonly FormPrintService _formPrintService;
        private readonly FormHistoryExcelService _formExcelService;
        public VoidedForm(VoidedFormService voidedFormService, FormPrintService formPrintService, FormHistoryExcelService formExcelService)
        {
            _voidedFormService = voidedFormService;
            _formPrintService = formPrintService;
            _formExcelService = formExcelService;
        }

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[作废表单列表] 表单组别下拉")]
        public async Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
        {
            return await _voidedFormService.GetFormGroupDrop();
        }

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[作废表单列表] 表单类别下拉")]
        public async Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop([FromForm] string formGroupId)
        {
            return await _voidedFormService.GetFormTypeDrop(formGroupId);
        }

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[作废表单列表] 查询作废表单分页")]
        public async Task<ResultPaged<VoidedFormDto>> GetVoidedFormsPage([FromBody] GetVoidedFormPage getpage)
        {
            return await _voidedFormService.GetVoidedFormsPage(getpage);
        }

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[作废表单列表] 删除表单")]
        public async Task<Result<bool>> DeleteForm([FromForm] string formId)
        {
            return await _voidedFormService.DeleteForm(formId);
        }

        [HttpPost]
        [Tags("表单业务管理-表单作业模块")]
        [EndpointSummary("[作废表单列表] 导出表单")]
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
        [EndpointSummary("[作废表单列表] 导出Excel")]
        public async Task<IActionResult> ExportVoidedFormExcel([FromBody] GetVoidedFormPage getpage)
        {
            var result = await _formExcelService.ExportVoidedFormExcel(getpage);
            if (result.Code != 200)
            {
                return StatusCode(result.Code, result);
            }
            return File(result.Data!.FileStream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.Data.FileName);
        }
    }
}
