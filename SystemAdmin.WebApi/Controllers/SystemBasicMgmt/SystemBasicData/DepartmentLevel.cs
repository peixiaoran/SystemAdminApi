using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Commands;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Service.SystemBasicMgmt.SystemBasicData;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.SystemBasicMgmt.SystemBasicData
{
    /// <summary>
    /// 部门级别接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/SystemBasicMgmt/SystemBasicData/[controller]/[action]")]
    [ApiController]
    public class DepartmentLevel : ControllerBase
    {
        private readonly DepartmentLevelService _deptLevelService;
        public DepartmentLevel(DepartmentLevelService deptLevelService)
        {
            _deptLevelService = deptLevelService;
        }

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[部门级别] 新增部门级别信息")]
        public async Task<Result<int>> InsertDepartmentLevel([FromBody] DepartmentLevelUpsert upsert)
        {
            return await _deptLevelService.InsertDepartmentLevel(upsert);
        }

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[部门级别] 删除部门级别信息")]
        public async Task<Result<int>> DeleteDepartmentLevel([FromForm] string deptlevelId)
        {
            return await _deptLevelService.DeleteDepartmentLevel(deptlevelId);
        }

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[部门级别] 修改部门级别信息")]
        public async Task<Result<int>> UpdateDepartmentLevel([FromBody] DepartmentLevelUpsert upsert)
        {
            return await _deptLevelService.UpdateDepartmentLevel(upsert);
        }

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[部门级别] 查询部门级别实体")]
        public async Task<Result<DepartmentLevelDto>> GetDepartmentLevelEntity([FromForm] string deptlevelId)
        {
            return await _deptLevelService.GetDepartmentLevelEntity(deptlevelId);
        }

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[部门级别] 查询部门级别列表")]
        public async Task<Result<List<DepartmentLevelDto>>> GetDepartmentLevelList()
        {
            return await _deptLevelService.GetDepartmentLevelList();
        }
    }
}
