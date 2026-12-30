using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.Forms.ContractReview.Commands;
using SystemAdmin.Model.FormBusiness.Forms.ContractReview.Dto;
using SystemAdmin.Service.FormBusiness.Forms;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.Forms
{
    /// <summary>
    /// 合同评审表接口
    /// </summary>
    [JwtAuthorize]
    [Route("api/FormBusiness/Forms/[controller]/[action]")]
    [ApiController]
    public class ContractReview(ContractReviewService service) : ControllerBase
    {
        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[合同评审表] 初始化")]
        public Task<Result<ContractReviewDto>> InitContractReview([FromForm] string formTypeId)
            => service.InitContractReview(formTypeId);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[合同评审表] 查询明细")]
        public Task<Result<ContractReviewDto>> GetContractReview([FromForm] string formId, [FromForm] string type)
            => service.GetContractReview(formId, type);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[合同评审表] 保存")]
        public Task<Result<int>> SaveContractReview([FromBody] ContractReviewSave save)
            => service.SaveContractReview(save);

    }
}
