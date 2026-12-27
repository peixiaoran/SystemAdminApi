using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Commands;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Queries;
using SystemAdmin.Service.SystemBasicMgmt.SystemBasicData;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.SystemBasicMgmt.SystemBasicData
{
    /// <summary>
    /// 职业资料接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/SystemBasicMgmt/SystemBasicData/[controller]/[action]")]
    [ApiController]
    public class UserLabor : ControllerBase
    {
        private readonly UserLaborService _userLaborService;
        public UserLabor(UserLaborService userLaborService)
        {
            _userLaborService = userLaborService;
        }

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[职业信息] 新增职业信息")]
        public async Task<Result<int>> InsertUserLabor([FromBody] UserLaborUpsert upsert)
        {
            return await _userLaborService.InsertUserLabor(upsert);
        }

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[职业信息] 删除职业信息")]
        public async Task<Result<int>> DeleteUserLabor([FromForm] string laborId)
        {
            return await _userLaborService.DeleteUserLabor(laborId);
        }

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[职业信息] 修改职业信息")]
        public async Task<Result<int>> UpdateUserLabor([FromBody] UserLaborUpsert upsert)
        {
            return await _userLaborService.UpdateUserLabor(upsert);
        }

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[职业信息] 查询职业实体")]
        public async Task<Result<UserLaborDto>> GetUserLaborEntity([FromForm] string laborId)
        {
            return await _userLaborService.GetUserLaborEntity(laborId);
        }

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[职业信息] 查询职业分页")]
        public async Task<ResultPaged<UserLaborDto>> GetUserLaborPage([FromBody] GetUserLaborPage getPage)
        {
            return await _userLaborService.GetUserLaborPage(getPage);
        }
    }
}
