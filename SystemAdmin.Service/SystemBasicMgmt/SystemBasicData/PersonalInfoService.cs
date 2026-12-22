using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Commands;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Dto;
using SystemAdmin.Repository.SystemBasicMgmt.SystemBasicData;

namespace SystemAdmin.Service.SystemBasicMgmt.SystemBasicData
{
    public class PersonalInfoService
    {
        private readonly CurrentUser _loginuser;
        private readonly MinioService _minioService;
        private readonly ILogger<PersonalInfoService> _logger;
        private readonly SqlSugarScope _db;
        private readonly PersonalInfoRepository _personalInfoRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "SystemBasicMgmt.SystemBasicData.Personal";

        public PersonalInfoService(CurrentUser loginuser, MinioService minioService, ILogger<PersonalInfoService> logger, SqlSugarScope db, PersonalInfoRepository personalInfoRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _minioService = minioService;
            _logger = logger;
            _db = db;
            _personalInfoRepo = personalInfoRepo;
            _localization = localization;
        }

        /// <summary>
        /// 职业下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<UserLaborDropDto>>> GetLaborDrop()
        {
            var drop = await _personalInfoRepo.GetLaborDrop();
            return Result<List<UserLaborDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 部门下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
        {
            var drop = await _personalInfoRepo.GetDepartmentDrop();
            return Result<List<DepartmentDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 角色下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<RoleInfoDropDto>>> GetRoleDrop()
        {
            var drop = await _personalInfoRepo.GetRoleDrop();
            return Result<List<RoleInfoDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 上传用户头像
        /// </summary>
        /// <param name="userId"></param>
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

            // 5. 更新头像地址
            var count = await _personalInfoRepo.UpdateUserAvatar(long.Parse(userId), avatarUrl);

            return count >= 1
                    ? Result<string>.Ok(avatarUrl, _localization.ReturnMsg($"{_this}UploadSuccess"))
                    : Result<string>.Failure(400, _localization.ReturnMsg($"{_this}UploadFailed"));
        }

        /// <summary>
        /// 查询个人信息实体
        /// </summary>
        /// <returns></returns>
        public async Task<Result<PersonalInfoDto>> GetPersonalInfoEntity()
        {
            var entity = await _personalInfoRepo.GetPersonalInfoEntity(_loginuser.UserId);
            return Result<PersonalInfoDto>.Ok(entity, "");
        }

        /// <summary>
        /// 修改个人信息
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdatePersonalInfo(PersonalInfoUpsert upsert)
        {
            UserInfoEntity user = await _personalInfoRepo.GetUserPasswordAndSalt(_loginuser.UserId);

            string updatePassWord = string.Empty;
            string updateSaltString = string.Empty;

            if (!string.IsNullOrEmpty(upsert.PassWord))
            {
                //验证密码是否符合规范（必须为8-16位、包含小写、大写字母和数字）
                if (!_personalInfoRepo.ValidatePassword(upsert.PassWord))
                {
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}ValidationPassWrodError"));
                }
                else
                {
                    byte[] salt = _personalInfoRepo.GenerateSalt();
                    updateSaltString = Convert.ToBase64String(salt);
                    updatePassWord = _personalInfoRepo.HashPasswordWithArgon2id(upsert.PassWord, salt);
                }
            }
            else
            {
                updateSaltString = user.PwdSalt;
                updatePassWord = user.PassWord;
            }

            var entity = new UserInfoEntity
            {
                UserId = upsert.UserId,
                PhoneNumber = upsert.PhoneNumber,
                PassWord = updatePassWord,
                PwdSalt = updateSaltString,
                IsRealtimeNotification = upsert.IsRealtimeNotification,
                IsScheduledNotification = upsert.IsScheduledNotification,
                AvatarAddress = upsert.AvatarAddress,
                NoticeLanguage = upsert.NoticeLanguage,
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = DateTime.Now
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                var count = await _personalInfoRepo.UpdatePersonalInfo(_loginuser.UserId, entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}UpdateSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}UpdateFailed"));
        }

        /// <summary>
        /// 查询职级列表
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<PositionDropDto>>> GetPositionDrop()
        {
            var drop = await _personalInfoRepo.GetPositionDrop();
            return Result<List<PositionDropDto>>.Ok(drop, "");
        }
    }
}
