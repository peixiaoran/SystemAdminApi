using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.Forms.LeaveCancell.Entity;
using SystemAdmin.Model.FormBusiness.Forms.LeaveRequest.Entity;
using SystemAdmin.Model.FormBusiness.Forms.OverseasTripApp.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.HR.FormQuery.Dto;
using SystemAdmin.Model.HR.FormQuery.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;

namespace SystemAdmin.Repository.HR.FormQuery;

public class FormQueryRepository(SqlSugarScope db, Language language)
{
    private const string LeaveViewPath = "formbusiness/forms/leaverequest/leaverequest_v";
    private const string LeaveCancelViewPath = "formbusiness/forms/leavecancell/leavecancell_v";
    private const string TripViewPath = "formbusiness/forms/overseastripapp/overseastripapp_v";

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
    /// 查询指定类型的字典项
    /// </summary>
    public async Task<List<DictionaryInfoEntity>> GetDictionaries(string dicType)
    {
        return await db.Queryable<DictionaryInfoEntity>()
                       .With(SqlWith.NoLock)
                       .Where(dic => dic.DicType == dicType)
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
    /// 分页查询请假明细
    /// </summary>
    public async Task<ResultPaged<LeaveQueryDto>> GetLeaveQueryPage(GetLeaveQueryPage filter, long[]? departmentIds)
    {
        if (departmentIds is { Length: 0 })
            return ResultPaged<LeaveQueryDto>.Ok([], 0);

        RefAsync<int> total = 0;
        var rows = await BuildLeaveQuery(filter, departmentIds)
                         .ToPageListAsync(Math.Max(1, filter.PageIndex), Math.Clamp(filter.PageSize, 1, 100), total);
        return ResultPaged<LeaveQueryDto>.Ok(rows, total);
    }

    /// <summary>
    /// 查询导出的请假明细
    /// </summary>
    public async Task<List<LeaveQueryDto>> GetLeaveQueryExcelRows(GetLeaveQueryPage filter, long[]? departmentIds)
    {
        if (departmentIds is { Length: 0 })
            return [];

        return await BuildLeaveQuery(filter, departmentIds).ToListAsync();
    }

    /// <summary>
    /// 分页查询销假明细
    /// </summary>
    public async Task<ResultPaged<LeaveCancelQueryDto>> GetLeaveCancelQueryPage(GetLeaveCancelQueryPage filter, long[]? departmentIds)
    {
        if (departmentIds is { Length: 0 })
            return ResultPaged<LeaveCancelQueryDto>.Ok([], 0);

        RefAsync<int> total = 0;
        var rows = await BuildLeaveCancelQuery(filter, departmentIds)
                         .ToPageListAsync(Math.Max(1, filter.PageIndex), Math.Clamp(filter.PageSize, 1, 100), total);
        return ResultPaged<LeaveCancelQueryDto>.Ok(rows, total);
    }

    /// <summary>
    /// 查询导出的销假明细
    /// </summary>
    public async Task<List<LeaveCancelQueryDto>> GetLeaveCancelQueryExcelRows(GetLeaveCancelQueryPage filter, long[]? departmentIds)
    {
        if (departmentIds is { Length: 0 })
            return [];

        return await BuildLeaveCancelQuery(filter, departmentIds).ToListAsync();
    }

    /// <summary>
    /// 分页查询出差明细
    /// </summary>
    public async Task<ResultPaged<TripQueryDto>> GetTripQueryPage(GetTripQueryPage filter, long[]? departmentIds)
    {
        if (departmentIds is { Length: 0 })
            return ResultPaged<TripQueryDto>.Ok([], 0);

        RefAsync<int> total = 0;
        var rows = await BuildTripQuery(filter, departmentIds)
                         .ToPageListAsync(Math.Max(1, filter.PageIndex), Math.Clamp(filter.PageSize, 1, 100), total);
        return ResultPaged<TripQueryDto>.Ok(rows, total);
    }

    /// <summary>
    /// 查询导出的出差明细
    /// </summary>
    public async Task<List<TripQueryDto>> GetTripQueryExcelRows(GetTripQueryPage filter, long[]? departmentIds)
    {
        if (departmentIds is { Length: 0 })
            return [];

        return await BuildTripQuery(filter, departmentIds).ToListAsync();
    }

    /// <summary>
    /// 组装请假明细查询（分页与导出共用）
    /// </summary>
    private ISugarQueryable<LeaveQueryDto> BuildLeaveQuery(GetLeaveQueryPage filter, long[]? departmentIds)
    {
        var formNo = filter.FormNo?.Trim();
        var applicant = filter.Applicant?.Trim();
        var leaveType = filter.LeaveType?.Trim();
        var formStatus = filter.FormStatus?.Trim();

        var query = db.Queryable<LeaveRequestEntity>()
                      .With(SqlWith.NoLock)
                      .InnerJoin<FormInstanceEntity>((leave, instance) => leave.FormId == instance.FormId)
                      .InnerJoin<FormTypeEntity>((leave, instance, formtype) => instance.FormTypeId == formtype.FormTypeId && formtype.ViewPath == LeaveViewPath)
                      .InnerJoin<UserInfoEntity>((leave, instance, formtype, user) => instance.ApplicantUserId == user.UserId)
                      .LeftJoin<DepartmentInfoEntity>((leave, instance, formtype, user, dept) => user.DepartmentId == dept.DepartmentId)
                      .InnerJoin<DictionaryInfoEntity>((leave, instance, formtype, user, dept, statusDic) => statusDic.DicType == "FormStatus" && instance.FormStatus == statusDic.DicCode)
                      .LeftJoin<DictionaryInfoEntity>((leave, instance, formtype, user, dept, statusDic, leaveDic) => leaveDic.DicType == "LeaveType" && leave.LeaveType == leaveDic.DicCode);

        if (!string.IsNullOrEmpty(formNo))
        {
            query = query.Where((leave, instance, formtype, user, dept, statusDic, leaveDic) =>
                instance.FormNo.Contains(formNo));
        }

        if (!string.IsNullOrEmpty(applicant))
        {
            query = query.Where((leave, instance, formtype, user, dept, statusDic, leaveDic) =>
                user.UserNo.Contains(applicant)
                || user.UserNameCn.Contains(applicant)
                || user.UserNameEn.Contains(applicant));
        }

        if (departmentIds != null)
        {
            query = query.Where((leave, instance, formtype, user, dept, statusDic, leaveDic) =>
                departmentIds.Contains(user.DepartmentId));
        }

        if (!string.IsNullOrEmpty(leaveType))
        {
            query = query.Where((leave, instance, formtype, user, dept, statusDic, leaveDic) =>
                leave.LeaveType == leaveType);
        }

        if (!string.IsNullOrEmpty(formStatus))
        {
            query = query.Where((leave, instance, formtype, user, dept, statusDic, leaveDic) =>
                instance.FormStatus == formStatus);
        }

        if (filter.StartDate.HasValue)
        {
            query = query.Where((leave, instance, formtype, user, dept, statusDic, leaveDic) =>
                instance.ApplicantDate >= filter.StartDate.Value);
        }

        if (filter.EndDate.HasValue)
        {
            query = query.Where((leave, instance, formtype, user, dept, statusDic, leaveDic) =>
                instance.ApplicantDate <= filter.EndDate.Value);
        }

        return query.OrderBy((leave, instance, formtype, user, dept, statusDic, leaveDic) => instance.ApplicantDate, OrderByType.Desc)
                    .OrderBy((leave, instance, formtype, user, dept, statusDic, leaveDic) => instance.FormId, OrderByType.Desc)
                    .Select((leave, instance, formtype, user, dept, statusDic, leaveDic) => new LeaveQueryDto
                    {
                        FormId = instance.FormId,
                        FormTypeId = instance.FormTypeId,
                        FormNo = instance.FormNo,
                        ViewPath = formtype.ViewPath,
                        FormStatus = instance.FormStatus,
                        FormStatusName = language.IsChinese ? statusDic.DicNameCn : statusDic.DicNameEn,
                        ApplicantUserNo = user.UserNo,
                        ApplicantUserName = language.IsChinese ? user.UserNameCn : user.UserNameEn,
                        DepartmentName = language.IsChinese ? dept.DepartmentNameCn : dept.DepartmentNameEn,
                        LeaveType = leave.LeaveType,
                        LeaveTypeName = language.IsChinese ? leaveDic.DicNameCn : leaveDic.DicNameEn,
                        LeaveReason = leave.LeaveReason,
                        StartDateTime = leave.StartDateTime,
                        EndDateTime = leave.EndDateTime,
                        LeaveHours = leave.LeaveHours,
                        ApplicantDate = instance.ApplicantDate
                    });
    }

    /// <summary>
    /// 组装销假明细查询（分页与导出共用）
    /// </summary>
    private ISugarQueryable<LeaveCancelQueryDto> BuildLeaveCancelQuery(GetLeaveCancelQueryPage filter, long[]? departmentIds)
    {
        var formNo = filter.FormNo?.Trim();
        var leaveRequestNo = filter.LeaveRequestNo?.Trim();
        var applicant = filter.Applicant?.Trim();
        var formStatus = filter.FormStatus?.Trim();

        var query = db.Queryable<LeaveCancellEntity>()
                      .With(SqlWith.NoLock)
                      .InnerJoin<FormInstanceEntity>((cancell, instance) => cancell.FormId == instance.FormId)
                      .InnerJoin<FormTypeEntity>((cancell, instance, formtype) => instance.FormTypeId == formtype.FormTypeId && formtype.ViewPath == LeaveCancelViewPath)
                      .InnerJoin<UserInfoEntity>((cancell, instance, formtype, user) => instance.ApplicantUserId == user.UserId)
                      .LeftJoin<DepartmentInfoEntity>((cancell, instance, formtype, user, dept) => user.DepartmentId == dept.DepartmentId)
                      .InnerJoin<DictionaryInfoEntity>((cancell, instance, formtype, user, dept, statusDic) => statusDic.DicType == "FormStatus" && instance.FormStatus == statusDic.DicCode);

        if (!string.IsNullOrEmpty(formNo))
        {
            query = query.Where((cancell, instance, formtype, user, dept, statusDic) =>
                instance.FormNo.Contains(formNo));
        }

        if (!string.IsNullOrEmpty(leaveRequestNo))
        {
            query = query.Where((cancell, instance, formtype, user, dept, statusDic) =>
                cancell.LeaveRequestNo != null && cancell.LeaveRequestNo.Contains(leaveRequestNo));
        }

        if (!string.IsNullOrEmpty(applicant))
        {
            query = query.Where((cancell, instance, formtype, user, dept, statusDic) =>
                user.UserNo.Contains(applicant)
                || user.UserNameCn.Contains(applicant)
                || user.UserNameEn.Contains(applicant));
        }

        if (departmentIds != null)
        {
            query = query.Where((cancell, instance, formtype, user, dept, statusDic) =>
                departmentIds.Contains(user.DepartmentId));
        }

        if (!string.IsNullOrEmpty(formStatus))
        {
            query = query.Where((cancell, instance, formtype, user, dept, statusDic) =>
                instance.FormStatus == formStatus);
        }

        if (filter.StartDate.HasValue)
        {
            query = query.Where((cancell, instance, formtype, user, dept, statusDic) =>
                instance.ApplicantDate >= filter.StartDate.Value);
        }

        if (filter.EndDate.HasValue)
        {
            query = query.Where((cancell, instance, formtype, user, dept, statusDic) =>
                instance.ApplicantDate <= filter.EndDate.Value);
        }

        return query.OrderBy((cancell, instance, formtype, user, dept, statusDic) => instance.ApplicantDate, OrderByType.Desc)
                    .OrderBy((cancell, instance, formtype, user, dept, statusDic) => instance.FormId, OrderByType.Desc)
                    .Select((cancell, instance, formtype, user, dept, statusDic) => new LeaveCancelQueryDto
                    {
                        FormId = instance.FormId,
                        FormTypeId = instance.FormTypeId,
                        FormNo = instance.FormNo,
                        ViewPath = formtype.ViewPath,
                        FormStatus = instance.FormStatus,
                        FormStatusName = language.IsChinese ? statusDic.DicNameCn : statusDic.DicNameEn,
                        ApplicantUserNo = user.UserNo,
                        ApplicantUserName = language.IsChinese ? user.UserNameCn : user.UserNameEn,
                        DepartmentName = language.IsChinese ? dept.DepartmentNameCn : dept.DepartmentNameEn,
                        LeaveRequestNo = cancell.LeaveRequestNo,
                        StartDateTime = cancell.StartDateTime,
                        EndDateTime = cancell.EndDateTime,
                        CancellHours = cancell.CancellHours,
                        ApplicantDate = instance.ApplicantDate
                    });
    }

    /// <summary>
    /// 组装出差明细查询（分页与导出共用）
    /// </summary>
    private ISugarQueryable<TripQueryDto> BuildTripQuery(GetTripQueryPage filter, long[]? departmentIds)
    {
        var formNo = filter.FormNo?.Trim();
        var applicant = filter.Applicant?.Trim();
        var departureSite = filter.DepartureSite?.Trim();
        var destinationSite = filter.DestinationSite?.Trim();
        var formStatus = filter.FormStatus?.Trim();

        var query = db.Queryable<OverseasTripAppEntity>()
                      .With(SqlWith.NoLock)
                      .InnerJoin<FormInstanceEntity>((trip, instance) => trip.FormId == instance.FormId)
                      .InnerJoin<FormTypeEntity>((trip, instance, formtype) => instance.FormTypeId == formtype.FormTypeId && formtype.ViewPath == TripViewPath)
                      .InnerJoin<UserInfoEntity>((trip, instance, formtype, user) => instance.ApplicantUserId == user.UserId)
                      .LeftJoin<DepartmentInfoEntity>((trip, instance, formtype, user, dept) => user.DepartmentId == dept.DepartmentId)
                      .InnerJoin<DictionaryInfoEntity>((trip, instance, formtype, user, dept, statusDic) => statusDic.DicType == "FormStatus" && instance.FormStatus == statusDic.DicCode)
                      .LeftJoin<DictionaryInfoEntity>((trip, instance, formtype, user, dept, statusDic, departureDic) => departureDic.DicType == "Sites" && trip.DepartureSite == departureDic.DicCode)
                      .LeftJoin<DictionaryInfoEntity>((trip, instance, formtype, user, dept, statusDic, departureDic, destinationDic) => destinationDic.DicType == "Sites" && trip.DestinationSite == destinationDic.DicCode);

        if (!string.IsNullOrEmpty(formNo))
        {
            query = query.Where((trip, instance, formtype, user, dept, statusDic, departureDic, destinationDic) =>
                instance.FormNo.Contains(formNo));
        }

        if (!string.IsNullOrEmpty(applicant))
        {
            query = query.Where((trip, instance, formtype, user, dept, statusDic, departureDic, destinationDic) =>
                user.UserNo.Contains(applicant)
                || user.UserNameCn.Contains(applicant)
                || user.UserNameEn.Contains(applicant));
        }

        if (departmentIds != null)
        {
            query = query.Where((trip, instance, formtype, user, dept, statusDic, departureDic, destinationDic) =>
                departmentIds.Contains(user.DepartmentId));
        }

        if (!string.IsNullOrEmpty(departureSite))
        {
            query = query.Where((trip, instance, formtype, user, dept, statusDic, departureDic, destinationDic) =>
                trip.DepartureSite == departureSite);
        }

        if (!string.IsNullOrEmpty(destinationSite))
        {
            query = query.Where((trip, instance, formtype, user, dept, statusDic, departureDic, destinationDic) =>
                trip.DestinationSite == destinationSite);
        }

        if (!string.IsNullOrEmpty(formStatus))
        {
            query = query.Where((trip, instance, formtype, user, dept, statusDic, departureDic, destinationDic) =>
                instance.FormStatus == formStatus);
        }

        if (filter.StartDate.HasValue)
        {
            query = query.Where((trip, instance, formtype, user, dept, statusDic, departureDic, destinationDic) =>
                instance.ApplicantDate >= filter.StartDate.Value);
        }

        if (filter.EndDate.HasValue)
        {
            query = query.Where((trip, instance, formtype, user, dept, statusDic, departureDic, destinationDic) =>
                instance.ApplicantDate <= filter.EndDate.Value);
        }

        return query.OrderBy((trip, instance, formtype, user, dept, statusDic, departureDic, destinationDic) => instance.ApplicantDate, OrderByType.Desc)
                    .OrderBy((trip, instance, formtype, user, dept, statusDic, departureDic, destinationDic) => instance.FormId, OrderByType.Desc)
                    .Select((trip, instance, formtype, user, dept, statusDic, departureDic, destinationDic) => new TripQueryDto
                    {
                        FormId = instance.FormId,
                        FormTypeId = instance.FormTypeId,
                        FormNo = instance.FormNo,
                        ViewPath = formtype.ViewPath,
                        FormStatus = instance.FormStatus,
                        FormStatusName = language.IsChinese ? statusDic.DicNameCn : statusDic.DicNameEn,
                        ApplicantUserNo = user.UserNo,
                        ApplicantUserName = language.IsChinese ? user.UserNameCn : user.UserNameEn,
                        DepartmentName = language.IsChinese ? dept.DepartmentNameCn : dept.DepartmentNameEn,
                        DepartureSite = trip.DepartureSite,
                        DepartureSiteName = language.IsChinese ? departureDic.DicNameCn : departureDic.DicNameEn,
                        DestinationSite = trip.DestinationSite,
                        DestinationSiteName = language.IsChinese ? destinationDic.DicNameCn : destinationDic.DicNameEn,
                        TripReason = trip.TripReason,
                        StartDate = trip.StartDate,
                        EndDate = trip.EndDate,
                        Days = trip.Days,
                        ApplicantDate = instance.ApplicantDate
                    });
    }
}
