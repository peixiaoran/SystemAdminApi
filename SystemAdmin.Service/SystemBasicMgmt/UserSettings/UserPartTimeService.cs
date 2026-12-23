using Microsoft.Extensions.Logging;
using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Queries;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Commands;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Dto;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Queries;
using SystemAdmin.Repository.SystemBasicMgmt.UserSettings;
using SystemAdmin.Repository.FormBusiness.Workflow;

namespace SystemAdmin.Service.SystemBasicMgmt.UserSettings
{
    public class UserPartTimeService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<UserPartTimeService> _logger;
        private readonly SqlSugarScope _db;
        private readonly UserPartTimeRepository _userPartTimeRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "SystemBasicMgmt.UserSettings.UserPartTime";

        public UserPartTimeService(CurrentUser loginuser, ILogger<UserPartTimeService> logger, SqlSugarScope db, UserPartTimeRepository userPartTimeRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _userPartTimeRepo = userPartTimeRepo;
            _localization = localization;
        }


        /// <summary>
        /// 职业下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<UserLaborDropDto>>> GetLaborDrop()
        {
            var drop = await _userPartTimeRepo.GetLaborDrop();
            return Result<List<UserLaborDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 部门下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
        {
            var drop = await _userPartTimeRepo.GetDepartmentDrop();
            return Result<List<DepartmentDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 职级下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<PositionDropDto>>> GetPositionDrop()
        {
            var drop = await _userPartTimeRepo.GetPositionDrop();
            return Result<List<PositionDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 查询用户兼任分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<UserPartTimeDto>> GetUserPartTimePage(GetUserPartTimePage getPage)
        {
            return await _userPartTimeRepo.GetUserPartTimePage(getPage);
        }

        /// <summary>
        /// 查询用户分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<UserPartTimeViewDto>> GetUserPartTimeView(GetUserInfoPage getPage)
        {
            return await _userPartTimeRepo.GetUserPartTimeView(getPage);
        }

        /// <summary>
        /// 新增用户兼任
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> InsertUserPartTime(UserPartTimeInsert upsert)
        {
            long userId = long.Parse(upsert.UserId);
            long departmentId = long.Parse(upsert.PartTimeDeptId);
            long positionId = long.Parse(upsert.PartTimePositionId);
            return await _db.ExecuteInTranAsync(async () =>
            {
                ValidatePartTimePeriod(upsert.StartTime, upsert.EndTime);
                var users = await LockPartTimeUsers(userId);
                EnsureEmployed(users.GetValueOrDefault(userId));
                if (await _userPartTimeRepo.GetUserPartTimeCount(userId, departmentId, positionId))
                    throw new BusinessException(_localization.ReturnMsg($"{_this}IsExist"));

                int count = await _userPartTimeRepo.InsertUserPartTime(new UserPartTimeEntity
                {
                    UserId = userId,
                    PartTimeDeptId = departmentId,
                    PartTimePositionId = positionId,
                    StartTime = upsert.StartTime!.Value,
                    EndTime = upsert.EndTime!.Value,
                    CreatedBy = _loginuser.UserId,
                    CreatedDate = DateTime.Now
                });
                if (count != 1)
                    throw new BusinessException(_localization.ReturnMsg($"{_this}InsertFailed"));
                await RecalculatePartTimeFlags(userId);
                return Result<int>.Ok(count, _localization.ReturnMsg($"{_this}InsertSuccess"));
            });
        }

        /// <summary>
        /// 删除用户兼任
        /// </summary>
        public async Task<Result<int>> DeleteUserPartTime(UserPartTimeUpdateDel upsertdel)
        {
            long userId = long.Parse(upsertdel.Old_UserId);
            return await _db.ExecuteInTranAsync(async () =>
            {
                await LockPartTimeUsers(userId);
                await EnsureOriginalExists(upsertdel);
                int count = await _userPartTimeRepo.DeleteUserPartTime(upsertdel);
                if (count != 1)
                    throw new BusinessException(_localization.ReturnMsg($"{_this}RecordChanged"), 409);
                await RecalculatePartTimeFlags(userId);
                return Result<int>.Ok(count, _localization.ReturnMsg($"{_this}DeleteSuccess"));
            });
        }

        /// <summary>
        /// 查询用户兼任实体
        /// </summary>
        /// <param name="getEntity"></param>
        /// <returns></returns>
        public async Task<Result<UserPartTimeDto>> GetUserPartTimeEntity(GetUserPartTimeEntity getEntity)
        {
            var entity = await _userPartTimeRepo.GetUserPartTimeList(getEntity);
            return Result<UserPartTimeDto>.Ok(entity, "");
        }

        /// <summary>
        /// 修改用户兼任
        /// </summary>
        /// <param name="upsertdel"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdateUserPartTime(UserPartTimeUpdateDel upsertdel)
        {
            long oldUserId = long.Parse(upsertdel.Old_UserId);
            long userId = long.Parse(upsertdel.UserId);
            long departmentId = long.Parse(upsertdel.PartTimeDeptId);
            long positionId = long.Parse(upsertdel.PartTimePositionId);
            return await _db.ExecuteInTranAsync(async () =>
            {
                ValidatePartTimePeriod(upsertdel.StartTime, upsertdel.EndTime);
                var users = await LockPartTimeUsers(oldUserId, userId);
                await EnsureOriginalExists(upsertdel);
                EnsureEmployed(users.GetValueOrDefault(userId));
                bool keyChanged = oldUserId != userId ||
                    long.Parse(upsertdel.Old_PartTimeDeptId) != departmentId ||
                    long.Parse(upsertdel.Old_PartTimePositionId) != positionId;
                if (keyChanged && await _userPartTimeRepo.GetUserPartTimeCount(userId, departmentId, positionId))
                    throw new BusinessException(_localization.ReturnMsg($"{_this}IsExist"));

                var entity = new UserPartTimeEntity
                {
                    UserId = userId,
                    PartTimeDeptId = departmentId,
                    PartTimePositionId = positionId,
                    StartTime = upsertdel.StartTime!.Value,
                    EndTime = upsertdel.EndTime!.Value,
                    ModifiedBy = _loginuser.UserId,
                    ModifiedDate = DateTime.Now
                };
                int count = await _userPartTimeRepo.UpdateUserPartTime(upsertdel, entity);
                if (count != 1)
                    throw new BusinessException(_localization.ReturnMsg($"{_this}RecordChanged"), 409);
                await RecalculatePartTimeFlags(oldUserId, userId);
                return Result<int>.Ok(count, _localization.ReturnMsg($"{_this}UpdateSuccess"));
            });
        }

        /// <summary>
        /// 校验兼职起止时间
        /// </summary>
        private void ValidatePartTimePeriod(DateTime? start, DateTime? end)
        {
            if (!start.HasValue || !end.HasValue || start.Value == default || end.Value == default)
                throw new BusinessException(_localization.ReturnMsg($"{_this}TimeRequired"));
            if (end.Value <= start.Value)
                throw new BusinessException(_localization.ReturnMsg($"{_this}TimeOrderInvalid"));
        }

        /// <summary>
        /// 先获取交接锁，再按用户顺序加锁
        /// </summary>
        private async Task<Dictionary<long, UserInfoEntity>> LockPartTimeUsers(params long[] userIds)
        {
            await ReviewTaskLock.AcquireAsync(_db, _localization);
            var users = new Dictionary<long, UserInfoEntity>();
            foreach (long userId in userIds.Distinct().OrderBy(id => id))
            {
                var user = await _userPartTimeRepo.GetUserForUpdate(userId);
                if (user != null) users.Add(userId, user);
            }
            return users;
        }

        /// <summary>
        /// 校验目标用户在职
        /// </summary>
        private void EnsureEmployed(UserInfoEntity? user)
        {
            if (user == null || user.IsEmployed != 1)
                throw new BusinessException(_localization.ReturnMsg($"{_this}UserUnavailable"));
        }

        /// <summary>
        /// 校验原兼职记录
        /// </summary>
        private async Task EnsureOriginalExists(UserPartTimeUpdateDel original)
        {
            if (!await _userPartTimeRepo.OriginalExistsForUpdate(original))
                throw new BusinessException(_localization.ReturnMsg($"{_this}RecordChanged"), 409);
        }

        /// <summary>
        /// 按实际记录重算兼职标记
        /// </summary>
        private async Task RecalculatePartTimeFlags(params long[] userIds)
        {
            foreach (long userId in userIds.Distinct().OrderBy(id => id))
            {
                bool exists = await _userPartTimeRepo.GetUserPartTimeIsExist(userId);
                int count = await _userPartTimeRepo.UpdateUserPartTime(userId, exists ? 1 : 0);
                if (count != 1)
                    throw new BusinessException(_localization.ReturnMsg($"{_this}RecordChanged"), 409);
            }
        }
    }
}
