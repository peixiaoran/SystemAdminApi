using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.Forms.LeaveRequest.Commands;
using SystemAdmin.Model.FormBusiness.Forms.LeaveRequest.Dto;
using SystemAdmin.Model.FormBusiness.Forms.LeaveRequest.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Service.FormBusiness.Forms;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.Forms
{
    /// <summary>
    /// 请假单接口
    /// </summary>
    [JwtAuthorize]
    [Route("api/FormBusiness/Forms/[controller]/[action]")]
    [ApiController]
    public class LeaveRequest : ControllerBase
    {
        private readonly LeaveRequestService _leaveRequestService;
        public LeaveRequest(LeaveRequestService leaveRequestService)
        {
            _leaveRequestService = leaveRequestService;
        }

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[请假单] 请假类别下拉")]
        public Task<Result<List<LeaveTypeDropDto>>> GetLeaveTypeDrop()
            => _leaveRequestService.GetLeaveTypeDrop();

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[请假单] 部门下拉")]
        public Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
            => _leaveRequestService.GetDepartmentDrop();

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[请假单] 查询假期余额")]
        public Task<Result<List<LeaveBalanceDto>>> GetLeaveBalances([FromForm] string formId, [FromForm] string years)
            => _leaveRequestService.GetLeaveBalances(formId, years);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[请假单] 请假单送审校验")]
        public Task<Result<bool>> ValidateLeaveRequest([FromForm] string formId)
            => _leaveRequestService.ValidateLeaveRequest(formId);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[请假单] 查询可代理用户")]
        public Task<ResultPaged<AgentUserInfoDto>> GetUserInfoAgentView([FromBody] GetAgentUserPage getPage)
            => _leaveRequestService.GetUserInfoAgentView(getPage);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[请假单] 初始化请假单")]
        public Task<Result<LeaveRequestDto>> InitLeaveRequest([FromForm] string formTypeId)
            => _leaveRequestService.InitLeaveRequest(formTypeId);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[请假单] 查询请假单明细")]
        public Task<Result<LeaveRequestDto>> GetLeaveRequest([FromForm] string formId, [FromForm] string type)
            => _leaveRequestService.GetLeaveRequest(formId, type);

        [HttpPost]
        [Tags("表单业务管理-表单Forms")]
        [EndpointSummary("[请假单] 保存请假单")]
        public Task<Result<int>> SaveLeaveRequest([FromBody] LeaveRequestSave save)
            => _leaveRequestService.SaveLeaveRequest(save);
    }
}
