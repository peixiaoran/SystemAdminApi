using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Queries;
using SystemAdmin.Repository.SystemBasicMgmt.SystemConfig;

namespace SystemAdmin.Service.SystemBasicMgmt.SystemConfig
{
    /// <summary>
    /// 用户登录日志服务类
    /// </summary>
    public class UserLoginLogService
    {
        private readonly UserLoginLogRepository _userLoginLogRepo;

        public UserLoginLogService(UserLoginLogRepository userLoginLogRepo)
        {
            _userLoginLogRepo = userLoginLogRepo;
        }

        /// <summary>
        /// 查询用户登录日志分页
        /// </summary>
        public async Task<ResultPaged<UserLogOutDto>> GetUserLoginLogPage(GetUserLoginLogPage getPage)
        {
            var page = await _userLoginLogRepo.GetUserLoginLogPage(getPage);
            return page;
        }
    }
}
