using Microsoft.Extensions.Logging;
using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Commands;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Repository.SystemBasicMgmt.SystemBasicData;

namespace SystemAdmin.Service.SystemBasicMgmt.SystemBasicData
{
    public class NationalityInfoService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<NationalityInfoService> _logger;
        private readonly SqlSugarScope _db;
        private readonly NationalityInfoRepository _nationRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "SystemBasicMgmt.SystemBasicData.NationalityInfo";

        public NationalityInfoService(CurrentUser loginuser, ILogger<NationalityInfoService> logger, SqlSugarScope db, NationalityInfoRepository nationRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _nationRepo = nationRepo;
            _localization = localization;
        }

        /// <summary>
        /// 新增国籍
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> InsertNationalityInfo(NationalityInfoUpsert upsert)
        {
            var entity = new NationalityInfoEntity()
            {
                NationalityId = SnowFlakeSingle.Instance.NextId(),
                NationNameCn = upsert.NationNameCn,
                NationNameEn = upsert.NationNameEn,
                Remark = upsert.Remark,
                CreatedBy = _loginuser.UserId,
                CreatedDate = DateTime.Now,
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _nationRepo.InsertNationalityInfo(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}InsertSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}InsertFailed"));
        }

        /// <summary>
        /// 删除国籍
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> DeleteNationalityInfo(string nationalityId)
        {
            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _nationRepo.DeleteNationalityInfo(long.Parse(nationalityId));
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}DeleteSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
        }


        /// <summary>
        /// 修改国籍
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdateNationalityInfo(NationalityInfoUpsert upsert)
        {
            var entity = new NationalityInfoEntity()
            {
                NationalityId = long.Parse(upsert.NationalityId),
                NationNameCn = upsert.NationNameCn,
                NationNameEn = upsert.NationNameEn,
                Remark = upsert.Remark,
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = DateTime.Now,
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _nationRepo.UpdateNationalityInfo(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}UpdateSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}UpdateFailed"));
        }

        /// <summary>
        /// 查询国籍实体
        /// </summary>
        /// <param name="getEntity"></param>
        /// <returns></returns>
        public async Task<Result<NationalityInfoDto>> GetNationalityEntity(string nationalityId)
        {
            var entity = await _nationRepo.GetNationalityEntity(long.Parse(nationalityId));
            return Result<NationalityInfoDto>.Ok(entity, "");
        }

        /// <summary>
        /// 查询国籍列表
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<NationalityInfoDto>>> GetNationalityInfoList()
        {
            var list = await _nationRepo.GetNationalityInfoList();
            return Result<List<NationalityInfoDto>>.Ok(list, "");
        }
    }
}
