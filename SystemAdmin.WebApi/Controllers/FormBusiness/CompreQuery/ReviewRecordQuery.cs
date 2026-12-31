using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Service.FormBusiness.CompreQuery;
using SystemAdmin.Service.FormBusiness.FormExport;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.CompreQuery
{
    /// <summary>
    /// 审批记录查询接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/FormBusiness/CompreQuery/[controller]/[action]")]
    [ApiController]
    public class ReviewRecordQuery : ControllerBase
    {
        private readonly ReviewRecordQueryService _reviewRecordQueryService;
        private readonly FormQueryExcelService _formQueryExcelService;

        public ReviewRecordQuery(ReviewRecordQueryService reviewRecordQueryService, FormQueryExcelService formQueryExcelService)
        {
            _reviewRecordQueryService = reviewRecordQueryService;
            _formQueryExcelService = formQueryExcelService;
        }

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[审批记录查询] 表单组别下拉")]
        public Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
            => _reviewRecordQueryService.GetFormGroupDrop();

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[审批记录查询] 表单类别下拉")]
        public Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop([FromForm] string formGroupId)
            => _reviewRecordQueryService.GetFormTypeDrop(formGroupId);

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[审批记录查询] 审批结果下拉")]
        public Task<Result<List<DictionaryDropDto>>> GetReviewResultDrop()
            => _reviewRecordQueryService.GetReviewResultDrop();

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[审批记录查询] 审批类型下拉")]
        public Task<Result<List<DictionaryDropDto>>> GetReviewTypeDrop()
            => _reviewRecordQueryService.GetReviewTypeDrop();

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[审批记录查询] 查询审批记录分页")]
        public Task<ResultPaged<ReviewRecordQueryDto>> GetReviewRecordPage([FromBody] GetReviewRecordPage getpage)
            => _reviewRecordQueryService.GetReviewRecordPage(getpage);

        [HttpPost]
        [Tags("表单业务管理-综合表单查询")]
        [EndpointSummary("[审批记录查询] 导出Excel")]
        public async Task<IActionResult> ExportReviewRecordExcel([FromBody] GetReviewRecordPage getpage)
        {
            var result = await _formQueryExcelService.ExportReviewRecordQueryExcel(getpage);
            if (!result.Succeeded)
            {
                return new ObjectResult(result);
            }
            return File(result.Data!.FileStream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.Data.FileName);
        }
    }
}
