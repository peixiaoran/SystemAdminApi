using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.HR.BasicInfo.Dto;
using SystemAdmin.Model.HR.BasicInfo.Entity;
using SystemAdmin.Model.HR.BasicInfo.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;

namespace SystemAdmin.Repository.HR.BasicInfo;

public class LeaveBalanceRepository(SqlSugarScope db, Language language)
{
    public async Task<int> Insert(LeaveBalanceEntity entity)
    {
        return await db.Insertable(entity)
                       .ExecuteCommandAsync();
    }

    public async Task<int> Update(LeaveBalanceEntity entity)
    {
        return await db.Updateable(entity)
                       .UpdateColumns(balance => new
                       {
                           balance.RenderHours,
                           balance.RemainingHours,
                           balance.ModifiedBy,
                           balance.ModifiedDate
                       })
                       .WhereColumns(balance => new
                       {
                           balance.UserId,
                           balance.Year,
                           balance.LeaveType
                       })
                       .ExecuteCommandAsync();
    }

    public async Task<int> Delete(LeaveBalanceEntity entity)
    {
        return await db.Deleteable<LeaveBalanceEntity>()
                       .Where(balance => balance.UserId == entity.UserId
                                         && balance.Year == entity.Year
                                         && balance.LeaveType == entity.LeaveType)
                       .ExecuteCommandAsync();
    }

    public async Task<List<LeaveEmployeeDto>> GetEmployedByNumbers(string[] numbers)
    {
        return await db.Queryable<UserInfoEntity>()
                       .With("WITH(HOLDLOCK)")
                       .Where(user => user.IsEmployed == 1 && numbers.Contains(user.UserNo))
                       .Select(user => new LeaveEmployeeDto
                       {
                           UserId = user.UserId,
                           UserNo = user.UserNo
                       })
                       .ToListAsync();
    }

    public async Task<List<LeaveBalanceEntity>> GetExistingForImport(long[] ids, int[] years)
    {
        return await db.Queryable<LeaveBalanceEntity>()
                       .With("WITH(UPDLOCK, HOLDLOCK)")
                       .Where(balance => ids.Contains(balance.UserId) && years.Contains(balance.Year))
                       .Select(balance => new LeaveBalanceEntity
                       {
                           UserId = balance.UserId,
                           Year = balance.Year,
                           LeaveType = balance.LeaveType,
                           RenderHours = balance.RenderHours,
                           RemainingHours = balance.RemainingHours
                       })
                       .ToListAsync();
    }

    public async Task InsertBatch(List<LeaveBalanceEntity> entities)
    {
        await db.Insertable(entities)
                .PageSize(200)
                .ExecuteCommandAsync();
    }

    private ISugarQueryable<LeaveBalanceEntity, UserInfoEntity, DepartmentInfoEntity> BuildQuery(GetLeaveBalancePage filter)
    {
        var userNo = filter.UserNo?.Trim();
        var userName = filter.UserName?.Trim();
        var query = db.Queryable<LeaveBalanceEntity>()
                      .InnerJoin<UserInfoEntity>((balance, user) => balance.UserId == user.UserId)
                      .LeftJoin<DepartmentInfoEntity>((balance, user, dept) => user.DepartmentId == dept.DepartmentId)
                      .WhereIF(filter.Year.HasValue, balance => balance.Year == filter.Year)
                      .WhereIF(!string.IsNullOrEmpty(filter.LeaveType), balance => balance.LeaveType == filter.LeaveType);

        if (!string.IsNullOrEmpty(userNo))
            query = query.Where((balance, user) => user.UserNo.Contains(userNo));

        if (!string.IsNullOrEmpty(userName))
        {
            query = query.Where((balance, user) => user.UserNameCn.Contains(userName)
                                                   || user.UserNameEn.Contains(userName));
        }

        return query;
    }

    public async Task<List<LeaveBalanceExportDto>> GetExportRows(GetLeaveBalancePage filter)
    {
        return await BuildQuery(filter).OrderByDescending(balance => balance.Year)
                                       .OrderBy((balance, user) => new { user.UserNo, balance.LeaveType })
                                       .Select((balance, user, dept) => new LeaveBalanceExportDto
                                       {
                                           Year = balance.Year,
                                           UserNo = user.UserNo,
                                           UserName = language.IsChinese ? user.UserNameCn : user.UserNameEn,
                                           DepartmentName = language.IsChinese ? dept.DepartmentNameCn : dept.DepartmentNameEn,
                                           LeaveType = balance.LeaveType,
                                           RenderHours = balance.RenderHours,
                                           RemainingHours = balance.RemainingHours
                                       })
                                       .ToListAsync();
    }

    public async Task<ResultPaged<LeaveBalancePageDto>> GetPage(GetLeaveBalancePage filter)
    {
        var query = BuildQuery(filter);
        // 先按人员和年度分页，假别筛选只影响入选的人员年度。
        RefAsync<int> total = 0;
        var rows = await query.GroupBy((balance, user, dept) => new
                              {
                                  balance.UserId,
                                  balance.Year,
                                  user.UserNo,
                                  user.UserNameCn,
                                  user.UserNameEn,
                                  dept.DepartmentNameCn,
                                  dept.DepartmentNameEn
                              })
                              .OrderByDescending(balance => balance.Year)
                              .OrderBy((balance, user) => new { user.UserNo, balance.UserId })
                              .Select((balance, user, dept) => new LeaveBalancePageDto
                              {
                                  UserId = balance.UserId,
                                  UserNo = user.UserNo,
                                  UserName = language.IsChinese ? user.UserNameCn : user.UserNameEn,
                                  DepartmentName = language.IsChinese ? dept.DepartmentNameCn : dept.DepartmentNameEn,
                                  Year = balance.Year
                              })
                              .ToPageListAsync(Math.Max(1, filter.PageIndex), Math.Clamp(filter.PageSize, 1, 100), total);

        if (rows.Count == 0)
            return ResultPaged<LeaveBalancePageDto>.Ok(rows, total);

        // 一次取回当前页各假别，避免按假别筛选后编辑时缺少另一类额度。
        var userIds = rows.Select(row => row.UserId).Distinct().ToArray();
        var years = rows.Select(row => row.Year).Distinct().ToArray();
        var details = await db.Queryable<LeaveBalanceEntity>()
                              .Where(balance => userIds.Contains(balance.UserId) && years.Contains(balance.Year))
                              .GroupBy(balance => new { balance.UserId, balance.Year, balance.LeaveType })
                              .Select(balance => new
                              {
                                  balance.UserId,
                                  balance.Year,
                                  balance.LeaveType,
                                  RenderHours = SqlFunc.AggregateMax(balance.RenderHours),
                                  RemainingHours = SqlFunc.AggregateMax(balance.RemainingHours),
                                  RecordCount = SqlFunc.AggregateCount(balance.UserId)
                              })
                              .ToListAsync();

        var lookup = details.ToLookup(detail => (detail.UserId, detail.Year));
        foreach (var row in rows)
        {
            var items = lookup[(row.UserId, row.Year)];
            row.Balances = items.Select(detail => new LeaveBalanceDetailDto
                                {
                                    LeaveType = detail.LeaveType,
                                    RenderHours = detail.RenderHours,
                                    RemainingHours = detail.RemainingHours,
                                    RecordCount = detail.RecordCount
                                })
                                .ToList();
        }

        return ResultPaged<LeaveBalancePageDto>.Ok(rows, total);
    }

    public async Task<List<LeaveEmployeeDto>> SearchEmployees(string keyword)
    {
        return await db.Queryable<UserInfoEntity>()
                       .LeftJoin<DepartmentInfoEntity>((user, dept) => user.DepartmentId == dept.DepartmentId)
                       .Where(user => user.IsEmployed == 1)
                       .Where(user => user.UserNo.Contains(keyword)
                                      || user.UserNameCn.Contains(keyword)
                                      || user.UserNameEn.Contains(keyword))
                       .OrderBy(user => user.UserNo)
                       .Take(30)
                       .Select((user, dept) => new LeaveEmployeeDto
                       {
                           UserId = user.UserId,
                           UserNo = user.UserNo,
                           UserName = language.IsChinese ? user.UserNameCn : user.UserNameEn,
                           DepartmentName = language.IsChinese ? dept.DepartmentNameCn : dept.DepartmentNameEn
                       })
                       .ToListAsync();
    }

    public async Task<bool> IsEmployed(long userId)
    {
        return await db.Queryable<UserInfoEntity>()
                       .Where(user => user.UserId == userId && user.IsEmployed == 1)
                       .AnyAsync();
    }

    // 在写事务内锁定目标组合，包含尚未建立额度的情况。
    public async Task<List<LeaveBalanceEntity>> GetForUpdate(long userId, int year, string type)
    {
        return await db.Queryable<LeaveBalanceEntity>()
                       .With("WITH(UPDLOCK, HOLDLOCK)")
                       .Where(balance => balance.UserId == userId
                                         && balance.Year == year
                                         && balance.LeaveType == type)
                       .Take(2)
                       .ToListAsync();
    }
}
