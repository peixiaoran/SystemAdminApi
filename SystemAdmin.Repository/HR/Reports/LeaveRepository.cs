using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.Model.FormBusiness.Forms.LeaveCancell.Entity;
using SystemAdmin.Model.FormBusiness.Forms.LeaveRequest.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.HR.BasicInfo.Entity;
using SystemAdmin.Model.HR.Reports.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;

namespace SystemAdmin.Repository.HR.Reports;

public class LeaveRepository(SqlSugarScope db)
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
    /// 查询假别字典
    /// </summary>
    public async Task<List<DictionaryInfoEntity>> GetLeaveTypes()
    {
        return await db.Queryable<DictionaryInfoEntity>()
                       .With(SqlWith.NoLock)
                       .Where(dic => dic.DicType == "LeaveType")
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
    /// 查询请假单出现过的年度
    /// </summary>
    public async Task<List<int>> GetLeaveYears()
    {
        var dates = await db.Queryable<LeaveRequestEntity>()
                            .With(SqlWith.NoLock)
                            .Where(leave => leave.StartDateTime != null)
                            .Select(leave => leave.StartDateTime)
                            .ToListAsync();
        return dates.Where(date => date.HasValue)
                    .Select(date => date!.Value.Year)
                    .Distinct()
                    .ToList();
    }

    /// <summary>
    /// 查询假期余额出现过的年度
    /// </summary>
    public async Task<List<int>> GetBalanceYears()
    {
        return await db.Queryable<LeaveBalanceEntity>()
                       .With(SqlWith.NoLock)
                       .GroupBy(balance => balance.Year)
                       .Select(balance => balance.Year)
                       .ToListAsync();
    }

    /// <summary>
    /// 按筛选条件查询年度范围内的请假单
    /// </summary>
    public async Task<List<LeaveRequestRowDto>> GetLeaveRequests(string? site, long[]? departmentIds, int year)
    {
        if (departmentIds is { Length: 0 })
            return [];

        var yearStart = new DateTime(year, 1, 1);
        var nextYearStart = yearStart.AddYears(1);
        var startDate = DateOnly.FromDateTime(yearStart);
        var nextStartDate = DateOnly.FromDateTime(nextYearStart);
        var query = db.Queryable<LeaveRequestEntity>()
                      .With(SqlWith.NoLock)
                      .InnerJoin<FormInstanceEntity>((leave, instance) => leave.FormId == instance.FormId)
                      .InnerJoin<UserInfoEntity>((leave, instance, user) => instance.ApplicantUserId == user.UserId)
                      .InnerJoin<DepartmentInfoEntity>((leave, instance, user, dept) => user.DepartmentId == dept.DepartmentId)
                      .Where((leave, instance, user, dept) =>
                          (leave.StartDateTime != null
                           && leave.EndDateTime != null
                           && leave.StartDateTime < nextYearStart
                           && leave.EndDateTime >= yearStart)
                          || (leave.StartDateTime != null
                              && leave.EndDateTime == null
                              && leave.StartDateTime >= yearStart
                              && leave.StartDateTime < nextYearStart)
                          || (leave.StartDateTime == null
                              && instance.ApplicantDate >= startDate
                              && instance.ApplicantDate < nextStartDate));

        if (!string.IsNullOrWhiteSpace(site))
        {
            query = query.Where((leave, instance, user, dept) =>
                dept.Site == site);
        }

        if (departmentIds != null)
        {
            query = query.Where((leave, instance, user, dept) =>
                departmentIds.Contains(user.DepartmentId));
        }

        return await query.Select((leave, instance, user, dept) => new LeaveRequestRowDto
                       {
                           FormId = leave.FormId,
                           FormStatus = instance.FormStatus,
                           ApplicantUserId = instance.ApplicantUserId,
                           DepartmentId = user.DepartmentId,
                           LeaveType = leave.LeaveType,
                           StartDateTime = leave.StartDateTime,
                           EndDateTime = leave.EndDateTime,
                           LeaveHours = leave.LeaveHours
                       })
                       .ToListAsync();
    }

    /// <summary>
    /// 查询指定年度内已批准的销假单
    /// </summary>
    public async Task<List<LeaveCancellationRowDto>> GetApprovedCancellations(int year)
    {
        var yearStart = new DateTime(year, 1, 1);
        var nextYearStart = yearStart.AddYears(1);
        return await db.Queryable<LeaveCancellEntity>()
                       .With(SqlWith.NoLock)
                       .InnerJoin<FormInstanceEntity>((cancell, instance) => cancell.FormId == instance.FormId)
                       .Where((cancell, instance) =>
                           instance.FormStatus == FormStatus.Approved.ToEnumString()
                           && cancell.StartDateTime != null
                           && cancell.EndDateTime != null
                           && cancell.StartDateTime < nextYearStart
                           && cancell.EndDateTime >= yearStart)
                       .Select((cancell, instance) => new LeaveCancellationRowDto
                       {
                           LeaveRequestId = cancell.LeaveRequestId,
                           StartDateTime = cancell.StartDateTime,
                           EndDateTime = cancell.EndDateTime
                       })
                       .ToListAsync();
    }

    /// <summary>
    /// 按筛选条件查询指定年度的假期余额明细
    /// </summary>
    public async Task<List<LeaveBalanceRowDto>> GetBalances(string? site, long[]? departmentIds, int year)
    {
        if (departmentIds is { Length: 0 })
            return [];

        var query = db.Queryable<LeaveBalanceEntity>()
                      .With(SqlWith.NoLock)
                      .InnerJoin<UserInfoEntity>((balance, user) => balance.UserId == user.UserId)
                      .LeftJoin<DepartmentInfoEntity>((balance, user, dept) => user.DepartmentId == dept.DepartmentId)
                      .Where((balance, user, dept) => balance.Year == year);

        if (!string.IsNullOrWhiteSpace(site))
        {
            query = query.Where((balance, user, dept) =>
                dept.Site == site);
        }

        if (departmentIds != null)
        {
            query = query.Where((balance, user, dept) =>
                departmentIds.Contains(user.DepartmentId));
        }

        return await query.Select((balance, user, dept) => new LeaveBalanceRowDto
                       {
                           UserId = balance.UserId,
                           DepartmentId = user.DepartmentId,
                           DepartmentNameCn = dept.DepartmentNameCn,
                           DepartmentNameEn = dept.DepartmentNameEn,
                           LeaveType = balance.LeaveType,
                           RenderHours = balance.RenderHours,
                           RemainingHours = balance.RemainingHours
                       })
                       .ToListAsync();
    }
}
