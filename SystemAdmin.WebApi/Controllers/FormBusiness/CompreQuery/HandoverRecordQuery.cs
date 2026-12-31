using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Service.FormBusiness.CompreQuery;
using SystemAdmin.Service.FormBusiness.FormExport;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.CompreQuery
{
    /// <summary>
    /// 审批交接记录查询接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/FormBusiness/CompreQuery/[controller]/[action]")]
    [ApiController]
    public class HandoverRecordQuery : ControllerBase
    {
        private readonly HandoverRecordQueryService _handoverRecordQueryService;
        private readonly FormQueryExcelService _formQueryExcelService;

        public HandoverRecordQuery(HandoverRecordQueryService handoverRecordQueryService, FormQueryExcelService formQueryExcelService)
        {
            _handoverRecordQueryService = handoverRecordQueryService;
            _formQueryExcelService = formQueryExcelService;
        }

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[交接记录查询] 查询交接记录分页")]
        public Task<ResultPaged<HandoverRecordQueryDto>> GetHandoverRecordPage([FromBody] GetHandoverRecordQuery getpage)
            => _handoverRecordQueryService.GetHandoverRecordPage(getpage);

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[交接记录查询] 导出Excel")]
        public async Task<IActionResult> ExportHandoverRecordExcel([FromBody] GetHandoverRecordQuery getpage)
        {
            var result = await _formQueryExcelService.ExportHandoverRecordExcel(getpage);
            if (!result.Succeeded)
            {
                return new ObjectResult(result);
            }
            return File(result.Data!.FileStream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.Data.FileName);
        }
    }
}
