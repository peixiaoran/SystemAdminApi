using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Queries;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Commands;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Dto;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Queries;
using SystemAdmin.Service.SystemBasicMgmt.UserSettings;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.SystemBasicMgmt.UserSettings
{
    /// <summary>
    /// 用户兼任接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/SystemBasicMgmt/UserSettings/[controller]/[action]")]
    [ApiController]
    public class UserPartTime : ControllerBase
    {
        private readonly UserPartTimeService _userPartTimeService;
        public UserPartTime(UserPartTimeService userPartTimeService)
        {
            _userPartTimeService = userPartTimeService;
        }

        [HttpPost]
        [Tags("系统基础管理-用户相关配置")]
        [EndpointSummary("[用户兼任] 职业下拉")]
        public Task<Result<List<UserLaborDropDto>>> GetLaborDrop()
            => _userPartTimeService.GetLaborDrop();

        [HttpPost]
        [Tags("系统基础管理-用户相关配置")]
        [EndpointSummary("[用户兼任] 部门下拉")]
        public Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
            => _userPartTimeService.GetDepartmentDrop();

        [HttpPost]
        [Tags("系统基础管理-用户相关配置")]
        [EndpointSummary("[用户兼任] 职级下拉")]
        public Task<Result<List<PositionDropDto>>> GetPositionDrop()
            => _userPartTimeService.GetPositionDrop();

        [HttpPost]
        [Tags("系统基础管理-用户相关配置")]
        [EndpointSummary("[用户兼任] 新增用户兼任")]
        public Task<Result<int>> InsertUserPartTime([FromBody] UserPartTimeInsert upsert)
            => _userPartTimeService.InsertUserPartTime(upsert);

        [HttpPost]
        [Tags("系统基础管理-用户相关配置")]
        [EndpointSummary("[用户兼任] 删除用户兼任")]
        public Task<Result<int>> DeleteUserPartTime([FromBody] UserPartTimeUpdateDel upsertdel)
            => _userPartTimeService.DeleteUserPartTime(upsertdel);

        [HttpPost]
        [Tags("系统基础管理-用户相关配置")]
        [EndpointSummary("[用户兼任] 修改用户兼任")]
        public Task<Result<int>> UpdateUserPartTime([FromBody] UserPartTimeUpdateDel upsertdel)
            => _userPartTimeService.UpdateUserPartTime(upsertdel);

        [HttpPost]
        [Tags("系统基础管理-用户相关配置")]
        [EndpointSummary("[用户兼任] 查询用户分页")]
        public Task<ResultPaged<UserPartTimeViewDto>> GetUserPartTimeView([FromBody] GetUserInfoPage getPage)
            => _userPartTimeService.GetUserPartTimeView(getPage);

        [HttpPost]
        [Tags("系统基础管理-用户相关配置")]
        [EndpointSummary("[用户兼任] 查询用户兼任分页")]
        public Task<ResultPaged<UserPartTimeDto>> GetUserPartTimePage(GetUserPartTimePage getPage)
            => _userPartTimeService.GetUserPartTimePage(getPage);

        [HttpPost]
        [Tags("系统基础管理-用户相关配置")]
        [EndpointSummary("[用户兼任] 查询用户兼任实体")]
        public Task<Result<UserPartTimeDto>> GetUserPartTimeEntity(GetUserPartTimeEntity getEntity)
            => _userPartTimeService.GetUserPartTimeEntity(getEntity);
    }
}
