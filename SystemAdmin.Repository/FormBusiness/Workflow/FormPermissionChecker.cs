using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormOperate.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 表单权限验证
    /// </summary>
    public class FormPermissionChecker
    {
        private readonly CurrentUser _loginuser;
        private readonly SqlSugarScope _db;

        public FormPermissionChecker(CurrentUser loginuser, SqlSugarScope db)
        {
            _loginuser = loginuser;
            _db = db;
        }

        /// <summary>
        /// 验证是否可以查看/审批
        /// </summary>
        /// <param name="formId"></param>
        /// <param name="permissionType"></param>
        /// <returns></returns>
        public async Task<bool> CanView(long formId, string permissionType)
        {
            if (permissionType == "Verification")
            {
                return true;
            }
            else if (permissionType == "Review")
            {
                return await _db.Queryable<PendingReviewEntity>()
                                .With(SqlWith.NoLock)
                                .LeftJoin<UserAgentEntity>((pending, useragent) => pending.ReviewUserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime >= DateTime.Now)
                                .Where((pending, useragent) => pending.FormId == formId && (pending.ReviewUserId == _loginuser.UserId || useragent.AgentUserId == _loginuser.UserId))
                                .AnyAsync();
            }
            else if (permissionType == "View")
            {
                bool isApplicant = await _db.Queryable<FormInstanceEntity>()
                                            .With(SqlWith.NoLock)
                                            .LeftJoin<UserAgentEntity>((instance, useragent) => instance.ApplicantUserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime >= DateTime.Now)
                                            .Where((instance, useragent) => instance.FormId == formId && (instance.ApplicantUserId == _loginuser.UserId || useragent.AgentUserId == _loginuser.UserId))
                                            .AnyAsync();

                if (isApplicant)
                    return true;

                // 检查当前用户是否曾经参与过审批
                bool hasReviewRecord = await _db.Queryable<FormReviewRecordEntity>()
                                                .With(SqlWith.NoLock)
                                                .LeftJoin<UserAgentEntity>((record, useragent) => record.OriginalUserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime >= DateTime.Now)
                                                .Where((record, useragent) => record.FormId == formId && (record.OperationUserId == _loginuser.UserId || record.OriginalUserId == _loginuser.UserId || useragent.AgentUserId == _loginuser.UserId))
                                                .AnyAsync();

                if (hasReviewRecord)
                    return true;

                // 检查当前用户是否在待审批列表中
                bool isReviewer = await _db.Queryable<PendingReviewEntity>()
                                           .With(SqlWith.NoLock)
                                           .LeftJoin<UserAgentEntity>((pending, useragent) => pending.ReviewUserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime >= DateTime.Now)
                                           .Where((pending, useragent) => pending.FormId == formId && (pending.ReviewUserId == _loginuser.UserId || useragent.AgentUserId == _loginuser.UserId))
                                           .AnyAsync();

                return isReviewer;
            }
            return false;
        }

        /// <summary>
        /// 验证是否可以审批
        /// </summary>
        /// <param name="formId"></param>
        /// <returns></returns>
        public async Task<bool> CanReview(long formId)
        {
            bool isReviewer = await _db.Queryable<PendingReviewEntity>()
                                       .With(SqlWith.NoLock)
                                       .LeftJoin<UserAgentEntity>((pending, useragent) => pending.ReviewUserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime >= DateTime.Now)
                                       .Where((pending, useragent) => pending.FormId == formId && (pending.ReviewUserId == _loginuser.UserId || useragent.AgentUserId == _loginuser.UserId))
                                       .AnyAsync();
            return isReviewer;
        }

        /// <summary>
        /// 验证是否可以作废：仅本人提交、且处于待送审的单据可作废
        /// </summary>
        /// <returns>拒绝原因，None 表示允许</returns>
        public async Task<FormActionDeniedReason> CheckVoided(long formId)
        {
            var form = await _db.Queryable<FormInstanceEntity>()
                                .With(SqlWith.NoLock)
                                .Where(instance => instance.FormId == formId)
                                .Select(instance => new { instance.ApplicantUserId, instance.FormStatus })
                                .FirstAsync();

            if (form == null)
            {
                return FormActionDeniedReason.NotFound;
            }

            if (form.ApplicantUserId != _loginuser.UserId)
            {
                return FormActionDeniedReason.NotApplicant;
            }

            // 作废只允许待送审状态
            return form.FormStatus == FormStatus.PendingSubmit.ToEnumString()
                ? FormActionDeniedReason.None
                : FormActionDeniedReason.InvalidStatus;
        }

        /// <summary>
        /// 验证是否可以撤回：仅本人提交、且处于待送审或审批中的单据可撤回
        /// </summary>
        /// <returns>拒绝原因，None 表示允许</returns>
        public async Task<FormActionDeniedReason> CheckWithdraw(long formId)
        {
            var form = await _db.Queryable<FormInstanceEntity>()
                                .With(SqlWith.NoLock)
                                .Where(instance => instance.FormId == formId)
                                .Select(instance => new { instance.ApplicantUserId, instance.FormStatus })
                                .FirstAsync();

            if (form == null)
            {
                return FormActionDeniedReason.NotFound;
            }

            if (form.ApplicantUserId != _loginuser.UserId)
            {
                return FormActionDeniedReason.NotApplicant;
            }

            // 已批准、已驳回、已作废均为终态，不允许再撤回到待送审
            return form.FormStatus == FormStatus.PendingSubmit.ToEnumString()
                || form.FormStatus == FormStatus.UnderReview.ToEnumString()
                ? FormActionDeniedReason.None
                : FormActionDeniedReason.InvalidStatus;
        }

        /// <summary>
        /// 验证是否可以删除已作废单据：仅本人提交、且处于已作废的单据可删除
        /// </summary>
        /// <returns>拒绝原因，None 表示允许</returns>
        public async Task<FormActionDeniedReason> CheckDeleteVoided(long formId)
        {
            var form = await _db.Queryable<FormInstanceEntity>()
                                .With(SqlWith.NoLock)
                                .Where(instance => instance.FormId == formId)
                                .Select(instance => new { instance.ApplicantUserId, instance.FormStatus })
                                .FirstAsync();

            if (form == null)
            {
                return FormActionDeniedReason.NotFound;
            }

            if (form.ApplicantUserId != _loginuser.UserId)
            {
                return FormActionDeniedReason.NotApplicant;
            }

            // 只能删除已作废的单据
            return form.FormStatus == FormStatus.Voided.ToEnumString()
                ? FormActionDeniedReason.None
                : FormActionDeniedReason.InvalidStatus;
        }
    }
}
