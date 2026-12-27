using Mapster;
using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;

namespace SystemAdmin.Repository.SystemBasicMgmt.SystemBasicData
{
    /// <summary>
    /// 部门资料数据访问类
    /// </summary>
    public class DepartmentInfoRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;

        public DepartmentInfoRepository(SqlSugarScope db, Language lang)
        {
            _db = db;
            _lang = lang;
        }

        /// <summary>
        /// 部门树下拉
        /// </summary>
        public async Task<List<DepartmentDropDto>> GetDepartmentDrop()
        {
            return await _db.Queryable<DepartmentInfoEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<DepartmentLevelEntity>((dept, deptlevel) => dept.DepartmentLevelId == deptlevel.DepartmentLevelId)
                            .OrderBy(dept => dept.SortOrder)
                            .Select((dept, deptlevel) => new DepartmentDropDto
                            {
                                DepartmentId = dept.DepartmentId,
                                DepartmentName = _lang.Locale == "zh-CN"
                                                 ? dept.DepartmentNameCn
                                                 : dept.DepartmentNameEn,
                                ParentId = dept.ParentId,
                            }).ToTreeAsync(menu => menu.DepartmentChildList, menu => menu.ParentId, null);
        }

        /// <summary>
        /// 厂区下拉
        /// </summary>
        public async Task<List<SiteDropDto>> GetSiteDrop()
        {
            return await _db.Queryable<DictionaryInfoEntity>()
                            .With(SqlWith.NoLock)
                            .Where(dic => dic.DicType == "Sites")
                            .OrderBy(dic => dic.SortOrder)
                            .Select(dic => new SiteDropDto
                            {
                                Site = dic.DicCode,
                                SiteName = _lang.Locale == "zh-CN"
                                              ? dic.DicNameCn
                                              : dic.DicNameEn
                            }).ToListAsync();
        }

        /// <summary>
        /// 部门职能下拉
        /// </summary>
        public async Task<List<DepartmentFunctionsDropDto>> GetDepartmentFunctionsDrop()
        {
            return await _db.Queryable<DictionaryInfoEntity>()
                            .With(SqlWith.NoLock)
                            .Where(dic => dic.DicType == "Functions")
                            .OrderBy(dic => dic.SortOrder)
                            .Select(dic => new DepartmentFunctionsDropDto
                            {
                                DepartmentFunctions = dic.DicCode,
                                DepartmentFunctionsName = _lang.Locale == "zh-CN"
                                                          ? dic.DicNameCn
                                                          : dic.DicNameEn
                            }).ToListAsync();
        }

        /// <summary>
        /// 部门级别下拉
        /// </summary>
        public async Task<List<DepartmentLevelDropDto>> GetDepartmentLevelDrop()
        {
            return await _db.Queryable<DepartmentLevelEntity>()
                            .With(SqlWith.NoLock)
                            .OrderBy(deptlevel => deptlevel.SortOrder)
                            .Select(deptlevel => new DepartmentLevelDropDto
                            {
                                DepartmentLevelId = deptlevel.DepartmentLevelId,
                                DepartmentLevelName = _lang.Locale == "zh-CN"
                                                      ? deptlevel.DepartmentLevelNameCn
                                                      : deptlevel.DepartmentLevelNameEn
                            }).ToListAsync();
        }

        /// <summary>
        /// 新增部门信息
        /// </summary>
        public async Task<int> InsertDepartmentInfo(DepartmentInfoEntity entity)
        {
            return await _db.Insertable(entity).ExecuteCommandAsync();
        }

        /// <summary>
        /// 在部门保存事务内替换职能
        /// </summary>
        public async Task ReplaceDepartmentFunctions(long departmentId, List<string> functions, long createdBy, DateTime createdDate)
        {
            await _db.Deleteable<DepartmentFunctionEntity>()
                .Where(link => link.DepartmentId == departmentId).ExecuteCommandAsync();
            if (functions.Count == 0) return;

            var links = functions.Select(code => new DepartmentFunctionEntity
            {
                DepartmentId = departmentId,
                FunctionCode = code,
                CreatedBy = createdBy,
                CreatedDate = createdDate
            }).ToList();
            await _db.Insertable(links).ExecuteCommandAsync();
        }

        /// <summary>
        /// 查询所有用户信息
        /// </summary>
        public async Task<List<UserInfoEntity>> GetUserInfoList()
        {
            return await _db.Queryable<UserInfoEntity>()
                            .With(SqlWith.NoLock)
                            .ToListAsync();
        }

        /// <summary>
        /// 查询所有部门信息
        /// </summary>
        public async Task<List<DepartmentInfoEntity>> GetDepartmentInfoList()
        {
            return await _db.Queryable<DepartmentInfoEntity>()
                            .With(SqlWith.NoLock)
                            .ToListAsync();
        }

        /// <summary>
        /// 删除部门信息
        /// </summary>
        public async Task<int> DeleteDepartmentInfo(long deptId)
        {
            return await _db.Deleteable<DepartmentInfoEntity>()
                            .Where(dept => dept.DepartmentId == deptId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 修改部门信息
        /// </summary>
        public async Task<int> UpdateDepartmentInfo(DepartmentInfoEntity entity)
        {
            return await _db.Updateable(entity)
                            .IgnoreColumns(dept => new
                            {
                                dept.DepartmentId,
                                dept.DepartmentCode,
                                dept.CreatedBy,
                                dept.CreatedDate,
                            }).Where(dept => dept.DepartmentId == entity.DepartmentId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 查询部门实体
        /// </summary>
        public async Task<DepartmentInfoDto> GetDepartmentInfoEntity(long deptId)
        {
            var entity = await _db.Queryable<DepartmentInfoEntity>()
                                  .With(SqlWith.NoLock)
                                  .Where(dept => dept.DepartmentId == deptId)
                                  .FirstAsync();
            var dto = entity.Adapt<DepartmentInfoDto>();
            if (dto != null) await FillDepartmentFunctions([dto]);
            return dto!;
        }

        /// <summary>
        /// 批量加载部门职能
        /// </summary>
        private async Task FillDepartmentFunctions(List<DepartmentInfoDto> departments)
        {
            if (departments.Count == 0) return;
            var departmentIds = departments.Select(dept => dept.DepartmentId).ToList();
            var links = await _db.Queryable<DepartmentFunctionEntity>()
                .InnerJoin<DictionaryInfoEntity>((link, dic) => dic.DicType == "Functions" && link.FunctionCode == dic.DicCode)
                .Where((link, dic) => departmentIds.Contains(link.DepartmentId))
                .OrderBy((link, dic) => dic.SortOrder)
                .OrderBy((link, dic) => link.FunctionCode)
                .Select((link, dic) => new
                {
                    link.DepartmentId,
                    link.FunctionCode,
                    FunctionName = _lang.Locale == "zh-CN" ? dic.DicNameCn : dic.DicNameEn
                }).ToListAsync();
            var byDepartment = links.ToLookup(link => link.DepartmentId);
            foreach (var department in departments)
            {
                department.DepartmentFunctions = byDepartment[department.DepartmentId]
                    .Select(link => link.FunctionCode).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                department.DepartmentFunctionsName = string.Join(" / ", byDepartment[department.DepartmentId]
                    .Select(link => link.FunctionName));
            }
        }

        /// <summary>
        /// 查询部门树
        /// </summary>
        public async Task<List<DepartmentInfoDto>> GetDepartmentInfoTree(GetDepartmentTree getTree)
        {
            var query = _db.Queryable<DepartmentInfoEntity>().With(SqlWith.NoLock);

            if (!string.IsNullOrEmpty(getTree.DepartmentCode))
                query = query.Where(dept => dept.DepartmentCode.Contains(getTree.DepartmentCode));

            if (!string.IsNullOrEmpty(getTree.DepartmentName))
                query = query.Where(dept => dept.DepartmentNameCn.Contains(getTree.DepartmentName)
                                         || dept.DepartmentNameEn.Contains(getTree.DepartmentName));

            var matchedNodes = await query.Select(dept => new DepartmentInfoEntity
            {
                DepartmentId = dept.DepartmentId,
                ParentId = dept.ParentId
            }).ToListAsync();

            if (!matchedNodes.Any()) return new List<DepartmentInfoDto>();

            // 一次性查询所有部门的 Id 和 ParentId，用于向上追溯
            var allNodes = await _db.Queryable<DepartmentInfoEntity>()
                                    .With(SqlWith.NoLock)
                                    .Select(dept => new DepartmentInfoEntity
                                    {
                                        DepartmentId = dept.DepartmentId,
                                        ParentId = dept.ParentId
                                    }).ToListAsync();

            var nodeMap = allNodes.ToDictionary(dept => dept.DepartmentId);

            // 向上追溯所有祖先节点
            var allDeptIds = matchedNodes.Select(dept => dept.DepartmentId).ToHashSet();

            foreach (var node in matchedNodes)
            {
                long parentId = node.ParentId ?? 0;
                while (parentId != 0 && nodeMap.TryGetValue(parentId, out var parent))
                {
                    if (!allDeptIds.Add(parentId))
                    {
                        break;
                    }
                    parentId = parent.ParentId ?? 0;
                }
            }

            // 查询最终部门列表
            var deptList = await _db.Queryable<DepartmentInfoEntity>()
                                    .With(SqlWith.NoLock)
                                    .LeftJoin<DepartmentLevelEntity>((dept, level) => dept.DepartmentLevelId == level.DepartmentLevelId)
                                    .Where((dept, level) => allDeptIds.Contains(dept.DepartmentId))
                                    .OrderBy(dept => dept.SortOrder)
                                    .Select((dept, level) => new DepartmentInfoDto
                                    {
                                        DepartmentId = dept.DepartmentId,
                                        DepartmentCode = dept.DepartmentCode,
                                        DepartmentNameCn = dept.DepartmentNameCn,
                                        DepartmentNameEn = dept.DepartmentNameEn,
                                        ParentId = dept.ParentId,
                                        Site = dept.Site,
                                        DepartmentLevelId = dept.DepartmentLevelId,
                                        DepartmentLevelName = _lang.Locale == "zh-CN"
                                                              ? level.DepartmentLevelNameCn
                                                              : level.DepartmentLevelNameEn,
                                        Description = dept.Description,
                                        SortOrder = dept.SortOrder,
                                        Landline = dept.Landline,
                                        Email = dept.Email,
                                        Address = dept.Address,
                                    }).ToListAsync();

            await FillDepartmentFunctions(deptList);
            var deptDict = deptList.GroupBy(dept => dept.ParentId ?? 0).ToDictionary(g => g.Key, g => g.OrderBy(d => d.SortOrder).ToList());

            List<DepartmentInfoDto> BuildTree(long parentId = 0)
            {
                if (!deptDict.TryGetValue(parentId, out var children)) return new List<DepartmentInfoDto>();

                foreach (var child in children)
                {
                    child.DepartmentChildList = BuildTree(child.DepartmentId);
                }
                return children;
            }

            return BuildTree();
        }
    }
}
