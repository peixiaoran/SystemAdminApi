using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.Forms.LeaveRequest.Dto;
using SystemAdmin.Model.FormBusiness.Forms.LeaveRequest.Entity;
using SystemAdmin.Model.FormBusiness.Forms.LeaveRequest.Queries;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.HR.BasicInfo.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using SystemAdmin.Repository.FormBusiness.Workflow;

namespace SystemAdmin.Repository.FormBusiness.Forms
{
    public class LeaveRequestRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;
        private readonly FormManager _formManager;

        public LeaveRequestRepository(SqlSugarScope db, Language lang, FormManager formManager)
        {
            _db = db;
            _lang = lang;
            _formManager = formManager;
        }

        /// <summary>
        /// 请假类别下拉
        /// </summary>
        /// <returns></returns>
        public async Task<List<LeaveTypeDropDto>> GetLeaveTypeDrop()
        {
            return await _db.Queryable<DictionaryInfoEntity>()
                            .Where(dic => dic.DicType == "LeaveType")
                            .Select(dic => new LeaveTypeDropDto()
                            {
                                LeaveType = dic.DicCode,
                                LeaveTypeName = _lang.Locale == "zh-CN"
                                                ? dic.DicNameCn
                                                : dic.DicNameEn,
                            }).ToListAsync();
        }

        /// <summary>
        /// 部门树下拉
        /// </summary>
        /// <returns></returns>
        public async Task<List<DepartmentDropDto>> GetDepartmentDrop()
        {
            return await _db.Queryable<DepartmentInfoEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<DepartmentLevelEntity>((dept, deptlevel) => dept.DepartmentLevelId == deptlevel.DepartmentLevelId)
                            .OrderBy((dept, deptlevel) => dept.SortOrder)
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
        /// 查询可代理用户
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<AgentUserInfoDto>> GetUserInfoAgentView(GetAgentUserPage getPage)
        {
            var applyUserId = _db.Queryable<FormInstanceEntity>()
                                 .With(SqlWith.NoLock)
                                 .Where(instance => instance.FormId == long.Parse(getPage.FormId))
                                 .Select(instance => instance.ApplicantUserId)
                                 .First();

            RefAsync<int> totalCount = 0;
            var query = _db.Queryable<UserInfoEntity>()
                           .With(SqlWith.NoLock)
                           .InnerJoin<DepartmentInfoEntity>((user, dept) => user.DepartmentId == dept.DepartmentId)
                           .InnerJoin<PositionInfoEntity>((user, dept, position) => user.PositionId == position.PositionId)
                           .InnerJoin<UserLaborEntity>((user, dept, position, labor) => user.LaborId == labor.LaborId)
                           .InnerJoin<NationalityInfoEntity>((user, dept, position, labor, nation) => user.NationalityId == nation.NationalityId)
                           .Where((user, dept, position, labor, nation) => user.IsEmployed == 1 && user.IsFreeze == 0 && user.UserId != applyUserId);

            // 用户工号
            if (!string.IsNullOrEmpty(getPage.UserNo))
            {
                query = query.Where((user, dept, position, labor, nation) =>
                    user.UserNo.Contains(getPage.UserNo));
            }
            // 用户姓名
            if (!string.IsNullOrEmpty(getPage.UserName))
            {
                query = query.Where((user, dept, position, labor, nation) =>
                    user.UserNameCn.Contains(getPage.UserName) ||
                    user.UserNameEn.Contains(getPage.UserName));
            }

            // 排序：按姓名（中文取中文名，英文取英文名），同名再按工号保证分页稳定
            if (_lang.Locale == "zh-CN")
            {
                query = query.OrderBy((user, dept, position, labor, nation) => user.UserNameCn)
                             .OrderBy((user, dept, position, labor, nation) => user.UserNo);
            }
            else
            {
                query = query.OrderBy((user, dept, position, labor, nation) => user.UserNameEn)
                             .OrderBy((user, dept, position, labor, nation) => user.UserNo);
            }

            var page = await query.Select((user, dept, position, labor, nation) => new AgentUserInfoDto
            {
                UserId = user.UserId,
                UserNo = user.UserNo,
                UserName = _lang.Locale == "zh-CN"
                           ? user.UserNameCn
                           : user.UserNameEn,
                DepartmentName = _lang.Locale == "zh-CN"
                           ? dept.DepartmentNameCn
                           : dept.DepartmentNameEn
            }).ToPageListAsync(getPage.PageIndex, getPage.PageSize, totalCount);

            return ResultPaged<AgentUserInfoDto>.Ok(page, totalCount, "");
        }

        /// <summary>
        /// 检查申请人和代理人状态
        /// </summary>
        public async Task<bool> AreUsersAvailable(long applicantId, long agentId)
        {
            return await _db.Queryable<UserInfoEntity>()
                            .Where(user => (user.UserId == applicantId || user.UserId == agentId) &&
                                user.IsEmployed == 1 && user.IsFreeze == 0).CountAsync() == 2;
        }

        /// <summary>
        /// 查询假期基础余额
        /// </summary>
        public async Task<List<UserLeaveBalanceEntity>> GetApplicantLeaveBalances(long formId, List<int> yearList)
        {
            var balanceList = await _db.Queryable<UserLeaveBalanceEntity>()
                                       .With(SqlWith.NoLock)
                                       .InnerJoin<FormInstanceEntity>((balance, instance) => balance.UserId == instance.ApplicantUserId)
                                       .Where((balance, instance) => instance.FormId == formId)
                                       .WhereIF(yearList.Count > 0, (balance, instance) => yearList.Contains(balance.Year))
                                       .Select((balance, instance) => balance)
                                       .ToListAsync();
            return balanceList;
        }

        /// <summary>
        /// 查询表单申请人Id
        /// </summary>
        public async Task<long> GetApplicantUserId(long formId)
        {
            return await _db.Queryable<FormInstanceEntity>()
                            .With(SqlWith.NoLock)
                            .Where(instance => instance.FormId == formId)
                            .Select(instance => instance.ApplicantUserId)
                            .FirstAsync();
        }

        /// <summary>
        /// 查询申请人名下占用假期余额的请假单：审批中、已驳回（已批准的已直接扣减余额表），排除指定表单
        /// </summary>
        public async Task<List<LeaveRequestEntity>> GetApplicantPendingLeaves(long applicantUserId, long formId)
        {
            var list = await _db.Queryable<LeaveRequestEntity>()
                                .With(SqlWith.NoLock)
                                .InnerJoin<FormInstanceEntity>((leave, instance) => leave.FormId == instance.FormId)
                                .Where((leave, instance) => instance.ApplicantUserId == applicantUserId
                                                         && instance.FormId != formId
                                                         && (instance.FormStatus == FormStatus.UnderReview.ToEnumString()
                                                             || instance.FormStatus == FormStatus.Rejected.ToEnumString())
                                                         && leave.StartDateTime != null
                                                         && leave.EndDateTime != null
                                                         && leave.LeaveType != null)
                                .Select((leave, instance) => leave)
                                .ToListAsync();
            return list;
        }

        /// <summary>
        /// 查询与指定时间段重叠、且涉及指定用户（申请人或代理人任一角色）的审批中、已驳回请假单
        /// userIds 传 null 表示不限用户
        /// </summary>
        public async Task<List<LeaveTimeConflictDto>> GetOverlappingPendingLeaves(List<long?>? userIds, long? excludeFormId, DateTime startTime, DateTime endTime)
        {
            var list = await _db.Queryable<LeaveRequestEntity>()
                                .With(SqlWith.NoLock)
                                .InnerJoin<FormInstanceEntity>((leave, instance) => leave.FormId == instance.FormId)
                                .Where((leave, instance) => (instance.FormStatus == FormStatus.UnderReview.ToEnumString() || instance.FormStatus == FormStatus.Rejected.ToEnumString())
                                                         && leave.StartDateTime < endTime
                                                         && startTime < leave.EndDateTime)
                                .WhereIF(userIds != null, (leave, instance) => userIds!.Contains(instance.ApplicantUserId) || userIds!.Contains(leave.AgentUserId))
                                .WhereIF(excludeFormId.HasValue, (leave, instance) => instance.FormId != excludeFormId)
                                .Select((leave, instance) => new LeaveTimeConflictDto
                                {
                                    ApplicantUserId = instance.ApplicantUserId,
                                    AgentUserId = leave.AgentUserId,
                                    StartTime = leave.StartDateTime!.Value,
                                    EndTime = leave.EndDateTime!.Value
                                }).ToListAsync();
            return list;
        }

        /// <summary>
        /// 查询当前表单的请假信息
        /// </summary>
        public async Task<LeaveRequestEntity>  GetCurrentLeaveRequest(long formId)
        {
            return await _db.Queryable<LeaveRequestEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<FormInstanceEntity>((leave, instance) => leave.FormId == instance.FormId)
                            .Where((leave, instance) => instance.FormId == formId)
                            .Select((leave, instance) => leave)
                            .FirstAsync();
        }

        /// <summary>
        /// 查询假别字典
        /// </summary>
        public async Task<List<DictionaryInfoEntity>> GetLeaveTypeDictionary()
        {
            var list = await _db.Queryable<DictionaryInfoEntity>()
                                .With(SqlWith.NoLock)
                                .Where(dic => dic.DicType == "LeaveType")
                                .ToListAsync();
            return list;
        }

        /// <summary>
        /// 初始化请假表单
        /// </summary>
        /// <param name="entity"></param>
        /// <returns></returns>
        public async Task<int> InitLeaveRequest(LeaveRequestEntity entity)
        {
            return await _db.Insertable(entity).ExecuteCommandAsync();
        }

        /// <summary>
        /// 保存请假表单
        /// </summary>
        /// <param name="entity"></param>
        /// <returns></returns>
        public async Task<int> SaveLeaveRequest(LeaveRequestEntity entity)
        {
            var count = await _db.Updateable(entity)
                                 .IgnoreColumns(leave => new
                                 {
                                     leave.FormId,
                                     leave.CreatedBy,
                                     leave.CreatedDate,
                                 }).Where(leave => leave.FormId == entity.FormId)
                                 .ExecuteCommandAsync();

            await _formManager.SaveFormSearch(entity.FormId,
                                              [entity.AgentUserName,
                                               entity.StartDateTime?.ToString("yyyy-MM-dd HH:mm"),
                                               entity.EndDateTime?.ToString("yyyy-MM-dd HH:mm"),
                                               entity.LeaveHours?.ToString("0.##"),
                                               entity.LeaveReason],
                                              [("LeaveType", entity.LeaveType)]);

            return count;
        }

        /// <summary>
        /// 查询请假单明细
        /// </summary>
        /// <param name="formId"></param>
        /// <returns></returns>
        public async Task<LeaveRequestDto> GetLeaveRequest(long formId)
        {
            return await _db.Queryable<FormInstanceEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<LeaveRequestEntity>((form, leave) => form.FormId == leave.FormId)
                            .InnerJoin<UserInfoEntity>((form, leave, user) => form.ApplicantUserId == user.UserId)
                            .InnerJoin<DepartmentInfoEntity>((form, leave, user, dept) => user.DepartmentId == dept.DepartmentId)
                            .InnerJoin<DictionaryInfoEntity>((form, leave, user, dept, dic) => dic.DicType == "FormStatus" && form.FormStatus == dic.DicCode)
                            .Where((form, leave, user, dept, dic) => form.FormId == formId)
                            .Select((form, leave, user, dept, dic) => new LeaveRequestDto()
                            {
                                FormTypeId = form.FormTypeId,
                                RuleId = form.RuleId,
                                CurrentStepId = form.CurrentStepId,
                                FormStatus = form.FormStatus,
                                FormStatusName = _lang.Locale == "zh-CN"
                                                 ? dic.DicNameCn
                                                 : dic.DicNameEn,
                                FormId = form.FormId,
                                FormNo = form.FormNo,
                                ApplicantUserNo = user.UserNo,
                                ApplicantUserName = _lang.Locale == "zh-CN"
                                                 ? user.UserNameCn
                                                 : user.UserNameEn,
                                ApplicantDeptName = _lang.Locale == "zh-CN"
                                                 ? dept.DepartmentNameCn
                                                 : dept.DepartmentNameEn,
                                ApplicantDate = form.ApplicantDate,
                                LeaveType = leave.LeaveType,
                                LeaveReason = leave.LeaveReason,
                                StartDateTime = leave.StartDateTime,
                                EndDateTime = leave.EndDateTime,
                                LeaveHours = leave.LeaveHours,
                                AgentUserId = leave.AgentUserId,
                                AgentUserName = leave.AgentUserName,
                            }).FirstAsync();
        }
    }
}
