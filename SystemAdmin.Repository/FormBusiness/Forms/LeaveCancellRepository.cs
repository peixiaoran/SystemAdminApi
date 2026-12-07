using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.Forms.LeaveCancell.Dto;
using SystemAdmin.Model.FormBusiness.Forms.LeaveCancell.Entity;
using SystemAdmin.Model.FormBusiness.Forms.LeaveCancell.Queries;
using SystemAdmin.Model.FormBusiness.Forms.LeaveRequest.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using SystemAdmin.Repository.FormBusiness.Workflow;

namespace SystemAdmin.Repository.FormBusiness.Forms
{
    public class LeaveCancellRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;
        private readonly FormManager _formManager;

        public LeaveCancellRepository(SqlSugarScope db, Language lang, FormManager formManager)
        {
            _db = db;
            _lang = lang;
            _formManager = formManager;
        }

        /// <summary>
        /// 初始化销假表单
        /// </summary>
        /// <param name="entity"></param>
        /// <returns></returns>
        public async Task<int> InitLeaveCancell(LeaveCancellEntity entity)
        {
            return await _db.Insertable(entity).ExecuteCommandAsync();
        }

        /// <summary>
        /// 保存销假表单
        /// </summary>
        /// <param name="entity"></param>
        /// <returns></returns>
        public async Task<int> SaveLeaveCancell(LeaveCancellEntity entity)
        {
            var count = await _db.Updateable(entity)
                                 .IgnoreColumns(cancell => new
                                 {
                                     cancell.FormId,
                                     cancell.CreatedBy,
                                     cancell.CreatedDate,
                                 }).Where(cancell => cancell.FormId == entity.FormId)
                                 .ExecuteCommandAsync();

            // 页面还显示绑定请假单的时间、时数、假别，一并存入
            var leave = entity.LeaveRequestId == null ? null : await GetLeaveRequest(entity.LeaveRequestId.Value);
            await _formManager.SaveFormSearch(entity.FormId,
                                              [entity.LeaveRequestNo,
                                               leave?.StartDateTime?.ToString("yyyy-MM-dd HH:mm"),
                                               leave?.EndDateTime?.ToString("yyyy-MM-dd HH:mm"),
                                               leave?.LeaveHours?.ToString("0.##"),
                                               entity.StartDateTime?.ToString("yyyy-MM-dd HH:mm"),
                                               entity.EndDateTime?.ToString("yyyy-MM-dd HH:mm"),
                                               entity.CancellHours?.ToString("0.##")],
                                              [("LeaveType", leave?.LeaveType)]);

            return count;
        }

        /// <summary>
        /// 查询销假单明细
        /// </summary>
        /// <param name="formId"></param>
        /// <returns></returns>
        public async Task<LeaveCancellDto> GetLeaveCancell(long formId)
        {
            return await _db.Queryable<FormInstanceEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<LeaveCancellEntity>((form, cancell) => form.FormId == cancell.FormId)
                            .InnerJoin<UserInfoEntity>((form, cancell, user) => form.ApplicantUserId == user.UserId)
                            .InnerJoin<DepartmentInfoEntity>((form, cancell, user, dept) => user.DepartmentId == dept.DepartmentId)
                            .LeftJoin<LeaveRequestEntity>((form, cancell, user, dept, leave) => cancell.LeaveRequestId == leave.FormId)
                            .Where((form, cancell, user, dept, leave) => form.FormId == formId)
                            .Select((form, cancell, user, dept, leave) => new LeaveCancellDto()
                            {
                                FormStatus = form.FormStatus,
                                CurrentStepId = form.CurrentStepId,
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
                                LeaveRequestId = cancell.LeaveRequestId,
                                LeaveRequestNo = cancell.LeaveRequestNo,
                                LeaveStartDateTime = leave.StartDateTime,
                                LeaveEndDateTime = leave.EndDateTime,
                                LeaveHours = leave.LeaveHours,
                                StartDateTime = cancell.StartDateTime,
                                EndDateTime = cancell.EndDateTime,
                                CancellHours = cancell.CancellHours,
                            }).FirstAsync();
        }

        /// <summary>
        /// 查询用户已审批请假单
        /// </summary>
        /// <param name="getPage"></param>
        /// <param name="userId"></param>
        /// <param name="yearStart"></param>
        /// <returns></returns>
        public async Task<List<LeaveRequestDto>> GetUserApprovedLeaveRequests(GetLeaveRequestPage getPage, long userId, DateTime yearStart)
        {
            var query = _db.Queryable<FormInstanceEntity>()
                           .With(SqlWith.NoLock)
                           .InnerJoin<LeaveRequestEntity>((form, leave) => form.FormId == leave.FormId)
                           .InnerJoin<DictionaryInfoEntity>((form, leave, dic) => dic.DicType == "LeaveType" && leave.LeaveType == dic.DicCode)
                           .Where((form, leave, dic) => form.ApplicantUserId == userId
                                                     && form.FormStatus == FormStatus.Approved.ToEnumString()
                                                     && leave.EndDateTime >= yearStart);

            // 请假单号
            if (!string.IsNullOrEmpty(getPage.LeaveRequestNo))
            {
                query = query.Where((form, leave, dic) => form.FormNo.Contains(getPage.LeaveRequestNo));
            }
            // 开始时间
            if (getPage.StartDate != default)
            {
                query = query.Where((form, leave, dic) => leave.StartDateTime >= getPage.StartDate);
            }
            // 结束时间
            if (getPage.EndDate != default)
            {
                query = query.Where((form, leave, dic) => leave.EndDateTime <= getPage.EndDate);
            }

            string sql = query.ToSqlString();

            return await query.OrderByDescending((form, leave, dic) => leave.StartDateTime)
                              .Select((form, leave, dic) => new LeaveRequestDto()
                              {
                                  LeaveRequestId = form.FormId,
                                  LeaveRequestNo = form.FormNo,
                                  LeaveType = leave.LeaveType,
                                  LeaveTypeName = _lang.Locale == "zh-CN"
                                                  ? dic.DicNameCn
                                                  : dic.DicNameEn,
                                  StartDateTime = leave.StartDateTime,
                                  EndDateTime = leave.EndDateTime,
                                  LeaveHours = leave.LeaveHours,
                                  ApplicantDate = form.ApplicantDate,
                              }).ToListAsync();
        }

        /// <summary>
        /// 查询请假单已绑定的销假单
        /// </summary>
        /// <param name="leaveRequestId"></param>
        /// <returns></returns>
        public async Task<List<LeaveCancellEntity>> GetBoundLeaveCancells(long leaveRequestId)
        {
            return await _db.Queryable<LeaveCancellEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<FormInstanceEntity>((cancell, instance) => cancell.FormId == instance.FormId)
                            .Where((cancell, instance) => cancell.LeaveRequestId == leaveRequestId
                                                       && instance.FormStatus != FormStatus.Voided.ToEnumString())
                            .Select((cancell, instance) => cancell)
                            .ToListAsync();
        }

        /// <summary>
        /// 查询申请人名下已绑定请假单的销假单
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        public async Task<List<LeaveCancellEntity>> GetUserBoundLeaveCancells(long userId)
        {
            return await _db.Queryable<LeaveCancellEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<FormInstanceEntity>((cancell, instance) => cancell.FormId == instance.FormId)
                            .Where((cancell, instance) => instance.ApplicantUserId == userId
                                                       && cancell.LeaveRequestId != null
                                                       && instance.FormStatus != FormStatus.Voided.ToEnumString())
                            .Select((cancell, instance) => cancell)
                            .ToListAsync();
        }

        /// <summary>
        /// 查询请假单号
        /// </summary>
        /// <param name="leaveRequestId"></param>
        /// <returns></returns>
        public async Task<string> GetLeaveRequestNo(long leaveRequestId)
        {
            return await _db.Queryable<FormInstanceEntity>()
                            .With(SqlWith.NoLock)
                            .Where(instance => instance.FormId == leaveRequestId)
                            .Select(instance => instance.FormNo)
                            .FirstAsync();
        }

        /// <summary>
        /// 查询请假单明细
        /// </summary>
        /// <param name="leaveRequestId"></param>
        /// <returns></returns>
        public async Task<LeaveRequestDetailDto?> GetLeaveRequestDetail(long leaveRequestId)
        {
            return await _db.Queryable<FormInstanceEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<LeaveRequestEntity>((form, leave) => form.FormId == leave.FormId)
                            .InnerJoin<DictionaryInfoEntity>((form, leave, dic) => dic.DicType == "LeaveType" && leave.LeaveType == dic.DicCode)
                            .Where((form, leave, dic) => form.FormId == leaveRequestId)
                            .Select((form, leave, dic) => new LeaveRequestDetailDto()
                            {
                                LeaveRequestId = form.FormId,
                                LeaveRequestNo = form.FormNo,
                                LeaveType = leave.LeaveType,
                                LeaveTypeName = _lang.Locale == "zh-CN"
                                                ? dic.DicNameCn
                                                : dic.DicNameEn,
                                StartDateTime = leave.StartDateTime,
                                EndDateTime = leave.EndDateTime,
                                LeaveHours = leave.LeaveHours,
                            }).FirstAsync();
        }

        /// <summary>
        /// 查询请假单实体
        /// </summary>
        /// <param name="leaveRequestId"></param>
        /// <returns></returns>
        public async Task<LeaveRequestEntity?> GetLeaveRequest(long leaveRequestId)
        {
            return await _db.Queryable<LeaveRequestEntity>()
                            .With(SqlWith.NoLock)
                            .Where(leave => leave.FormId == leaveRequestId)
                            .FirstAsync();
        }
    }
}
