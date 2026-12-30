using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Commands;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Dto;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Service.FormBusiness.FormWorkflow;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.FormWorkflow
{
    /// <summary>
    /// 审批交接接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/FormBusiness/FormWorkFlow/[controller]/[action]")]
    [ApiController]
    public class ReviewHandover : ControllerBase
    {
        /// <summary>
        /// 审批人员交接服务
        /// </summary>
        private readonly ReviewHandoverService _service;
        /// <summary>
        /// 初始化交接控制器
        /// </summary>
        public ReviewHandover(ReviewHandoverService service) => _service = service;

        /// <summary>
        /// 分页查询交接人员
        /// </summary>
        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[审批人员交接] 查询交接人员")]
        public Task<ResultPaged<UserInfoPageDto>> GetUsersPage([FromBody] ReviewHandoverUserQuery query)
            => _service.GetUsersPage(query);

        /// <summary>
        /// 分页查询交接影响范围
        /// </summary>
        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[审批人员交接] 预览受影响任务或配置")]
        public Task<ResultPaged<ReviewHandoverItemDto>> GetPreviewPage([FromBody] ReviewHandoverQuery query)
            => _service.GetPreviewPage(query);

        /// <summary>
        /// 执行审批人员交接
        /// </summary>
        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[审批人员交接] 执行当前待审或指定人员交接")]
        public Task<Result<int>> Execute([FromBody] ReviewHandoverCommand command) => _service.Execute(command);

        /// <summary>
        /// 分页查询交接记录
        /// </summary>
        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[审批人员交接] 查询交接记录")]
        public Task<ResultPaged<ReviewHandoverRecordDto>> GetRecordPage([FromBody] ReviewHandoverRecordQuery query)
            => _service.GetRecordPage(query);

        /// <summary>
        /// 分页查询交接记录明细
        /// </summary>
        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[审批人员交接] 查询交接记录明细")]
        public Task<ResultPaged<ReviewHandoverItemDto>> GetRecordDetailPage([FromBody] ReviewHandoverDetailQuery query)
            => _service.GetRecordDetailPage(query);

        /// <summary>
        /// 查询用户代理和兼任关系
        /// </summary>
        [HttpPost]
        [Tags("表单业务管理-表单流程配置")]
        [EndpointSummary("[审批人员交接] 查询用户代理和兼任关系")]
        public Task<Result<ReviewHandoverRelationDto>> GetUserRelations([FromBody] ReviewHandoverRelationQuery query)
            => _service.GetUserRelations(query);
    }
}
