using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Service.FormBusiness.CompreQuery;
using SystemAdmin.Service.FormBusiness.FormExport;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.CompreQuery
{
    /// <summary>
    /// 附件查询接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/FormBusiness/CompreQuery/[controller]/[action]")]
    [ApiController]
    public class AttachmentQuery : ControllerBase
    {
        private readonly AttachmentQueryService _attachmentQueryService;
        private readonly FormQueryExcelService _formQueryExcelService;

        public AttachmentQuery(AttachmentQueryService attachmentQueryService, FormQueryExcelService formQueryExcelService)
        {
            _attachmentQueryService = attachmentQueryService;
            _formQueryExcelService = formQueryExcelService;
        }

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[附件查询] 表单组别下拉")]
        public Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
            => _attachmentQueryService.GetFormGroupDrop();

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[附件查询] 表单类别下拉")]
        public Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop([FromForm] string formGroupId)
            => _attachmentQueryService.GetFormTypeDrop(formGroupId);

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[附件查询] 查询附件分页")]
        public Task<ResultPaged<AttachmentQueryDto>> GetAttachmentPage([FromBody] GetAttachmentQueryPage getpage)
            => _attachmentQueryService.GetAttachmentPage(getpage);

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[附件查询] 导出Excel")]
        public async Task<IActionResult> ExportAttachmentExcel([FromBody] GetAttachmentQueryPage getpage)
        {
            var result = await _formQueryExcelService.ExportAttachmentQueryExcel(getpage);
            if (!result.Succeeded)
            {
                return new ObjectResult(result);
            }
            return File(result.Data!.FileStream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.Data.FileName);
        }
    }
}
