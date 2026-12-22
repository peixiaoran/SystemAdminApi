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
    public class DepartmentLevelService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<DepartmentLevelService> _logger;
        private readonly SqlSugarScope _db;
        private readonly DepartmentLevelRepository _deptLevelRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "SystemBasicMgmt.SystemBasicData.DeptLevel";

        public DepartmentLevelService(CurrentUser loginuser, ILogger<DepartmentLevelService> logger, SqlSugarScope db, DepartmentLevelRepository deptLevelRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _deptLevelRepo = deptLevelRepo;
            _localization = localization;
        }

        /// <summary>
        /// 新增部门级别
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> InsertDepartmentLevel(DepartmentLevelUpsert upsert)
        {
            var entity = new DepartmentLevelEntity()
            {
                DepartmentLevelId = SnowFlakeSingle.Instance.NextId(),
                DepartmentLevelCode = upsert.DepartmentLevelCode,
                DepartmentLevelNameCn = upsert.DepartmentLevelNameCn,
                DepartmentLevelNameEn = upsert.DepartmentLevelNameEn,
                SortOrder = upsert.SortOrder,
                Description = upsert.Description,
                CreatedBy = _loginuser.UserId,
                CreatedDate = DateTime.Now,
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _deptLevelRepo.InsertDepartmentLevel(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}InsertSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}InsertFailed"));
        }

        /// <summary>
        /// 删除部门级别
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> DeleteDepartmentLevel(string deptlevelId)
        {
            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _deptLevelRepo.DeleteDepartmentLevel(long.Parse(deptlevelId));
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}DeleteSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
        }

        /// <summary>
        /// 修改部门级别
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdateDepartmentLevel(DepartmentLevelUpsert upsert)
        {
            var entity = new DepartmentLevelEntity()
            {
                DepartmentLevelId = long.Parse(upsert.DepartmentLevelId),
                DepartmentLevelCode = upsert.DepartmentLevelCode,
                DepartmentLevelNameCn = upsert.DepartmentLevelNameCn,
                DepartmentLevelNameEn = upsert.DepartmentLevelNameEn,
                SortOrder = upsert.SortOrder,
                Description = upsert.Description,
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = DateTime.Now
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _deptLevelRepo.UpdateDepartmentLevel(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}UpdateSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}UpdateFailed"));
        }

        /// <summary>
        /// 查询部门级别实体
        /// </summary>
        /// <param name="deptlevelId"></param>
        /// <returns></returns>
        public async Task<Result<DepartmentLevelDto>> GetDepartmentLevelEntity(string deptlevelId)
        {
            var entity = await _deptLevelRepo.GetDepartmentLevelEntity(long.Parse(deptlevelId));
            return Result<DepartmentLevelDto>.Ok(entity, "");
        }

        /// <summary>
        /// 查询部门级别列表
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<DepartmentLevelDto>>> GetDepartmentLevelList()
        {
            var list = await _deptLevelRepo.GetDepartmentLevelList();
            return Result<List<DepartmentLevelDto>>.Ok(list, "");
        }
    }
}
