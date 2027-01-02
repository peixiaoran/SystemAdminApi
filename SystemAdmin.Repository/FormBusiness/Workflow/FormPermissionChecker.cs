using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormOperate.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewAction.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemMgmt.Entity;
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
        private readonly Language _lang;
        private readonly LocalizationService _localization;

        public FormPermissionChecker(CurrentUser loginuser, SqlSugarScope db, Language lang, LocalizationService localization)
        {
            _loginuser = loginuser;
            _db = db;
            _lang = lang;
            _localization = localization;
        }

        /// <summary>
        /// 区分审批入口和查看入口的权限错误
        /// </summary>
        public Result<T> AccessDenied<T>(string permissionType)
        {
            if (permissionType == "Review")
            {
                return Result<T>.Failure(_localization.ReturnMsg("FormBusiness.Forms.NotCanReview"), ResultStatus.FormReviewDenied);
            }

            if (permissionType == "Verification")
            {
                return Result<T>.Failure(_localization.ReturnMsg("FormBusiness.Forms.NotCanVerify"), ResultStatus.FormVerifyDenied);
            }

            return Result<T>.Failure(_localization.ReturnMsg("FormBusiness.Forms.NotCanView"), ResultStatus.FormViewDenied);
        }

        /// <summary>
        /// 验证是否可以查看/审批
        /// </summary>
        public async Task<bool> CanView(long formId, string permissionType)
        {
            if (permissionType == "Verification")
            {
                return await CanVerify(formId);
            }
            else if (permissionType == "Review")
            {
                return await _db.Queryable<PendingReviewEntity>()
                                .With(SqlWith.NoLock)
                                .LeftJoin<UserAgentEntity>((pending, useragent) => pending.ReviewUserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime > DateTime.Now)
                                .Where((pending, useragent) => pending.FormId == formId && (pending.ReviewUserId == _loginuser.UserId || useragent.AgentUserId == _loginuser.UserId))
                                .AnyAsync();
            }
            else if (permissionType == "View")
            {
                bool isApplicant = await _db.Queryable<FormInstanceEntity>()
                                            .With(SqlWith.NoLock)
                                            .LeftJoin<UserAgentEntity>((instance, useragent) => instance.ApplicantUserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime > DateTime.Now)
                                            .Where((instance, useragent) => instance.FormId == formId && (instance.ApplicantUserId == _loginuser.UserId || useragent.AgentUserId == _loginuser.UserId))
                                            .AnyAsync();

                if (isApplicant)
                    return true;

                // 检查当前用户是否曾经参与过审批
                bool hasReviewRecord = await _db.Queryable<FormReviewRecordEntity>()
                                                .With(SqlWith.NoLock)
                                                .LeftJoin<UserAgentEntity>((record, useragent) => record.OriginalUserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime > DateTime.Now)
                                                .Where((record, useragent) => record.FormId == formId && (record.OperationUserId == _loginuser.UserId || record.OriginalUserId == _loginuser.UserId || useragent.AgentUserId == _loginuser.UserId))
                                                .AnyAsync();

                if (hasReviewRecord)
                    return true;

                // 检查当前用户是否在待审批列表中
                bool isReviewer = await _db.Queryable<PendingReviewEntity>()
                                           .With(SqlWith.NoLock)
                                           .LeftJoin<UserAgentEntity>((pending, useragent) => pending.ReviewUserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime > DateTime.Now)
                                           .Where((pending, useragent) => pending.FormId == formId && (pending.ReviewUserId == _loginuser.UserId || useragent.AgentUserId == _loginuser.UserId))
                                           .AnyAsync();

                return isReviewer;
            }
            return false;
        }

        /// <summary>
        /// 验证是否可以审批
        /// </summary>
        public Task<bool> CanReview(long formId) => HasSelfPending(formId, null);

        /// <summary>
        /// 验证登录用户角色是否配置了该表单类别的核查权限
        /// </summary>
        private async Task<bool> CanVerify(long formId)
        {
            var instance = await _db.Queryable<FormInstanceEntity>()
                                    .With(SqlWith.NoLock)
                                    .Where(instance => instance.FormId == formId)
                                    .Select(instance => new { instance.FormTypeId })
                                    .FirstAsync();

            // 单据不存在时交由业务层返回不可用提示
            if (instance == null)
            {
                return true;
            }

            long targetFormTypeId = instance.FormTypeId;
            long loginUserId = _loginuser.UserId;

            return await _db.Queryable<UserRoleEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<RoleFormVerifyEntity>((userrole, roleformverify) => userrole.RoleId == roleformverify.RoleId && roleformverify.FormTypeId == targetFormTypeId)
                            .Where((userrole, roleformverify) => userrole.UserId == loginUserId)
                            .AnyAsync();
        }

        /// <summary>
        /// 锁定单据后校验页面步骤是否仍可操作
        /// </summary>
        public async Task<(ReviewStepCheck Result, string? PageStepName, string? NextStepName)> CheckReviewStepHandled(long formId, FormLockState form, long pageStepId)
        {
            bool samePageStep = form.CurrentStepId == pageStepId;

            if (samePageStep && await HasSelfPending(formId, pageStepId))
            {
                return (ReviewStepCheck.Pass, null, null);
            }

            if (!samePageStep)
            {
                // 待送审只由新建和撤回产生，新建时不会有停在后续步骤的页面，因此可判定为已撤回
                if (form.FormStatus == FormStatus.PendingSubmit.ToEnumString())
                {
                    return (ReviewStepCheck.Withdrawn, null, null);
                }

                // 单据已流转到仍含本人的步骤时一并告知，避免用户误以为无需再审
                if (form.CurrentStepId.HasValue && await HasSelfPending(formId, form.CurrentStepId.Value))
                {
                    long currentStepId = form.CurrentStepId.Value;
                    var stepNames = await GetStepNames(pageStepId, currentStepId);

                    return (ReviewStepCheck.HandledNext,
                            stepNames.GetValueOrDefault(pageStepId, string.Empty),
                            stepNames.GetValueOrDefault(currentStepId, string.Empty));
                }
            }

            // 本人或代理关系一方已处理过该步骤才算重复操作，否则按无权限处理
            if (await HasSelfReviewRecord(formId, pageStepId))
            {
                return (ReviewStepCheck.AlreadyHandled, null, null);
            }

            return (ReviewStepCheck.NoPermission, null, null);
        }

        /// <summary>
        /// 检查登录用户及其代理身份本轮是否已处理该步骤
        /// </summary>
        private async Task<bool> HasSelfReviewRecord(long formId, long stepId)
        {
            long loginUserId = _loginuser.UserId;
            string withdraw = ReviewResult.Withdraw.ToEnumString();

            var withdrawTimes = await _db.Queryable<FormReviewRecordEntity>()
                                         .With(SqlWith.NoLock)
                                         .Where(record => record.FormId == formId && record.ReviewResult == withdraw)
                                         .Select(record => record.ReviewDateTime)
                                         .ToListAsync();

            // 从未撤回时起点为 null，全部记录都属于本轮
            DateTime? roundStart = ReviewRound.Start(withdrawTimes.Select(time => (withdraw, time)));
            var reviewUserIds = await ReviewAudience.ValidReviewUserIdsAsync(_db, loginUserId);

            string approve = ReviewResult.Approve.ToEnumString();
            string reject = ReviewResult.Reject.ToEnumString();

            var query = _db.Queryable<FormReviewRecordEntity>()
                           .With(SqlWith.NoLock)
                           .Where(record => record.FormId == formId &&
                                            record.StepId == stepId &&
                                            (record.ReviewResult == approve || record.ReviewResult == reject) &&
                                            (record.OperationUserId == loginUserId || reviewUserIds.Contains(record.OriginalUserId)));

            if (roundStart.HasValue)
            {
                DateTime start = roundStart.Value;
                query = query.Where(record => record.ReviewDateTime >= start);
            }

            return await query.AnyAsync();
        }

        /// <summary>
        /// 按当前语言取步骤名，一次查完
        /// </summary>
        private async Task<Dictionary<long, string>> GetStepNames(params long[] stepIds)
        {
            var steps = await _db.Queryable<WorkflowStepEntity>()
                                 .With(SqlWith.NoLock)
                                 .Where(step => stepIds.Contains(step.StepId))
                                 .Select(step => new { step.StepId, step.StepNameCn, step.StepNameEn })
                                 .ToListAsync();

            bool isChinese = _lang.Locale == "zh-CN";

            return steps.ToDictionary(
                step => step.StepId,
                step => isChinese ? step.StepNameCn : step.StepNameEn);
        }

        /// <summary>
        /// 登录用户（含代理）在单据上是否有待签；传 stepId 时只看该步骤
        /// </summary>
        private async Task<bool> HasSelfPending(long formId, long? stepId)
        {
            return await _db.Queryable<PendingReviewEntity>()
                            .With(SqlWith.NoLock)
                            .LeftJoin<UserAgentEntity>((pending, useragent) => pending.ReviewUserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime > DateTime.Now)
                            .Where((pending, useragent) => pending.FormId == formId && (pending.ReviewUserId == _loginuser.UserId || useragent.AgentUserId == _loginuser.UserId))
                            .WhereIF(stepId.HasValue, (pending, useragent) => pending.StepId == stepId)
                            .AnyAsync();
        }

        /// <summary>
        /// 检查本人单据是否可作废，返回 None 表示允许
        /// </summary>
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
        /// 检查单据是否可撤回，返回 None 表示允许
        /// </summary>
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
        /// 检查本人单据是否可撤回并作废，返回 None 表示允许
        /// </summary>
        public async Task<FormActionDeniedReason> CheckWithdrawAndVoid(long formId)
        {
            var form = await LockFormAsync(formId);
            var denied = await CheckOwner(form);
            if (denied != FormActionDeniedReason.None)
            {
                return denied;
            }

            if (form!.FormStatus == FormStatus.UnderReview.ToEnumString())
            {
                return FormActionDeniedReason.None;
            }

            if (form.FormStatus == FormStatus.Rejected.ToEnumString() && !await IsAtStartStep(form.CurrentStepId))
            {
                return FormActionDeniedReason.None;
            }

            return FormActionDeniedReason.InvalidStatus;
        }

        /// <summary>
        /// 检查本人已作废单据是否可删除，返回 None 表示允许
        /// </summary>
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
            await ReviewTaskLock.AcquireAsync(_db, _localization);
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
                                                    agent.EndTime > DateTime.Now)
                                    .AnyAsync();

            return isAgent
                ? FormActionDeniedReason.None
                : FormActionDeniedReason.NotApplicant;
        }
    }
}
