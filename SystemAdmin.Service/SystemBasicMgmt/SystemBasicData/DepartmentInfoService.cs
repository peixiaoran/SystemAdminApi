using Microsoft.Extensions.Logging;
using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Commands;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Queries;
using SystemAdmin.Repository.SystemBasicMgmt.SystemBasicData;

namespace SystemAdmin.Service.SystemBasicMgmt.SystemBasicData
{
    /// <summary>
    /// 部门资料服务类
    /// </summary>
    public class DepartmentInfoService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<DepartmentInfoService> _logger;
        private readonly SqlSugarScope _db;
        private readonly DepartmentInfoRepository _deptInfoRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "SystemBasicMgmt.SystemBasicData.DeptInfo";

        public DepartmentInfoService(CurrentUser loginuser, ILogger<DepartmentInfoService> logger, SqlSugarScope db, DepartmentInfoRepository deptInfoRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _deptInfoRepo = deptInfoRepo;
            _localization = localization;
        }

        /// <summary>
        /// 部门下拉
        /// </summary>
        public async Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
        {
            var drop = await _deptInfoRepo.GetDepartmentDrop();
            return Result<List<DepartmentDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 厂区下拉
        /// </summary>
        public async Task<Result<List<SiteDropDto>>> GetSiteDrop()
        {
            var drop = await _deptInfoRepo.GetSiteDrop();
            return Result<List<SiteDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 部门职能下拉
        /// </summary>
        public async Task<Result<List<DepartmentFunctionsDropDto>>> GetDepartmentFunctionsDrop()
        {
            var drop = await _deptInfoRepo.GetDepartmentFunctionsDrop();
            return Result<List<DepartmentFunctionsDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 部门级别下拉
        /// </summary>
        public async Task<Result<List<DepartmentLevelDropDto>>> GetDepartmentLevelDrop()
        {
            var drop = await _deptInfoRepo.GetDepartmentLevelDrop();
            return Result<List<DepartmentLevelDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 新增部门
        /// </summary>
        public async Task<Result<int>> InsertDepartmentInfo(DepartmentInfoUpsert upsert)
        {
            var functions = await NormalizeDepartmentFunctions(upsert.DepartmentFunctions);
            if (functions == null)
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}FunctionsInvalid"));

            var entity = new DepartmentInfoEntity()
            {
                DepartmentId = SnowFlakeSingle.Instance.NextId(),
                DepartmentCode = upsert.DepartmentCode,
                DepartmentNameCn = upsert.DepartmentNameCn,
                DepartmentNameEn = upsert.DepartmentNameEn,
                ParentId = long.TryParse(upsert.ParentId, out var iParentId) ? iParentId : null,
                Site = upsert.Site,
                DepartmentLevelId = long.Parse(upsert.DepartmentLevelId),
                SortOrder = upsert.SortOrder,
                Landline = upsert.Landline,
                Email = upsert.Email,
                Address = upsert.Address,
                Description = upsert.Description,
                CreatedBy = _loginuser.UserId,
                CreatedDate = DateTime.Now,
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _deptInfoRepo.InsertDepartmentInfo(entity);
                if (count > 0)
                    await _deptInfoRepo.ReplaceDepartmentFunctions(entity.DepartmentId, functions, _loginuser.UserId, entity.CreatedDate);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}InsertSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}InsertFailed"));

        }

        /// <summary>
        /// 删除部门
        /// </summary>
        public async Task<Result<int>> DeleteDepartmentInfo(string deptId)
        {
            var userList = await _deptInfoRepo.GetUserInfoList();
            var deptList = await _deptInfoRepo.GetDepartmentInfoList();

            var deptChildrenMap = deptList.GroupBy(dept => dept.ParentId ?? 0).ToDictionary(g => g.Key, g => g.ToList());

            bool CanDelete(long deptId)
            {
                if (userList.Any(user => user.DepartmentId == deptId)) return false;

                if (deptChildrenMap.TryGetValue(deptId, out var children))
                {
                    foreach (var child in children)
                    {
                        if (!CanDelete(child.DepartmentId)) return false;
                    }
                }
                return true;
            }

            async Task<int> DeleteRecursive(long deptId)
            {
                int count = 0;

                if (deptChildrenMap.TryGetValue(deptId, out var children))
                {
                    foreach (var child in children)
                    {
                        count += await DeleteRecursive(child.DepartmentId);
                    }
                }

                count += await _deptInfoRepo.DeleteDepartmentInfo(deptId);
                return count;
            }

            if (!CanDelete(long.Parse(deptId)))
            {
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}NotDelete"));
            }

            var totalCount = await DeleteRecursive(long.Parse(deptId));
            return totalCount >= 1
                        ? Result<int>.Ok(totalCount, _localization.ReturnMsg($"{_this}DeleteSuccess"))
                        : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
        }

        /// <summary>
        /// 修改部门
        /// </summary>
        public async Task<Result<int>> UpdateDepartmentInfo(DepartmentInfoUpsert upsert)
        {
            var functions = await NormalizeDepartmentFunctions(upsert.DepartmentFunctions);
            if (functions == null)
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}FunctionsInvalid"));

            var entity = new DepartmentInfoEntity()
            {
                DepartmentId = long.Parse(upsert.DepartmentId),
                DepartmentCode = upsert.DepartmentCode,
                DepartmentNameCn = upsert.DepartmentNameCn,
                DepartmentNameEn = upsert.DepartmentNameEn,
                ParentId = long.TryParse(upsert.ParentId, out var iParentId) ? iParentId : null,
                Site = upsert.Site,
                DepartmentLevelId = long.Parse(upsert.DepartmentLevelId),
                SortOrder = upsert.SortOrder,
                Landline = upsert.Landline,
                Email = upsert.Email,
                Address = upsert.Address,
                Description = upsert.Description,
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = DateTime.Now,
            };

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _deptInfoRepo.UpdateDepartmentInfo(entity);
                if (count > 0)
                    await _deptInfoRepo.ReplaceDepartmentFunctions(entity.DepartmentId, functions, _loginuser.UserId, entity.ModifiedDate!.Value);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}UpdateSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}UpdateFailed"));
        }

        /// <summary>
        /// 校验并去重职能编码
        /// </summary>
        private async Task<List<string>?> NormalizeDepartmentFunctions(List<string>? functions)
        {
            var codes = (functions ?? []).Where(code => !string.IsNullOrWhiteSpace(code))
                .Select(code => code.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (codes.Count == 0) return new();

            var dictionary = (await _deptInfoRepo.GetDepartmentFunctionsDrop())
                .ToDictionary(item => item.DepartmentFunctions, StringComparer.OrdinalIgnoreCase);
            if (codes.Any(code => !dictionary.ContainsKey(code))) return null;
            return codes.Select(code => dictionary[code].DepartmentFunctions).ToList();
        }

        /// <summary>
        /// 查询部门实体
        /// </summary>
        public async Task<Result<DepartmentInfoDto>> GetDepartmentInfoEntity(string deptId)
        {
            var entity = await _deptInfoRepo.GetDepartmentInfoEntity(long.Parse(deptId));
            return Result<DepartmentInfoDto>.Ok(entity, "");
        }

        /// <summary>
        /// 查询部门树
        /// </summary>
        public async Task<Result<List<DepartmentInfoDto>>> GetDepartmentInfoTree(GetDepartmentTree getTree)
        {
            var tree = await _deptInfoRepo.GetDepartmentInfoTree(getTree);
            return Result<List<DepartmentInfoDto>>.Ok(tree, "");
        }
    }
}
