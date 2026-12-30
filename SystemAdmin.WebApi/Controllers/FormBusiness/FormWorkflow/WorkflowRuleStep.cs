using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Commands;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Dto;
using SystemAdmin.Service.FormBusiness.FormWorkflow;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.FormWorkflow
{
    /// <summary>
    /// 规则步骤接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/FormBusiness/FormWorkFlow/[controller]/[action]")]
    [ApiController]
    public class WorkflowRuleStep : ControllerBase
    {
        private readonly WorkflowRuleStepService _workflowRuleStepService;
        public WorkflowRuleStep(WorkflowRuleStepService workflowRuleStepService)
        {
            _workflowRuleStepService = workflowRuleStepService;
        }

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程规则步骤] 表单组别下拉")]
        public Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
            => _workflowRuleStepService.GetFormGroupDrop();

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程规则步骤] 表单类别下拉")]
        public Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop([FromForm] string formGroupId)
            => _workflowRuleStepService.GetFormTypeDrop(formGroupId);

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程规则步骤] 规则下拉")]
        public Task<Result<List<WorkflowRuleDropDto>>> GetWorkflowRuleDrop([FromForm] string formTypeId)
            => _workflowRuleStepService.GetWorkflowRuleDrop(formTypeId);

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程规则步骤] 步骤下拉")]
        public Task<Result<List<WorkflowStepDropDto>>> GetWorkflowStepDrop([FromForm] string formTypeId)
            => _workflowRuleStepService.GetWorkflowStepDrop(formTypeId);

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程规则步骤] 新增规则步骤")]
        public Task<Result<int>> InsertWorkflowRuleStep([FromBody] WorkflowRuleStepUpsert upsert)
            => _workflowRuleStepService.InsertWorkflowRuleStep(upsert);

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程规则步骤] 删除规则步骤")]
        public Task<Result<int>> DeleteWorkflowRuleStep([FromForm] string ruleId, [FromForm] string currentStepId)
            => _workflowRuleStepService.DeleteWorkflowRuleStep(ruleId, currentStepId);

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程规则步骤] 修改规则步骤")]
        public Task<Result<int>> UpdateWorkflowRuleStep([FromBody] WorkflowRuleStepUpsert upsert)
            => _workflowRuleStepService.UpdateWorkflowRuleStep(upsert);

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程规则步骤] 查询规则步骤实体")]
        public Task<Result<WorkflowRuleStepDto>> GetWorkflowRuleStepEntity([FromForm] string ruleId, [FromForm] string currentStepId)
            => _workflowRuleStepService.GetWorkflowRuleStepEntity(ruleId, currentStepId);

        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[流程规则步骤] 查询规则步骤列表")]
        public Task<Result<List<WorkflowRuleStepListDto>>> GetWorkflowRuleStepList([FromForm] string ruleId)
            => _workflowRuleStepService.GetWorkflowRuleStepList(ruleId);
    }
}
