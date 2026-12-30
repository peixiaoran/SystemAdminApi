using Microsoft.AspNetCore.Mvc;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Commands;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Dto;
using SystemAdmin.Service.SystemBasicMgmt.SystemBasicData;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.SystemBasicMgmt.SystemBasicData
{
    /// <summary>
    /// 用户资料接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/SystemBasicMgmt/SystemBasicData/[controller]/[action]")]
    [ApiController]
    public class UserInfo : ControllerBase
    {
        private readonly UserInfoService _userInfoService;
        private readonly WorkHandoverService _workHandoverService;
        private readonly LocalizationService _localization;
        private readonly string _thisExcel = "SystemBasicMgmt.SystemBasicData.UserExcel_";
        public UserInfo(UserInfoService userInfoService, WorkHandoverService workHandoverService, LocalizationService localization)
        {
            _localization = localization;
            _userInfoService = userInfoService;
            _workHandoverService = workHandoverService;
        }


        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[用户信息] 国籍下拉")]
        public Task<Result<List<NationalityDropDto>>> GetNationalityDrop()
            => _userInfoService.GetNationalityDrop();

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[用户信息] 部门下拉")]
        public Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
            => _userInfoService.GetDepartmentDrop();

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[用户信息] 职级下拉")]
        public Task<Result<List<PositionDropDto>>> GetPositionDrop()
            => _userInfoService.GetPositionDrop();

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[用户信息] 职业下拉")]
        public Task<Result<List<UserLaborDropDto>>> GetLaborDrop()
            => _userInfoService.GetLaborDrop();

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[用户信息] 角色下拉")]
        public Task<Result<List<RoleInfoDropDto>>> GetRoleDrop()
            => _userInfoService.GetRoleDrop();

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[用户信息] 上传用户头像（新增用户）")]
        public Task<Result<string>> UploadAvatarInsert([FromForm]IFormFile file)
            => _userInfoService.UploadAvatar(file);

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[用户信息] 上传用户头像（修改用户）")]
        public Task<Result<string>> UploadAvatarUpdate([FromForm]string userId, IFormFile file)
            => _userInfoService.UploadAvatar(userId, file);

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[用户信息] 新增用户信息")]
        public Task<Result<int>> InsertUserInfo([FromBody] UserInfoUpsert upsert)
            => _userInfoService.InsertUserInfo(upsert);

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[用户信息] 删除用户信息")]
        public Task<Result<int>> DeleteUserInfo([FromForm] string userId)
            => _userInfoService.DeleteUserInfo(userId);

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[用户信息] 修改用户信息")]
        public Task<Result<int>> UpdateUserInfo([FromBody] UserInfoUpsert upsert)
            => _userInfoService.UpdateUserInfo(upsert);

        /// <summary>
        /// 查询工作交接关系
        /// </summary>
        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[用户信息] 查询工作交接关系")]
        public Task<Result<List<WorkHandoverItemDto>>> GetWorkHandoverRelations([FromForm] string userId)
            => _workHandoverService.GetRelations(userId);

        /// <summary>
        /// 分页查询工作交接人员
        /// </summary>
        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[用户信息] 查询工作交接人员")]
        public Task<ResultPaged<UserInfoPageDto>> GetWorkHandoverUserPage([FromBody] GetWorkHandoverUserPage query)
            => _workHandoverService.GetUserPage(query);

        /// <summary>
        /// 执行工作交接
        /// </summary>
        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[用户信息] 执行工作交接")]
        public Task<Result<int>> ExecuteWorkHandover([FromBody] WorkHandoverUpsert upsert)
            => _workHandoverService.Execute(upsert);

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[用户信息] 查询用户实体")]
        public Task<Result<UserInfoEntityDto>> GetUserInfoEntity([FromForm] string userId)
            => _userInfoService.GetUserInfoEntity(userId);

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[用户信息] 查询用户分页")]
        public Task<ResultPaged<UserInfoPageDto>> GetUserInfoPage([FromBody] GetUserInfoPage getPage)
            => _userInfoService.GetUserInfoPage(getPage);

        [HttpPost]
        [Tags("系统基础管理-基本信息模块")]
        [EndpointSummary("[用户信息] 导出Excel表格")]
        public async Task<IActionResult> ExportUserExcel([FromBody] GetUserInfoExcel getExcel)
        {
            var bytes = await _userInfoService.GetUserInfoExcel(getExcel);
            var fileName = $"{_localization.ReturnMsg($"{_thisExcel}UserInfo", "zh-CN")} {_localization.ReturnMsg($"{_thisExcel}UserInfo", "en-US")}.xlsx";
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }
    }
}
