using Microsoft.AspNetCore.Mvc;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.CustMat.CustMatBasicInfo.Commands;
using SystemAdmin.Model.CustMat.CustMatBasicInfo.Dto;
using SystemAdmin.Model.CustMat.CustMatBasicInfo.Queries;
using SystemAdmin.Service.CustMat.CustMatBasicInfo;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.CustMat.CustMatBasicInfo
{
    /// <summary>
    /// 公司料号接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/CustMat/CustMatBasicInfo/[controller]/[action]")]
    [ApiController]
    public class CompanyNumber : ControllerBase
    {
        private readonly CompanyNumberService _companyNumberService;
        private readonly LocalizationService _localization;
        private readonly string _thisExcel = "CustMat.CustMatBasicInfo.CompanyNumberExcel_";

        public CompanyNumber(CompanyNumberService companyNumberService, LocalizationService localization)
        {
            _companyNumberService = companyNumberService;
            _localization = localization;
        }

        [HttpPost]
        [Tags("客户生产订单-相关基础信息")]
        [EndpointSummary("[公司料号] 新增公司料号")]
        public Task<Result<int>> InsertCompanyNumber([FromBody] CompanyNumberUpsert upsert)
            => _companyNumberService.InsertCompanyNumber(upsert);

        [HttpPost]
        [Tags("客户生产订单-相关基础信息")]
        [EndpointSummary("[公司料号] 删除公司料号")]
        public Task<Result<int>> DeleteCompanyNumber([FromForm] string partNumberId)
            => _companyNumberService.DeleteCompanyNumber(partNumberId);

        [HttpPost]
        [Tags("客户生产订单-相关基础信息")]
        [EndpointSummary("[公司料号] 修改公司料号")]
        public Task<Result<int>> UpdateCompanyNumber([FromBody] CompanyNumberUpsert upsert)
            => _companyNumberService.UpdateCompanyNumber(upsert);

        [HttpPost]
        [Tags("客户生产订单-相关基础信息")]
        [EndpointSummary("[公司料号] 查询公司料号实体")]
        public Task<Result<CompanyNumberDto>> GetCompanyNumberEntity([FromForm] string partNumberId)
            => _companyNumberService.GetCompanyNumberEntity(partNumberId);

        [HttpPost]
        [Tags("客户生产订单-相关基础信息")]
        [EndpointSummary("[公司料号] 查询公司料号分页")]
        public Task<ResultPaged<CompanyNumberDto>> GetCompanyNumberPage([FromBody] GetCompanyNumberPage getPage)
            => _companyNumberService.GetCompanyNumberPage(getPage);

        [HttpPost]
        [Tags("客户生产订单-相关基础信息")]
        [EndpointSummary("[公司料号] 料号类型下拉")]
        public Task<Result<List<PartTypeDropDto>>> GetPartTypeDrop()
            => _companyNumberService.GetPartTypeDrop();

        [HttpPost]
        [Tags("客户生产订单-相关基础信息")]
        [EndpointSummary("[公司料号] 物料分类下拉")]
        public Task<Result<List<PartCategoryDropDto>>> GetCategoryDrop()
            => _companyNumberService.GetCategoryDrop();

        [HttpPost]
        [Tags("客户生产订单-相关基础信息")]
        [EndpointSummary("[公司料号] 来源类型下拉")]
        public Task<Result<List<PartSourceTypeDropDto>>> GetSourceTypeDrop()
            => _companyNumberService.GetSourceTypeDrop();

        [HttpPost]
        [Tags("客户生产订单-相关基础信息")]
        [EndpointSummary("[公司料号] 导出公司料号Excel")]
        public async Task<IActionResult> GetCompanyNumberExcel([FromBody] GetCompanyNumberPage getPage)
        {
            var bytes = await _companyNumberService.GetCompanyNumberExcel(getPage);
            var fileName = $"{_localization.ReturnMsg($"{_thisExcel}DataSheetName", "zh-CN")} {_localization.ReturnMsg($"{_thisExcel}DataSheetName", "en-US")}.xlsx";
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }

        [HttpPost]
        [Tags("客户生产订单-相关基础信息")]
        [EndpointSummary("[公司料号] 导出公司料号模板")]
        public async Task<IActionResult> GetCompanyNumberTemplate()
        {
            var bytes = await _companyNumberService.GetCompanyNumberTemplate();
            var fileName = $"{_localization.ReturnMsg($"{_thisExcel}SheetName", "zh-CN")} {_localization.ReturnMsg($"{_thisExcel}SheetName", "en-US")}.xlsx";
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }

        [HttpPost]
        [Tags("客户生产订单-相关基础信息")]
        [EndpointSummary("[公司料号信息] 导入公司料号")]
        public Task<Result<int>> ImportCompanyNumber(IFormFile file)
            => _companyNumberService.ImportCompanyNumber(file);
    }
}
