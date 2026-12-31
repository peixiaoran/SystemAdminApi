using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Repository.FormBusiness.CompreQuery;

namespace SystemAdmin.Service.FormBusiness.CompreQuery
{
    /// <summary>
    /// 流程在途监控服务类
    /// </summary>
    public class WorkflowMonitorService
    {
        private readonly WorkflowMonitorRepository _workflowMonitorRepo;

        public WorkflowMonitorService(WorkflowMonitorRepository workflowMonitorRepo)
        {
            _workflowMonitorRepo = workflowMonitorRepo;
        }

        /// <summary>
        /// 表单组别下拉
        /// </summary>
        public async Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
        {
            var drop = await _workflowMonitorRepo.GetFormGroupDrop();
            return Result<List<FormGroupDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 表单类别下拉
        /// </summary>
        public async Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop(string formGroupId)
        {
            var drop = await _workflowMonitorRepo.GetFormTypeDrop(long.Parse(formGroupId));
            return Result<List<FormTypeDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 查询流程在途分页
        /// </summary>
        public async Task<ResultPaged<WorkflowMonitorDto>> GetWorkflowMonitorPage(GetWorkflowMonitorPage getpage)
        {
            return await _workflowMonitorRepo.GetWorkflowMonitorPage(getpage);
        }
    }
}
