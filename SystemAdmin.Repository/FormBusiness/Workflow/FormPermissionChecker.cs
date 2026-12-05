using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormOperate.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewAction.Dto;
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
        /// 验证是否可以作废：本人提交，且为待送审或已驳回到申请人
        /// </summary>
        /// <returns>拒绝原因，None 表示允许</returns>
        public async Task<FormActionDeniedReason> CheckVoided(long formId)
        {
            var form = await LockFormAsync(formId);
            var denied = await CheckOwner(form);
            if (denied != FormActionDeniedReason.None)
            {
                return denied;
            }

            if (form!.FormStatus == FormStatus.PendingSubmit.ToEnumString())
            {
                return FormActionDeniedReason.None;
            }

            if (form.FormStatus == FormStatus.Rejected.ToEnumString() && await IsAtStartStep(form.CurrentStepId))
            {
                return FormActionDeniedReason.None;
            }

            return FormActionDeniedReason.InvalidStatus;
        }

        /// <summary>
        /// 验证是否可以撤回：审批中或已驳回（非开始步骤）
        /// </summary>
        /// <returns>拒绝原因，None 表示允许</returns>
        public async Task<FormActionDeniedReason> CheckWithdraw(long formId)
        {
            var form = await LockFormAsync(formId);
            var denied = await CheckOwner(form, withAgent: true);
            if (denied != FormActionDeniedReason.None)
            {
                return denied;
            }

            if (form!.FormStatus == FormStatus.UnderReview.ToEnumString())
            {
                return FormActionDeniedReason.None;
            }

            if (form.FormStatus == FormStatus.Rejected.ToEnumString())
            {
                // 已退回申请人，无需撤回
                return await IsAtStartStep(form.CurrentStepId)
                    ? FormActionDeniedReason.RejectedToStart
                    : FormActionDeniedReason.None;
            }

            return FormActionDeniedReason.InvalidStatus;
        }

        /// <summary>
        /// 验证是否可以删除已作废单据：仅本人提交、且处于已作废的单据可删除
        /// </summary>
        /// <returns>拒绝原因，None 表示允许</returns>
        public async Task<FormActionDeniedReason> CheckDeleteVoided(long formId)
        {
            var form = await LockFormAsync(formId);
            var denied = await CheckOwner(form);
            if (denied != FormActionDeniedReason.None)
            {
                return denied;
            }

            return form!.FormStatus == FormStatus.Voided.ToEnumString()
                ? FormActionDeniedReason.None
                : FormActionDeniedReason.InvalidStatus;
        }

        /// <summary>
        /// 加锁读取单据状态（须在事务内调用）
        /// </summary>
        public async Task<FormLockState?> LockFormAsync(long formId)
        {
            return await _db.Queryable<FormInstanceEntity>()
                            .With(SqlWith.UpdLock)
                            .Where(instance => instance.FormId == formId)
                            .Select(instance => new FormLockState
                            {
                                ApplicantUserId = instance.ApplicantUserId,
                                FormStatus = instance.FormStatus,
                                CurrentStepId = instance.CurrentStepId,
                            })
                            .FirstAsync();
        }

        /// <summary>
        /// 当前步骤是否起始步骤（无当前步骤视为起始步骤）
        /// </summary>
        private async Task<bool> IsAtStartStep(long? stepId)
        {
            if (stepId == null)
            {
                return true;
            }

            long currentStepId = stepId.Value;

            return await _db.Queryable<WorkflowStepEntity>()
                            .With(SqlWith.NoLock)
                            .Where(step => step.StepId == currentStepId && step.IsStartStep == 1)
                            .AnyAsync();
        }

        private async Task<FormActionDeniedReason> CheckOwner(FormLockState? form, bool withAgent = false)
        {
            if (form == null)
            {
                return FormActionDeniedReason.NotFound;
            }

            if (form.ApplicantUserId == _loginuser.UserId)
            {
                return FormActionDeniedReason.None;
            }

            if (!withAgent)
            {
                return FormActionDeniedReason.NotApplicant;
            }

            long applicantUserId = form.ApplicantUserId;

            bool isAgent = await _db.Queryable<UserAgentEntity>()
                                    .With(SqlWith.NoLock)
                                    .Where(agent => agent.SubstituteUserId == applicantUserId &&
                                                    agent.AgentUserId == _loginuser.UserId &&
                                                    agent.StartTime <= DateTime.Now &&
                                                    agent.EndTime >= DateTime.Now)
                                    .AnyAsync();

            return isAgent
                ? FormActionDeniedReason.None
                : FormActionDeniedReason.NotApplicant;
        }
    }
}
