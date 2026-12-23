using Microsoft.Extensions.Logging;
using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Commands;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Dto;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Queries;
using SystemAdmin.Repository.SystemBasicMgmt.UserSettings;
using SystemAdmin.Repository.FormBusiness.Forms;
using SystemAdmin.Repository.FormBusiness.Workflow;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;

namespace SystemAdmin.Service.SystemBasicMgmt.UserSettings
{
    public class UserAgentService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<UserAgentService> _logger;
        private readonly SqlSugarScope _db;
        private readonly UserAgentRepository _userAgentRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "SystemBasicMgmt.UserSettings.UserAgent";

        public UserAgentService(CurrentUser loginuser, ILogger<UserAgentService> logger, SqlSugarScope db, UserAgentRepository userAgentRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _userAgentRepo = userAgentRepo;
            _localization = localization;
        }

        /// <summary>
        /// 部门下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
        {
            var drop = await _userAgentRepo.GetDepartmentDrop();
            return Result<List<DepartmentDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 查询用户分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<UserAgentDto>> GetUserInfoPage(GetUserAgentPage getPage)
        {
            return await _userAgentRepo.GetUserInfoPage(getPage);
        }

        /// <summary>
        /// 查询可代理其他用户分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<UserAgentViewDto>> GetUserInfoAgentView(GetUserAgentViewPage getPage)
        {
            if (getPage.StartTime == default || getPage.EndTime <= getPage.StartTime)
                throw new BusinessException(_localization.ReturnMsg("FormBusiness.Forms.LeaveTimeInvalid"));
            if (!string.IsNullOrEmpty(getPage.UserId) && !long.TryParse(getPage.UserId, out _))
                throw new BusinessException(_localization.ReturnMsg($"{_this}UserUnavailable"));

            // 排除请假或已被代理的用户
            var occupiedUserIds = await _userAgentRepo.GetOccupiedUserIds(getPage.StartTime, getPage.EndTime, null);

            return await _userAgentRepo.GetUserInfoAgentView(getPage, occupiedUserIds);
        }

        /// <summary>
        /// 新增用户代理人
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> InsertUserAgent(UserAgentUpsert upsert)
        {
            if (!long.TryParse(upsert.SubstituteUserId, out long substituteUserId) ||
                !long.TryParse(upsert.AgentUserId, out long agentUserId) || substituteUserId == agentUserId)
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}AgentSameUser"));
            if (upsert.EndTime <= upsert.StartTime)
                return Result<int>.Failure(400, _localization.ReturnMsg("FormBusiness.Forms.LeaveTimeInvalid"));

            return await _db.ExecuteInTranAsync(async () =>
            {
                await ReviewTaskLock.AcquireAsync(_db, _localization);
                if (!await LeaveLock.LockUsersAsync(_db, substituteUserId, agentUserId))
                    return Result<int>.Failure(409, _localization.ReturnMsg("FormBusiness.Forms.LeaveBusy"));

                int available = await _db.Queryable<UserInfoEntity>()
                    .Where(user => (user.UserId == substituteUserId || user.UserId == agentUserId) &&
                        user.IsEmployed == 1 && user.IsFreeze == 0).CountAsync();
                if (available != 2)
                    return Result<int>.Failure(400, _localization.ReturnMsg("SystemBasicMgmt.UserSettings.UserAgentUserUnavailable"));

                var userIds = new List<long?> { substituteUserId, agentUserId };
                var pending = await _userAgentRepo.GetOverlappingPendingLeaves(userIds, null, upsert.StartTime, upsert.EndTime);
                var agents = await _userAgentRepo.GetOverlappingUserAgents(userIds, upsert.StartTime, upsert.EndTime);
                var conflicts = pending.Concat(agents).ToList();

                // 被代理人不能同时被代理或代理他人。
                var conflict = conflicts.FirstOrDefault(item =>
                    item.SubstituteUserId == substituteUserId || item.AgentUserId == substituteUserId);
                if (conflict != null)
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}SubstituteTimeConflict",
                        args: new object[] { conflict.StartTime.ToString("yyyy-MM-dd HH:mm"), conflict.EndTime.ToString("yyyy-MM-dd HH:mm") }));

                // 代理人可代理多人，但不能同时请假或被代理。
                conflict = conflicts.FirstOrDefault(item => item.SubstituteUserId == agentUserId);
                if (conflict != null)
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}AgentTimeConflict",
                        args: new object[] { conflict.StartTime.ToString("yyyy-MM-dd HH:mm"), conflict.EndTime.ToString("yyyy-MM-dd HH:mm") }));

                int count = await _userAgentRepo.InsertUserAgent(new UserAgentEntity
                {
                    SubstituteUserId = substituteUserId,
                    AgentUserId = agentUserId,
                    StartTime = upsert.StartTime,
                    EndTime = upsert.EndTime,
                    CreatedBy = _loginuser.UserId,
                    CreatedDate = DateTime.Now
                });
                await _userAgentRepo.UpdateUserAgent(agentUserId, 1);
                return Result<int>.Ok(count, _localization.ReturnMsg($"{_this}InsertSuccess"));
            });
        }

        /// <summary>
        /// 删除指定代理关系
        /// </summary>
        public async Task<Result<int>> DeleteUserAgent(UserAgentUpsert relation)
        {
            long agentUserId = long.Parse(relation.AgentUserId);
            long substituteUserId = long.Parse(relation.SubstituteUserId);
            return await _db.ExecuteInTranAsync(async () =>
            {
                await ReviewTaskLock.AcquireAsync(_db, _localization);
                if (!await LeaveLock.LockUsersAsync(_db, substituteUserId, agentUserId))
                    return Result<int>.Failure(409, _localization.ReturnMsg("FormBusiness.Forms.LeaveBusy"));
                int count = await _userAgentRepo.DeleteUserAgent(relation);
                bool hasRelations = await _db.Queryable<UserAgentEntity>()
                    .Where(agent => agent.AgentUserId == agentUserId).AnyAsync();
                await _userAgentRepo.UpdateUserAgent(agentUserId, hasRelations ? 1 : 0);
                return count > 0
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}DeleteSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
            });
        }

        /// <summary>
        /// 查询此用户代理的用户列表
        /// </summary>
        /// <param name="getList"></param>
        /// <returns></returns>
        public async Task<Result<List<UserAgentProactiveDto>>> GetUserAgentProactiveList(GetUserAgentProactiveList getList)
        {
            return await _userAgentRepo.GetUserAgentProactiveList(getList);
        }

        /// <summary>
        /// 查询此用户被哪个用户代理列表
        /// </summary>
        /// <param name="substituteUserId"></param>
        /// <returns></returns>
        public async Task<Result<List<UserAgentPassiveDto>>> GetUserAgentPassiveList(string substituteUserId)
        {
            return await _userAgentRepo.GetUserAgentPassiveList(long.Parse(substituteUserId));
        }
    }
}
