using SqlSugar;
using SystemAdmin.Model.HR.Reports.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;

namespace SystemAdmin.Repository.HR.Reports;

public class StructureRepository(SqlSugarScope db)
{
    /// <summary>
    /// 查询全部部门（含层级关系）
    /// </summary>
    public async Task<List<DepartmentInfoEntity>> GetDepartments()
    {
        return await db.Queryable<DepartmentInfoEntity>()
                       .With(SqlWith.NoLock)
                       .OrderBy(dept => dept.SortOrder)
                       .OrderBy(dept => dept.DepartmentCode)
                       .Select(dept => new DepartmentInfoEntity
                       {
                           DepartmentId = dept.DepartmentId,
                           ParentId = dept.ParentId,
                           DepartmentNameCn = dept.DepartmentNameCn,
                           DepartmentNameEn = dept.DepartmentNameEn,
                           Site = dept.Site,
                           SortOrder = dept.SortOrder
                       })
                       .ToListAsync();
    }

    /// <summary>
    /// 查询全部职级
    /// </summary>
    public async Task<List<PositionInfoEntity>> GetPositions()
    {
        return await db.Queryable<PositionInfoEntity>()
                       .With(SqlWith.NoLock)
                       .OrderBy(position => position.SortOrder)
                       .Select(position => new PositionInfoEntity
                       {
                           PositionId = position.PositionId,
                           PositionNo = position.PositionNo,
                           PositionNameCn = position.PositionNameCn,
                           PositionNameEn = position.PositionNameEn,
                           SortOrder = position.SortOrder
                       })
                       .ToListAsync();
    }

    /// <summary>
    /// 查询厂区字典
    /// </summary>
    public async Task<List<DictionaryInfoEntity>> GetSiteDictionary()
    {
        return await db.Queryable<DictionaryInfoEntity>()
                       .With(SqlWith.NoLock)
                       .Where(dic => dic.DicType == "Sites")
                       .OrderBy(dic => dic.SortOrder)
                       .Select(dic => new DictionaryInfoEntity
                       {
                           DicCode = dic.DicCode,
                           DicNameCn = dic.DicNameCn,
                           DicNameEn = dic.DicNameEn,
                           SortOrder = dic.SortOrder
                       })
                       .ToListAsync();
    }

    /// <summary>
    /// 按筛选条件查询人员结构统计所需的人员明细
    /// </summary>
    public async Task<List<StructureUserDto>> GetUsers(string? site, int? isEmployed, long[]? departmentIds)
    {
        if (departmentIds is { Length: 0 })
            return [];

        var query = db.Queryable<UserInfoEntity>()
                      .With(SqlWith.NoLock)
                      .InnerJoin<DepartmentInfoEntity>((user, dept) => user.DepartmentId == dept.DepartmentId)
                      .LeftJoin<PositionInfoEntity>((user, dept, position) => user.PositionId == position.PositionId)
                      .LeftJoin<UserLaborEntity>((user, dept, position, labor) => user.LaborId == labor.LaborId)
                      .LeftJoin<NationalityInfoEntity>((user, dept, position, labor, nation) => user.NationalityId == nation.NationalityId);

        if (!string.IsNullOrWhiteSpace(site))
        {
            query = query.Where((user, dept, position, labor, nation) =>
                dept.Site == site);
        }

        if (isEmployed.HasValue)
        {
            query = query.Where((user, dept, position, labor, nation) =>
                user.IsEmployed == isEmployed.Value);
        }

        if (departmentIds != null)
        {
            query = query.Where((user, dept, position, labor, nation) =>
                departmentIds.Contains(user.DepartmentId));
        }

        return await query.Select((user, dept, position, labor, nation) => new StructureUserDto
                       {
                           UserId = user.UserId,
                           UserNo = user.UserNo,
                           UserNameCn = user.UserNameCn,
                           UserNameEn = user.UserNameEn,
                           DepartmentId = user.DepartmentId,
                           DepartmentNameCn = dept.DepartmentNameCn,
                           DepartmentNameEn = dept.DepartmentNameEn,
                           DepartmentSite = dept.Site,
                           PositionNo = position.PositionNo,
                           PositionNameCn = position.PositionNameCn,
                           PositionNameEn = position.PositionNameEn,
                           PositionSortOrder = position.SortOrder,
                           Gender = user.Gender,
                           HireDate = user.HireDate,
                           IsEmployed = user.IsEmployed,
                           IsPartTime = user.IsPartTime,
                           LaborNameCn = labor.LaborNameCn,
                           LaborNameEn = labor.LaborNameEn,
                           NationNameCn = nation.NationNameCn,
                           NationNameEn = nation.NationNameEn
                       })
                       .ToListAsync();
    }

    /// <summary>
    /// 查询指定人员的兼职记录
    /// </summary>
    public async Task<List<PartTimeAssignmentRowDto>> GetPartTimeAssignments(long[] userIds)
    {
        if (userIds.Length == 0)
            return [];

        return await db.Queryable<UserPartTimeEntity>()
                       .With(SqlWith.NoLock)
                       .Where(item => userIds.Contains(item.UserId))
                       .OrderBy(item => item.StartTime)
                       .Select(item => new PartTimeAssignmentRowDto
                       {
                           UserId = item.UserId,
                           PartTimeDeptId = item.PartTimeDeptId,
                           PartTimePositionId = item.PartTimePositionId,
                           StartTime = item.StartTime,
                           EndTime = item.EndTime
                       })
                       .ToListAsync();
    }
}
