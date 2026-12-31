using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Commands;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Queries;
using SystemAdmin.Service.SystemBasicMgmt.SystemBasicData;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.SystemBasicMgmt.SystemBasicData
{
    /// <summary>
    /// 部门资料接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/SystemBasicMgmt/SystemBasicData/[controller]/[action]")]
    [ApiController]
    public class DepartmentInfo : ControllerBase
    {
        private readonly DepartmentInfoService _departmentInfoService;
        public DepartmentInfo(DepartmentInfoService departmentInfoService)
        {
            _departmentInfoService = departmentInfoService;
        }

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[用户信息] 部门下拉")]
        public Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
            => _departmentInfoService.GetDepartmentDrop();

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[部门信息] 部门级别下拉")]
        public Task<Result<List<DepartmentLevelDropDto>>> GetDepartmentLevelDrop()
            => _departmentInfoService.GetDepartmentLevelDrop();

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[部门信息] 部门职能下拉")]
        public Task<Result<List<DepartmentFunctionsDropDto>>> GetDepartmentFunctionsDrop()
            => _departmentInfoService.GetDepartmentFunctionsDrop();

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[部门信息] 厂区下拉")]
        public Task<Result<List<SiteDropDto>>> GetSiteDrop()
            => _departmentInfoService.GetSiteDrop();

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[部门信息] 新增部门信息")]
        public Task<Result<int>> InsertDepartmentInfo([FromBody] DepartmentInfoUpsert upsert)
            => _departmentInfoService.InsertDepartmentInfo(upsert);

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[部门信息] 删除部门信息")]
        public Task<Result<int>> DeleteDepartmentInfo([FromForm] string deptId)
            => _departmentInfoService.DeleteDepartmentInfo(deptId);

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[部门信息] 修改部门信息")]
        public Task<Result<int>> UpdateDepartmentInfo([FromBody] DepartmentInfoUpsert upsert)
            => _departmentInfoService.UpdateDepartmentInfo(upsert);

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[部门信息] 查询部门实体")]
        public Task<Result<DepartmentInfoDetailDto>> GetDepartmentInfoEntity([FromForm] string deptId)
            => _departmentInfoService.GetDepartmentInfoEntity(deptId);

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[部门信息] 查询部门树")]
        public Task<Result<List<DepartmentInfoDto>>> GetDepartmentInfoTree([FromBody] GetDepartmentTree getPage)
            => _departmentInfoService.GetDepartmentInfoTree(getPage);
    }
}
