using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.CustMat.SalesMgmt.Commands;
using SystemAdmin.Model.CustMat.SalesMgmt.Dto;
using SystemAdmin.Model.CustMat.SalesMgmt.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Queries;
using SystemAdmin.Service.CustMat.SalesMgmt;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.CustMat.SalesMgmt
{
    /// <summary>
    /// 业务人员接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/CustMat/SalesMgmt/[controller]/[action]")]
    [ApiController]
    public class SalesUser : ControllerBase
    {
        private readonly SalesUserService _salesUserService;

        public SalesUser(SalesUserService salesUserService)
        {
            _salesUserService = salesUserService;
        }

        [HttpPost]
        [Tags("客户生产订单-业务料号管理")]
        [EndpointSummary("[业务人员] 新增业务人员")]
        public Task<Result<int>> InsertSalesUser([FromBody] SalesUserUpsert upsert)
            => _salesUserService.InsertSalesUser(upsert);

        [HttpPost]
        [Tags("客户生产订单-业务料号管理")]
        [EndpointSummary("[业务人员] 删除业务人员")]
        public Task<Result<int>> DeleteSalesUser([FromForm] string salesUserId)
            => _salesUserService.DeleteSalesUser(salesUserId);

        [HttpPost]
        [Tags("客户生产订单-业务料号管理")]
        [EndpointSummary("[业务人员] 修改业务人员")]
        public Task<Result<int>> UpdateSalesUser([FromBody] SalesUserUpsert upsert)
            => _salesUserService.UpdateSalesUser(upsert);

        [HttpPost]
        [Tags("客户生产订单-业务料号管理")]
        [EndpointSummary("[业务人员] 查询业务人员实体")]
        public Task<Result<SalesUserDto>> GetSalesUserEntity([FromForm] string salesUserId)
            => _salesUserService.GetSalesUserEntity(salesUserId);

        [HttpPost]
        [Tags("客户生产订单-业务料号管理")]
        [EndpointSummary("[业务人员] 查询业务人员分页")]
        public Task<ResultPaged<SalesUserDto>> GetSalesUserPage([FromBody] GetSalesUserPage getPage)
            => _salesUserService.GetSalesUserPage(getPage);

        [HttpPost]
        [Tags("客户生产订单-业务料号管理")]
        [EndpointSummary("[业务人员] 业务类型下拉")]
        public Task<Result<List<SalesTypeDropDto>>> GetSalesTypeDrop()
            => _salesUserService.GetSalesTypeDrop();

        [HttpPost]
        [Tags("客户生产订单-业务料号管理")]
        [EndpointSummary("[业务人员] 部门下拉分页")]
        public Task<ResultPaged<DepartmentDropDto>> GetSalesUserDepartmentPage()
            => _salesUserService.GetSalesUserDepartmentPage();

        [HttpPost]
        [Tags("客户生产订单-业务料号管理")]
        [EndpointSummary("[业务人员] 查询用户分页")]
        public Task<ResultPaged<SalesUserPageDto>> GetUserPage([FromBody] GetUserInfoPage getPage)
            => _salesUserService.GetUserPage(getPage);
    }
}
