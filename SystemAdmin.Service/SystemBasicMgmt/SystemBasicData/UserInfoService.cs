using Konscious.Security.Cryptography;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using OfficeOpenXml;
using SqlSugar;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using SystemAdmin.Common.Excel;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Commands;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Dto;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;
using SystemAdmin.Repository.SystemBasicMgmt.SystemBasicData;
using SystemAdmin.Repository.SystemBasicMgmt.UserSettings;
using SystemAdmin.Repository.FormBusiness.Workflow;

namespace SystemAdmin.Service.SystemBasicMgmt.SystemBasicData
{
    public class UserInfoService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<UserInfoService> _logger;
        private readonly SqlSugarScope _db;
        private readonly MinioService _minioService;
        private readonly UserInfoRepository _userInfoRepo;
        private readonly LocalizationService _localization;
        private readonly UserAgentRepository _userAgentRepo;
        private readonly string _this = "SystemBasicMgmt.SystemBasicData.UserInfo";
        private readonly string _thisExcel = "SystemBasicMgmt.SystemBasicData.UserExcel_";

        public UserInfoService(CurrentUser loginuser, ILogger<UserInfoService> logger, SqlSugarScope db, MinioService minioService, UserInfoRepository userInfoRepo, LocalizationService localization, UserAgentRepository userAgentRepo)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _minioService = minioService;
            _userInfoRepo = userInfoRepo;
            _localization = localization;
            _userAgentRepo = userAgentRepo;
        }

        /// <summary>
        /// 国籍下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<NationalityDropDto>>> GetNationalityDrop()
        {
            var drop = await _userInfoRepo.GetNationalityDrop();
            return Result<List<NationalityDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 部门树下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
        {
            var drop = await _userInfoRepo.GetDepartmentDrop();
            return Result<List<DepartmentDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 职级下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<PositionDropDto>>> GetPositionDrop()
        {
            var drop = await _userInfoRepo.GetPositionDrop();
            return Result<List<PositionDropDto>>.Ok(drop, "");
        }


        /// <summary>
        /// 职业下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<UserLaborDropDto>>> GetLaborDrop()
        {
            var drop = await _userInfoRepo.GetLaborDrop();
            return Result<List<UserLaborDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 角色下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<RoleInfoDropDto>>> GetRoleDrop()
        {
            var drop = await _userInfoRepo.GetRoleDrop();
            return Result<List<RoleInfoDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 上传用户头像（新增用户）
        /// </summary>
        /// <param name="file"></param>
        /// <returns></returns>
        public async Task<Result<string>> UploadAvatar(IFormFile file)
        {
            // 1. 判空
            if (file == null || file.Length == 0)
            {
                return Result<string>.Failure(400, _localization.ReturnMsg($"{_this}AvatarFileNotNull"));
            }

            // 2. 限制图片格式
            var allowed = new[] { ".png", ".jpg", ".jpeg" };
            var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant();

            if (!allowed.Contains(ext))
            {
                return Result<string>.Failure(400, _localization.ReturnMsg($"{_this}AvatarInvalidImageFormat"));
            }

            // 4. 上传到 MinIO
            var avatarUrl = await _minioService.UploadFile(file.FileName, file.OpenReadStream(), file.ContentType);

            return Result<string>.Ok(avatarUrl, _localization.ReturnMsg($"{_this}UploadSuccess"));
        }

        /// <summary>
        /// 上传用户头像（修改）
        /// </summary>
        /// <param name="file"></param>
        /// <returns></returns>
        public async Task<Result<string>> UploadAvatar(string userId, IFormFile file)
        {
            // 1. 判空
            if (file == null || file.Length == 0)
            {
                return Result<string>.Failure(400, _localization.ReturnMsg($"{_this}AvatarFileNotNull"));
            }

            // 2. 限制图片格式
            var allowed = new[] { ".png", ".jpg", ".jpeg" };
            var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant();

            if (!allowed.Contains(ext))
            {
                return Result<string>.Failure(400, _localization.ReturnMsg($"{_this}AvatarInvalidImageFormat"));
            }

            // 4. 上传到 MinIO
            var avatarUrl = await _minioService.UploadFile(file.FileName, file.OpenReadStream(), file.ContentType);

            var updateAvatarCount = await _db.ExecuteInTranAsync(() => _userInfoRepo.UpdateUserAvatar(long.Parse(userId), avatarUrl));

            return updateAvatarCount >= 1
                    ? Result<string>.Ok(avatarUrl, _localization.ReturnMsg($"{_this}UploadSuccess"))
                    : Result<string>.Failure(400, _localization.ReturnMsg($"{_this}UploadFailed"));
        }

        /// <summary>
        /// 新增用户
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> InsertUserInfo(UserInfoUpsert upsert)
        {
            if (string.IsNullOrEmpty(upsert.LoginNo) || string.IsNullOrEmpty(upsert.PassWord))
            {
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}ValidationLoginNoPassWrodNotNull"));
            }
            if (await _userInfoRepo.UserNoIsExist(upsert.UserNo, upsert.LoginNo))
            {
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}UserNoRepat"));
            }
            if (!ValidatePassword(upsert.PassWord))
            {
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}ValidationPassWrodError"));
            }
            byte[] salt = GenerateSalt();
            string saltString = Convert.ToBase64String(salt);
            long userId = SnowFlakeSingle.Instance.NextId();

            // 新增用户信息
            var entity = new UserInfoEntity()
            {
                UserId = userId,
                DepartmentId = long.Parse(upsert.DepartmentId),
                PositionId = long.Parse(upsert.PositionId),
                UserNo = upsert.UserNo,
                UserNameCn = upsert.UserNameCn,
                UserNameEn = upsert.UserNameEn,
                Gender = upsert.Gender,
                HireDate = upsert.HireDate,
                NationalityId = long.Parse(upsert.NationalityId),
                LaborId = long.Parse(upsert.LaborId),
                Email = upsert.Email,
                PhoneNumber = upsert.PhoneNumber,
                LoginNo = upsert.LoginNo,
                PassWord = HashPasswordWithArgon2id(upsert.PassWord, salt),
                PwdSalt = saltString,
                AvatarAddress = upsert.AvatarAddress,
                IsReview = upsert.IsReview,
                IsRealtimeNotification = upsert.IsRealtimeNotification,
                IsScheduledNotification = upsert.IsScheduledNotification,
                NoticeLanguage = upsert.NoticeLanguage,
                IsEmployed = upsert.IsEmployed,
                IsFreeze = upsert.IsFreeze,
                CreatedBy = _loginuser.UserId,
                CreatedDate = DateTime.Now
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int insertUserCount = await _userInfoRepo.InsertUserInfo(entity);

                // 新增用户权限
                var insertUserRole = new UserRoleEntity()
                {
                    UserId = userId,
                    RoleId = long.Parse(upsert.RoleId),
                    CreatedBy = _loginuser.UserId,
                    CreatedDate = DateTime.Now
                };
                int insertUserRoleCount = await _userInfoRepo.InsertUserRole(insertUserRole);
                return new { insertUserCount, insertUserRoleCount };
            });
            var insertUserCount = txResult.insertUserCount;
            var insertUserRoleCount = txResult.insertUserRoleCount;

            return insertUserCount >= 1 && insertUserRoleCount >= 1
                    ? Result<int>.Ok(insertUserCount, _localization.ReturnMsg($"{_this}InsertSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}InsertFailed"));
        }

        /// <summary>
        /// 删除用户
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        public async Task<Result<int>> DeleteUserInfo(string userId)
        {
            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                // 删除用户信息
                int delUserCount = await _userInfoRepo.DeleteUserInfo(long.Parse(userId));
                // 删除用户权限
                int delUserRoleCount = await _userInfoRepo.DeleteUserRoleInfo(long.Parse(userId));
                // 删除用户代理
                int delUserAgentCount = await _userInfoRepo.DeleteUserAgent(long.Parse(userId));
                // 删除用户兼任
                int delUserPartTimeCount = await _userInfoRepo.DeleteUserPartTime(long.Parse(userId));
                // 删除用户账号锁定记录
                int delUserLockCount = await _userInfoRepo.DeleteUserLock(long.Parse(userId));
                return new { delUserCount, delUserRoleCount };
            });
            var delUserCount = txResult.delUserCount;
            var delUserRoleCount = txResult.delUserRoleCount;

            return delUserCount >= 1 && delUserRoleCount >= 1
                    ? Result<int>.Ok(delUserCount, _localization.ReturnMsg($"{_this}DeleteSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
        }

        /// <summary>
        /// 修改用户
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdateUserInfo(UserInfoUpsert upsert)
        {
            string updatePassWord = string.Empty;
            string updateSaltString = string.Empty;

            if (!string.IsNullOrEmpty(upsert.PassWord))
            {
                if (!ValidatePassword(upsert.PassWord))
                {
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}ValidationPassWrodError"));
                }
                else
                {
                    byte[] salt = GenerateSalt();
                    updateSaltString = Convert.ToBase64String(salt);
                    updatePassWord = HashPasswordWithArgon2id(upsert.PassWord, salt);
                }
            }
            else
            {
                UserInfoEntity user = await _userInfoRepo.GetUserPasswordAndSalt(long.Parse(upsert.UserId));
                updateSaltString = user.PwdSalt;
                updatePassWord = user.PassWord;
            }

            // 修改用户信息
            var entity = new UserInfoEntity
            {
                UserId = long.Parse(upsert.UserId),
                UserNo = upsert.UserNo,
                DepartmentId = long.Parse(upsert.DepartmentId),
                PositionId = long.Parse(upsert.PositionId),
                UserNameCn = upsert.UserNameCn,
                UserNameEn = upsert.UserNameEn,
                Gender = upsert.Gender,
                HireDate = upsert.HireDate,
                NationalityId = long.Parse(upsert.NationalityId),
                LaborId = long.Parse(upsert.LaborId),
                Email = upsert.Email,
                PhoneNumber = upsert.PhoneNumber,
                LoginNo = upsert.LoginNo,
                PassWord = updatePassWord,
                PwdSalt = updateSaltString,
                AvatarAddress = upsert.AvatarAddress,
                IsEmployed = upsert.IsEmployed,
                IsReview = upsert.IsReview,
                IsRealtimeNotification = upsert.IsRealtimeNotification,
                IsScheduledNotification = upsert.IsScheduledNotification,
                NoticeLanguage = upsert.NoticeLanguage,
                IsFreeze = upsert.IsFreeze,
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = DateTime.Now
            };

            long replacementId = 0;
            return await _db.ExecuteInTranAsync(async () =>
            {
                var partTimes = new List<UserPartTimeEntity>();
                var agents = new List<UserAgentEntity>();
                var handoverTime = DateTime.Now;
                UserInfoEntity? replacement = null;
                if (upsert.IsEmployed == 0)
                {
                    // 离职和关系交接在同一事务内完成。
                    await ReviewTaskLock.AcquireAsync(_db, _localization, exclusive: true);
                    handoverTime = DateTime.Now;
                    partTimes = await _db.Queryable<UserPartTimeEntity>().With("WITH(UPDLOCK, HOLDLOCK)")
                        .Where(partTime => partTime.UserId == entity.UserId).ToListAsync();
                    agents = await _db.Queryable<UserAgentEntity>().With("WITH(UPDLOCK, HOLDLOCK)")
                        .Where(agent => agent.AgentUserId == entity.UserId || agent.SubstituteUserId == entity.UserId).ToListAsync();
                    bool hasPartTime = partTimes.Any(partTime => partTime.StartTime < partTime.EndTime && partTime.EndTime > handoverTime);
                    bool hasAgent = agents.Any(agent => agent.AgentUserId == entity.UserId &&
                        agent.SubstituteUserId != entity.UserId && agent.StartTime < agent.EndTime && agent.EndTime > handoverTime);
                    if ((upsert.HandoverPartTime && hasPartTime) || (upsert.HandoverAgent && hasAgent))
                    {
                        if (!long.TryParse(upsert.ReviewReplacementUserId, out replacementId) || replacementId <= 0)
                            return Result<int>.Failure(409, _localization.ReturnMsg($"{_this}ReviewReplacementRequired"));
                        if (replacementId == entity.UserId)
                            return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}ReviewReplacementUnavailable"));
                        replacement = await _db.Queryable<UserInfoEntity>().With(SqlWith.UpdLock)
                            .Where(user => user.UserId == replacementId).FirstAsync();
                        if (replacement == null || replacement.IsEmployed != 1 || replacement.IsFreeze != 0)
                            return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}ReviewReplacementUnavailable"));
                        var now = handoverTime;
                        bool isRepresented = await _db.Queryable<UserAgentEntity>().With("WITH(UPDLOCK, HOLDLOCK)")
                            .Where(agent => agent.SubstituteUserId == replacementId && agent.AgentUserId != entity.UserId &&
                                agent.StartTime <= now && now < agent.EndTime).AnyAsync();
                        if (upsert.HandoverAgent && isRepresented)
                            return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}ReviewReplacementUnavailable"));
                    }
                }

                int updateUserCount = await _userInfoRepo.UpdateUserInfo(entity);
                if (updateUserCount < 1)
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}UpdateFailed"));

                // 修改用户角色
                var updateUserRole = new UserRoleEntity()
                {
                    UserId = long.Parse(upsert.UserId),
                    RoleId = long.Parse(upsert.RoleId),
                    ModifiedBy = _loginuser.UserId,
                    ModifiedDate = DateTime.Now
                };
                await _userInfoRepo.UpdateUserRoleInfo(updateUserRole);
                if (upsert.IsEmployed == 0)
                    await HandoverUserRelations(entity.UserId, replacement, partTimes,
                        agents, handoverTime, upsert.HandoverAgent, upsert.HandoverPartTime);
                return Result<int>.Ok(updateUserCount, _localization.ReturnMsg($"{_this}UpdateSuccess"));
            });
        }

        /// <summary>
        /// 查询离职人员的有效代理和兼任关系总数
        /// </summary>
        public async Task<Result<int>> GetReviewHandoverCount(string userId)
        {
            if (!long.TryParse(userId, out long id) || id <= 0)
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}ReviewHandoverUserInvalid"));
            var now = DateTime.Now;
            int partTimeCount = await _db.Queryable<UserPartTimeEntity>()
                .Where(partTime => partTime.UserId == id && partTime.StartTime < partTime.EndTime && partTime.EndTime > now).CountAsync();
            int agentCount = await _db.Queryable<UserAgentEntity>()
                .Where(agent => agent.AgentUserId == id && agent.SubstituteUserId != id &&
                    agent.StartTime < agent.EndTime && agent.EndTime > now).CountAsync();
            return Result<int>.Ok(partTimeCount + agentCount, "");
        }

        /// <summary>
        /// 继承有效期内的兼职和代理职责，并清理离职人员原有关系
        /// </summary>
        private async Task HandoverUserRelations(long userId, UserInfoEntity? replacement,
            List<UserPartTimeEntity> partTimes, List<UserAgentEntity> agents,
            DateTime now, bool handoverAgent, bool handoverPartTime)
        {
            long replacementId = replacement?.UserId ?? 0;

            if (replacement != null && handoverPartTime)
            {
                foreach (var partTime in partTimes.Where(item => item.StartTime < item.EndTime && item.EndTime > now))
                {
                    if (replacement.DepartmentId == partTime.PartTimeDeptId && replacement.PositionId == partTime.PartTimePositionId)
                        continue;
                    bool exists = await _db.Queryable<UserPartTimeEntity>().With("WITH(UPDLOCK, HOLDLOCK)")
                        .Where(item => item.UserId == replacementId && item.PartTimeDeptId == partTime.PartTimeDeptId &&
                            item.PartTimePositionId == partTime.PartTimePositionId).AnyAsync();
                    if (exists) continue;
                    partTime.UserId = replacementId;
                    partTime.ModifiedBy = _loginuser.UserId;
                    partTime.ModifiedDate = now;
                    await _db.Insertable(partTime).ExecuteCommandAsync();
                }
            }
            await _db.Deleteable<UserPartTimeEntity>().Where(item => item.UserId == userId).ExecuteCommandAsync();

            await _db.Deleteable<UserAgentEntity>()
                .Where(agent => agent.AgentUserId == userId || agent.SubstituteUserId == userId).ExecuteCommandAsync();

            var inherited = new List<UserAgentEntity>();
            if (replacement != null && handoverAgent)
            {
                // 以接手人原有记录为准，不改变其时间段。
                var remaining = await _db.Queryable<UserAgentEntity>()
                    .With("WITH(UPDLOCK, HOLDLOCK)").ToListAsync();
                var existingOwners = remaining.Where(agent => agent.AgentUserId == replacementId)
                    .Select(agent => agent.SubstituteUserId).ToHashSet();
                var inheritedCandidates = agents.Where(agent => agent.AgentUserId == userId &&
                        agent.SubstituteUserId != replacementId && agent.SubstituteUserId != userId && agent.EndTime > now && agent.StartTime < agent.EndTime &&
                        !existingOwners.Contains(agent.SubstituteUserId))
                    .Select(agent => new UserAgentEntity
                    {
                        SubstituteUserId = agent.SubstituteUserId,
                        AgentUserId = replacementId,
                        StartTime = agent.StartTime < now ? now : agent.StartTime,
                        EndTime = agent.EndTime,
                        CreatedBy = agent.CreatedBy,
                        CreatedDate = agent.CreatedDate,
                        ModifiedBy = _loginuser.UserId,
                        ModifiedDate = now
                    }).ToList();

                // 仅合并本次迁入的重叠时间段。
                foreach (var group in inheritedCandidates.GroupBy(agent => agent.SubstituteUserId))
                {
                    UserAgentEntity? current = null;
                    foreach (var agent in group.OrderBy(item => item.StartTime).ThenBy(item => item.EndTime))
                    {
                        if (current != null && agent.StartTime < current.EndTime)
                        {
                            if (agent.EndTime > current.EndTime)
                                current.EndTime = agent.EndTime;
                            continue;
                        }
                        current = agent;
                        inherited.Add(current);
                    }
                }

                foreach (var agent in inherited)
                    await ValidateHandoverProxyPeriod(agent.SubstituteUserId, replacementId,
                        agent.StartTime, agent.EndTime, remaining);

                if (inherited.Count > 0)
                    await _db.Insertable(inherited).ExecuteCommandAsync();
            }

            // 原代理人的状态也可能因清理关系而改变。
            foreach (long agentId in agents.Select(agent => agent.AgentUserId).Distinct()
                .Where(id => id != userId && id != replacementId))
            {
                bool exists = await _db.Queryable<UserAgentEntity>().Where(agent => agent.AgentUserId == agentId).AnyAsync();
                await _db.Updateable<UserInfoEntity>().SetColumns(user => user.IsAgent == (exists ? 1 : 0))
                    .Where(user => user.UserId == agentId).ExecuteCommandAsync();
            }

            await _db.Updateable<UserInfoEntity>()
                .SetColumns(user => new UserInfoEntity { IsPartTime = 0, IsAgent = 0 })
                .Where(user => user.UserId == userId).ExecuteCommandAsync();
            if (replacement != null)
            {
                bool isPartTime = await _db.Queryable<UserPartTimeEntity>().Where(item => item.UserId == replacementId).AnyAsync();
                bool isAgent = await _db.Queryable<UserAgentEntity>().Where(item => item.AgentUserId == replacementId).AnyAsync();
                await _db.Updateable<UserInfoEntity>()
                    .SetColumns(user => new UserInfoEntity { IsPartTime = isPartTime ? 1 : 0, IsAgent = isAgent ? 1 : 0 })
                    .Where(user => user.UserId == replacementId)
                    .ExecuteCommandAsync();
            }
        }

        /// <summary>
        /// 校验接手后的代理时间
        /// </summary>
        private async Task ValidateHandoverProxyPeriod(long ownerId, long agentId, DateTime start, DateTime end,
            List<UserAgentEntity> relations)
        {
            bool conflict = relations.Any(item => item.StartTime < end && start < item.EndTime &&
                (item.SubstituteUserId == ownerId || item.AgentUserId == ownerId ||
                    item.SubstituteUserId == agentId));
            var pending = await _userAgentRepo.GetOverlappingPendingLeaves(
                new List<long?> { ownerId, agentId }, null, start, end);
            conflict |= pending.Any(item => item.SubstituteUserId == ownerId ||
                item.AgentUserId == ownerId || item.SubstituteUserId == agentId);
            if (conflict)
                throw new BusinessException(_localization.ReturnMsg($"{_this}ReviewRelationConflict"));
        }

        /// <summary>
        /// 分页查询离职交接人员
        /// </summary>
        public Task<ResultPaged<UserInfoPageDto>> GetReviewHandoverUserPage(GetReviewHandoverUserPage getPage)
        {
            if (!long.TryParse(getPage.UserId, out long id) || id <= 0)
                throw new BusinessException(_localization.ReturnMsg($"{_this}ReviewHandoverUserInvalid"));
            return _userInfoRepo.GetReviewHandoverUserPage(getPage, id);
        }

        /// <summary>
        /// 查询用户实体
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        public async Task<Result<UserInfoEntityDto>> GetUserInfoEntity(string userId)
        {
            var entity = await _userInfoRepo.GetUserInfoEntity(long.Parse(userId));
            return Result<UserInfoEntityDto>.Ok(entity, "");
        }

        /// <summary>
        /// 查询用户分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<UserInfoPageDto>> GetUserInfoPage(GetUserInfoPage getPage)
        {
            return await _userInfoRepo.GetUserInfoPage(getPage);
        }

        /// <summary>
        /// 导出用户Excel表格
        /// </summary>
        /// <param name="getExcel"></param>
        /// <returns></returns>
        public async Task<byte[]> GetUserInfoExcel(GetUserInfoExcel getExcel)
        {
            try
            {
                DataTable dt = await _userInfoRepo.GetUserInfoExcel(getExcel);
                ExcelPackage.License.SetNonCommercialPersonal("Your Name");

                using var package = new ExcelPackage();
                var ws = package.Workbook.Worksheets.Add(_localization.ReturnMsg($"{_thisExcel}UserInfo"));

                var columnConfigs = new Dictionary<string, ExcelColumnConfig>
                {
                    { "UserNo", ExcelColumnConfig.Text },// 工号，防前导零消失
                    { "UserNameCn", ExcelColumnConfig.Text },// 姓名（中文）
                    { "UserNameEn", ExcelColumnConfig.Text },// 姓名（英文）
                    { "DepartmentName", ExcelColumnConfig.Text },// 部门名称
                    { "PositionName", ExcelColumnConfig.Text },// 职位名称
                    { "HireDate", ExcelColumnConfig.Date },// 入职日期 yyyy/MM/dd
                    { "GenderName", ExcelColumnConfig.Text },// 性别
                    { "NationalityName",ExcelColumnConfig.Text },// 国籍
                    { "Email", ExcelColumnConfig.Text },// 邮箱，防 @ 被解析
                    { "PhoneNumber", ExcelColumnConfig.Text },// 手机号，防科学计数
                    { "IsEmployedName", ExcelColumnConfig.Text },// 在职状态
                    { "IsReviewName", ExcelColumnConfig.Text },// 审批状态
                    { "IsFreezeName", ExcelColumnConfig.Text },// 冻结状态
                };
                var headers = new Dictionary<string, string>
                {
                    { "UserNo", _localization.ReturnMsg($"{_thisExcel}UserNo") },
                    { "UserNameCn", _localization.ReturnMsg($"{_thisExcel}UserNameCn") },
                    { "UserNameEn", _localization.ReturnMsg($"{_thisExcel}UserNameEn") },
                    { "DepartmentName", _localization.ReturnMsg($"{_thisExcel}DepartmentName") },
                    { "PositionName", _localization.ReturnMsg($"{_thisExcel}PositionName") },
                    { "HireDate", _localization.ReturnMsg($"{_thisExcel}HireDate") },
                    { "GenderName", _localization.ReturnMsg($"{_thisExcel}GenderName") },
                    { "NationalityName", _localization.ReturnMsg($"{_thisExcel}NationalityName") },
                    { "Email", _localization.ReturnMsg($"{_thisExcel}Email") },
                    { "PhoneNumber", _localization.ReturnMsg($"{_thisExcel}PhoneNumber") },
                    { "IsEmployedName", _localization.ReturnMsg($"{_thisExcel}IsEmployedName") },
                    { "IsReviewName", _localization.ReturnMsg($"{_thisExcel}IsReviewName") },
                    { "IsFreezeName", _localization.ReturnMsg($"{_thisExcel}IsFreezeName") }
                };

                ExcelStyleHelper.ApplyStandardStyle(ws, dt, headers, false, columnConfigs);
                package.Workbook.CalcMode = ExcelCalcMode.Manual;

                return package.GetAsByteArray();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "生成 Excel 文件失败");
                return Array.Empty<byte>();
            }
        }

        /// <summary>
        /// 验证密码是否符合规范（必须为8-16位，包含小写、大写、数字和特殊字符）
        /// </summary>
        /// <param name="password"></param>
        /// <returns></returns>
        public bool ValidatePassword(string password)
        {
            if (string.IsNullOrEmpty(password) || password.Length < 8 || password.Length > 16)
            {
                return false;
            }
            return Regex.IsMatch(password, @"(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z0-9])");
        }

        /// <summary>
        /// 生成安全随机盐（16字节）
        /// </summary>
        /// <param name="length"></param>
        /// <returns></returns>
        public byte[] GenerateSalt(int length = 16)
        {
            byte[] salt = new byte[length];
            RandomNumberGenerator.Fill(salt);
            return salt;
        }

        /// <summary>
        /// 用户密码加密（Argon2id）
        /// </summary>
        /// <param name="password"></param>
        /// <param name="salt"></param>
        /// <returns></returns>
        public string HashPasswordWithArgon2id(string password, byte[] salt)
        {
            byte[] passwordBytes = Encoding.UTF8.GetBytes(password);

            try
            {
                using var argon2 = new Argon2id(passwordBytes)
                {
                    Salt = salt,
                    DegreeOfParallelism = 4, // 固定并行度，而不是使用 Environment.ProcessorCount
                    MemorySize = 65536,      // 固定内存大小(64KB)
                    Iterations = 3           // 固定迭代次数
                };

                byte[] hash = argon2.GetBytes(32); // 256位 hash
                return Convert.ToBase64String(hash);
            }
            finally
            {
                // 安全擦除密码内存
                Array.Clear(passwordBytes, 0, passwordBytes.Length);
            }
        }
    }
}
