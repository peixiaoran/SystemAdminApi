using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Commands;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Dto;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Service.FormBusiness.FormWorkflow;
using SystemAdmin.Service.SystemBasicMgmt.SystemBasicData;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.FormWorkflow
{
    /// <summary>
    /// 流程步骤接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/FormBusiness/FormWorkFlow/[controller]/[action]")]
    [ApiController]
    public class WorkflowStep : ControllerBase
    {
        private readonly WorkflowStepService _workflowStepService;
        public WorkflowStep(WorkflowStepService workflowStepService)
        {
            _workflowStepService = workflowStepService;
        }

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程步骤详情] 表单组别下拉")]
        public Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
            => _workflowStepService.GetFormGroupDrop();

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程步骤详情] 表单类别下拉")]
        public Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop([FromForm] string formGroupId)
            => _workflowStepService.GetFormTypeDrop(formGroupId);

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程步骤详情] 步骤指派规则下拉")]
        public Task<Result<List<AssignmentDropDto>>> GetAssignmentDrop()
            => _workflowStepService.GetAssignmentDrop();

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程步骤详情] 步骤审批方式下拉")]
        public Task<Result<List<ReviewModeDropDto>>> GetReviewModeDrop()
            => _workflowStepService.GetReviewModeDrop();

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程步骤详情] 部门级别下拉")]
        public Task<Result<List<DepartmentLevelDropDto>>> GetDepartmentLevelDrop()
            => _workflowStepService.GetDepartmentLevelDrop();

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程步骤详情] 部门职能下拉")]
        public Task<Result<List<DepartmentFunctionsDropDto>>> GetDepartmentFunctionsDrop(
            [FromServices] DepartmentInfoService departments)
            => departments.GetDepartmentFunctionsDrop();

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程步骤详情] 用户职级下拉")]
        public Task<Result<List<PositionDropDto>>> GetPositionDrop()
            => _workflowStepService.GetPositionDrop();

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程步骤详情] 部门树下拉")]
        public Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
            => _workflowStepService.GetDepartmentDrop();

		[HttpPost]
		[Tags("表单业务管理-表单流程配置")]
		[EndpointSummary("[流程步骤详情] 查询用户信息分页")]
		public Task<ResultPaged<UserInfoDto>> GetUserInfoPage([FromBody] GetUserInfoPage getPage)
		    => _workflowStepService.GetUserInfoPage(getPage);

		[HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程步骤详情] 新增步骤")]
        public Task<Result<int>> InsertWorkflowStep([FromBody] WorkflowStepUpsert upsert)
            => _workflowStepService.InsertWorkflowStep(upsert);

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程步骤详情] 删除步骤")]
        public Task<Result<int>> DeleteWorkflowStep([FromForm] string stepId)
            => _workflowStepService.DeleteWorkflowStep(stepId);

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程步骤详情] 修改步骤")]
        public Task<Result<int>> UpdateWorkflowStep([FromBody] WorkflowStepUpsert upsert)
            => _workflowStepService.UpdateWorkflowStep(upsert);

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程步骤详情] 查询步骤列表")]
        public Task<Result<List<WorkflowStepListDto>>> GetWorkflowStepList([FromForm] string formTypeId)
            => _workflowStepService.GetWorkflowStepList(formTypeId);

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程步骤详情] 查询步骤实体")]
        public Task<Result<WorkflowStepDto>> GetWorkflowStepEntity([FromForm] string stepId)
            => _workflowStepService.GetWorkflowStepEntity(stepId);

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程步骤详情] 更新步骤栏位权限")]
        public Task<Result<int>> UpdateStepFieldPermission([FromBody] List<StepFieldPermissionUpsert> list)
            => _workflowStepService.UpdateStepFieldPermission(list);

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程步骤详情] 查询步骤栏位权限")]
        public Task<Result<List<StepFieldPermissionDto>>> GetStepFieldPermissionList([FromForm] string formTypeId, [FromForm] string stepId)
            => _workflowStepService.GetStepFieldPermissionList(formTypeId, stepId);
    }
}
