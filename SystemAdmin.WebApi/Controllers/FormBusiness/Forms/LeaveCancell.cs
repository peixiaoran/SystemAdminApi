using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.Forms.LeaveCancell.Commands;
using SystemAdmin.Model.FormBusiness.Forms.LeaveCancell.Dto;
using SystemAdmin.Model.FormBusiness.Forms.LeaveCancell.Queries;
using SystemAdmin.Service.FormBusiness.Forms;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.Forms
{
    /// <summary>
    /// 销假单接口
    /// </summary>
    [JwtAuthorize]
    [Route("api/FormBusiness/Forms/[controller]/[action]")]
    [ApiController]
    public class LeaveCancell : ControllerBase
    {
        private readonly LeaveCancellService _leaveCancellService;
        public LeaveCancell(LeaveCancellService leaveCancellService)
        {
            _leaveCancellService = leaveCancellService;
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[销假单] 查询可销请假单")]
        public Task<ResultPaged<LeaveRequestDto>> GetLeaveRequestView([FromBody] GetLeaveRequestPage getPage)
            => _leaveCancellService.GetLeaveRequestView(getPage);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[销假单] 销假单送审校验")]
        public Task<Result<bool>> ValidateLeaveCancell([FromBody] LeaveCancellSave save)
            => _leaveCancellService.ValidateLeaveCancell(save);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[销假单] 查询请假单明细")]
        public Task<Result<LeaveRequestDetailDto>> GetLeaveRequestDetail([FromForm] string leaveRequestId)
            => _leaveCancellService.GetLeaveRequestDetail(leaveRequestId);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[销假单] 初始化销假单")]
        public Task<Result<LeaveCancellDto>> InitLeaveCancell([FromForm] string formTypeId)
            => _leaveCancellService.InitLeaveCancell(formTypeId);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[销假单] 查询销假单明细")]
        public Task<Result<LeaveCancellDto>> GetLeaveCancell([FromForm] string formId, [FromForm] string type)
            => _leaveCancellService.GetLeaveCancell(formId, type);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[销假单] 保存销假单")]
        public Task<Result<int>> SaveLeaveCancell([FromBody] LeaveCancellSave save)
            => _leaveCancellService.SaveLeaveCancell(save);
    }
}
