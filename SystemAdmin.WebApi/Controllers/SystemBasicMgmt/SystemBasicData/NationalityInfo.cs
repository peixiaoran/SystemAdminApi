using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Commands;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Service.SystemBasicMgmt.SystemBasicData;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.SystemBasicMgmt.SystemBasicData
{
    /// <summary>
    /// 国家与币别接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/SystemBasicMgmt/SystemBasicData/[controller]/[action]")]
    [ApiController]
    public class NationalityInfo : ControllerBase
    {
        private readonly NationalityInfoService _nationalityService;
        public NationalityInfo(NationalityInfoService nationalityService)
        {
            _nationalityService = nationalityService;
        }

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[国籍信息] 新增国籍信息")]
        public Task<Result<int>> InsertNationalityInfo([FromBody] NationalityInfoUpsert upsert)
            => _nationalityService.InsertNationalityInfo(upsert);

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[国籍信息] 删除国籍信息")]
        public Task<Result<int>> DeleteNationalityInfo([FromForm] string nationalityId)
            => _nationalityService.DeleteNationalityInfo(nationalityId);

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[国籍信息] 修改国籍信息")]
        public Task<Result<int>> UpdateNationalityInfo([FromBody] NationalityInfoUpsert upsert)
            => _nationalityService.UpdateNationalityInfo(upsert);

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[国籍信息] 查询国籍实体")]
        public Task<Result<NationalityInfoDto>> GetNationalityEntity([FromForm] string nationalityId)
            => _nationalityService.GetNationalityEntity(nationalityId);

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[国籍信息] 查询国籍列表")]
        public Task<Result<List<NationalityInfoDto>>> GetNationalityInfoList()
            => _nationalityService.GetNationalityInfoList();
    }
}
