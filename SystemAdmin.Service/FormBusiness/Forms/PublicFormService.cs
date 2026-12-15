using Mapster;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SqlSugar;
using System.Net;
using SystemAdmin.Common.EmailTemplates;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.FormOperate.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Dto;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Queries;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Upsert;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewAction.Dto;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewAction.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewFlow.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;
using SystemAdmin.Repository.FormBusiness.Workflow;

namespace SystemAdmin.Service.FormBusiness.Forms
{
    public class PublicFormService
    {
        private class ReviewBusinessException : Exception { }
        private readonly CurrentUser _loginuser;
        private readonly ILogger<PublicFormService> _logger;
        private readonly JwtTokenService _jwt;
        private readonly SqlSugarScope _db;
        private readonly EmailQueue _email;
        private readonly AppUrlOptions _formNotice;
        private readonly FileUploadOptions _attachmentUpload;
        private readonly MinioService _minioService;
        private readonly FormManager _formmanger;
        private readonly FormPermissionChecker _formchecker;
        private readonly FormReviewAction _formction;
        private readonly FormReviewFlow _formflow;
        private readonly LocalizationService _localization;
        private readonly string _form = "FormBusiness.Forms";
        private const string WorkflowLocalizationPrefix = "FormBusiness.Workflow";

        public PublicFormService(CurrentUser loginuser, ILogger<PublicFormService> logger, SqlSugarScope db, EmailQueue email, IOptions<AppUrlOptions> formNotice, IOptions<FileUploadOptions> attachmentUpload, MinioService minioService, JwtTokenService jwt, FormManager formmanger, FormPermissionChecker formchecker, FormReviewAction formaction, FormReviewFlow formflow, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _email = email;
            _formNotice = formNotice.Value;
            _attachmentUpload = attachmentUpload.Value;
            _minioService = minioService;
            _jwt = jwt;
            _formmanger = formmanger;
            _formchecker = formchecker;
            _formction = formaction;
            _formflow = formflow;
            _localization = localization;
        }

        /// <summary>
        /// 查询表单通知Token信息
        /// </summary>
        /// <param name="httpResponse"></param>
        /// <param name="token"></param>
        /// <returns></returns>
        public async Task<Result<FormNotifyReturnDto>> GetFormNotifyToken(HttpResponse httpResponse, string token)
        {
            var entity = await _formmanger.GetFormNotifyTokenWithUser(token);
            if (entity == null)
            {
                return Result<FormNotifyReturnDto>.Failure(401, _localization.ReturnMsg($"{_form}.NotCanView"));
            }
            if (entity.ExpirationTime <= DateTime.Now)
            {
                return Result<FormNotifyReturnDto>.Failure(401, _localization.ReturnMsg($"{_form}.TokenExpired"));
            }
            else
            {
                _jwt.SetAuthCookie(httpResponse, userId: entity.user.UserId, userNo: entity.user.UserNo);

                // 返回登录成功信息
                return Result<FormNotifyReturnDto>.Ok(
                    new FormNotifyReturnDto
                    {
                        UserNo = entity.user.UserNo,
                        UserNameCn = entity.user.UserNameCn,
                        UserNameEn = entity.user.UserNameEn,
                        AvatarAddress = entity.user.AvatarAddress,
                        FormId = entity.FormId,
                    }, ""
                );
            }
        }

        /// <summary>
        /// 上传附件
        /// </summary>
        /// <param name="formId"></param>
        /// <param name="attachments"></param>
        /// <returns></returns>
        public async Task<Result<List<FormAttachmentDto>>> UploadAttachment(string formId, List<IFormFile> attachments)
        {
            try
            {
                if (attachments == null || attachments.Count == 0)
                {
                    return Result<List<FormAttachmentDto>>.Failure(400, _localization.ReturnMsg($"{_form}.AttachmentNotNull"));
                }

                foreach (var attachment in attachments)
                {
                    if (attachment == null || attachment.Length == 0)
                    {
                        return Result<List<FormAttachmentDto>>.Failure(400, _localization.ReturnMsg($"{_form}.AttachmentNotNull"));
                    }

                    var attachmentExt = Path.GetExtension(attachment.FileName)?.ToLowerInvariant();
                    if (string.IsNullOrWhiteSpace(attachmentExt) || !_attachmentUpload.AllowExtensions.Contains(attachmentExt))
                    {
                        return Result<List<FormAttachmentDto>>.Failure(400, _localization.ReturnMsg($"{_form}.AttachmentExtensionNotAllow"));
                    }
                }

                // 校验全部通过后再并发上传到 Minio，避免网络 I/O 逐个排队等待
                var uploadResults = await Task.WhenAll(attachments.Select(async attachment =>
                {
                    using var stream = attachment.OpenReadStream();
                    var attachmentPath = await _minioService.UploadFile(attachment.FileName, stream, attachment.ContentType);
                    return (attachment, attachmentPath);
                }));

                var formAttachmentList = new List<FormAttachmentDto>();

                await _db.BeginTranAsync();
                foreach (var (attachment, attachmentPath) in uploadResults)
                {
                    int attachmentSizeKb = (int)(attachment.Length / 1024);

                    var attachmentItem = new FormAttachmentEntity
                    {
                        AttachmentId = SnowFlakeSingle.Instance.NextId(),
                        FormId = long.Parse(formId),
                        AttachmentName = attachment.FileName,
                        AttachmentPath = attachmentPath,
                        AttachmentSize = attachmentSizeKb,
                        CreatedBy = _loginuser.UserId,
                        CreatedDate = DateTime.Now
                    };
                    var attachmentItemDto = attachmentItem.Adapt<FormAttachmentDto>();
                    var count = await _formmanger.InsertAttachment(attachmentItem);
                    formAttachmentList.Add(attachmentItemDto);
                }
                await _db.CommitTranAsync();

                return Result<List<FormAttachmentDto>>.Ok(formAttachmentList, _localization.ReturnMsg($"{_form}.UploadSuccess"));
            }
            catch (Exception ex)
            {
                await _db.RollbackTranAsync();
                _logger.LogError(ex, ex.Message);
                return Result<List<FormAttachmentDto>>.Failure(500, _localization.ReturnMsg($"{_form}.UploadFailed"));
            }
        }

        /// <summary>
        /// 删除附件
        /// </summary>
        /// <param name="attachmentId"></param>
        /// <param name="attachmentPath"></param>
        /// <returns></returns>
        public async Task<Result<int>> DeleteAttachment(string attachmentId, string attachmentPath)
        {
            try
            {
                if (string.IsNullOrEmpty(attachmentId))
                {
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_form}.AttachmentIdNotNull"));
                }

                await _db.BeginTranAsync();
                var count = await _formmanger.DeleteAttachment(long.Parse(attachmentId));
                await _db.CommitTranAsync();

                await _minioService.DeleteFile(attachmentPath);
                return Result<int>.Ok(count, "");
            }
            catch (Exception ex)
            {
                await _db.RollbackTranAsync();
                _logger.LogError(ex, ex.Message);
                return Result<int>.Failure(500, _localization.ReturnMsg($"{_form}.DeleteAttachmentFailed"));
            }
        }

        #region 加审

        /// <summary>
        /// 部门树下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
        {
            try
            {
                var drop = await _formmanger.GetDepartmentDrop();
                return Result<List<DepartmentDropDto>>.Ok(drop, "");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return Result<List<DepartmentDropDto>>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 查询加审用户分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<AddReviewUserDto>> GetAddReviewUserPage(GetAddReviewUserPage getPage)
        {
            try
            {
                return await _formmanger.GetAddReviewUserPage(getPage);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return ResultPaged<AddReviewUserDto>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 新增加审人
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> InsertFormAddReview(FormAddReviewUpsert upsert)
        {
            try
            {
                long formId = long.Parse(upsert.FormId);
                long userId = long.Parse(upsert.UserId);

                if (await _formmanger.IsAddReviewExist(formId, userId))
                {
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_form}.AddReviewExist"));
                }

                var entity = new FormAddReviewEntity
                {
                    FormId = formId,
                    DeptName = upsert.DeptName,
                    UserId = userId,
                    UserNo = upsert.UserNo,
                    UserName = upsert.UserName,
                    SortOrder = upsert.SortOrder,
                    CreatedBy = _loginuser.UserId,
                    CreatedDate = DateTime.Now
                };

                await _db.BeginTranAsync();
                int count = await _formmanger.InsertAddReview(entity);
                await _db.CommitTranAsync();

                return count >= 1
                        ? Result<int>.Ok(count, _localization.ReturnMsg($"{_form}.AddReviewInsertSuccess"))
                        : Result<int>.Failure(500, _localization.ReturnMsg($"{_form}.AddReviewInsertFailed"));
            }
            catch (Exception ex)
            {
                await _db.RollbackTranAsync();
                _logger.LogError(ex, ex.Message);
                return Result<int>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 覆盖加审
        /// </summary>
        /// <param name="upserts"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdateFormAddReview(List<FormAddReviewUpsert> upserts)
        {
            try
            {
                if (upserts == null || upserts.Count == 0)
                {
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_form}.AddReviewUpdateFailed"));
                }

                long formId = long.Parse(upserts[0].FormId);

                var entities = upserts.Select(upsert => new FormAddReviewEntity
                {
                    FormId = formId,
                    DeptName = upsert.DeptName,
                    UserId = long.Parse(upsert.UserId),
                    UserNo = upsert.UserNo,
                    UserName = upsert.UserName,
                    SortOrder = upsert.SortOrder,
                    CreatedBy = _loginuser.UserId,
                    CreatedDate = DateTime.Now
                }).ToList();

                await _db.BeginTranAsync();
                int count = await _formmanger.UpdateAddReview(formId, entities);
                await _db.CommitTranAsync();

                return count >= 1
                        ? Result<int>.Ok(count, _localization.ReturnMsg($"{_form}.AddReviewUpdateSuccess"))
                        : Result<int>.Failure(500, _localization.ReturnMsg($"{_form}.AddReviewUpdateFailed"));
            }
            catch (Exception ex)
            {
                await _db.RollbackTranAsync();
                _logger.LogError(ex, ex.Message);
                return Result<int>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 删除加审人
        /// </summary>
        /// <param name="formId"></param>
        /// <param name="userId"></param>
        /// <param name="sortOrder"></param>
        /// <returns></returns>
        public async Task<Result<int>> DeleteFormAddReview(string formId, string userId, int sortOrder)
        {
            try
            {
                long formIdValue = long.Parse(formId);
                long userIdValue = long.Parse(userId);

                await _db.BeginTranAsync();
                int count = await _formmanger.DeleteAddReview(formIdValue, userIdValue, sortOrder);

                if (count == 0)
                {
                    await _db.RollbackTranAsync();
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_form}.AddReviewNotFound"));
                }

                await _db.CommitTranAsync();

                return Result<int>.Ok(count, _localization.ReturnMsg($"{_form}.AddReviewDeleteSuccess"));
            }
            catch (Exception ex)
            {
                await _db.RollbackTranAsync();
                _logger.LogError(ex, ex.Message);
                return Result<int>.Failure(500, ex.Message);
            }
        }

        #endregion

        /// <summary>
        /// 查询驳回步骤下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<RejectStepDrop>>> GetRejectStepDrop(string formId)
        {
            try
            {
                var drop = await _formflow.GetRejectStepDrop(long.Parse(formId));
                return Result<List<RejectStepDrop>>.Ok(drop);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return Result<List<RejectStepDrop>>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 查询完整审批流程
        /// </summary>
        /// <param name="formId"></param>
        /// <returns></returns>
        public async Task<Result<FormReview>> GetFullReviewFlow(string formId)
        {
            try
            {
                var fullflow = await _formflow.GetFullReviewFlow(long.Parse(formId));
                return Result<FormReview>.Ok(fullflow);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return Result<FormReview>.Failure(500, ex.Message);
            }
        }

        #region 核准与驳回

        /// <summary>
        /// 表单核准
        /// </summary>
        /// <param name="reviewForm"></param>
        /// <returns></returns>
        public async Task<Result<ReviewResultDto>> FromApprove(ApproveForm reviewForm) =>
            ToReviewResult(await ExecuteReviewAsync(
                reviewForm.FormId,
                reviewForm.StepId,
                ReviewResult.Approve,
                () => _formction.FromApprove(reviewForm)));

        /// <summary>
        /// 表单驳回
        /// </summary>
        /// <param name="rejectForm"></param>
        /// <returns></returns>
        public async Task<Result<ReviewResultDto>> FromReject(RejectForm rejectForm)
        {
            // 解析失败按 400 返回，不能落到仓储层抛异常成 500
            if (!long.TryParse(rejectForm.RejectStepId, out long rejectStepId))
            {
                return Result<ReviewResultDto>.Failure(400, _localization.ReturnMsg($"{_form}.RejectStepInvalid"));
            }

            return ToReviewResult(await ExecuteReviewAsync(
                rejectForm.FormId,
                rejectForm.StepId,
                ReviewResult.Reject,
                () => _formction.FromReject(rejectForm, rejectStepId),
                rejectStepId));
        }

        /// <summary>
        /// 仓储层 Data=false 转为 Automatic=0
        /// </summary>
        private static Result<ReviewResultDto> ToReviewResult(Result<bool> result)
        {
            if (result.Code != 200)
            {
                return Result<ReviewResultDto>.Failure(result.Code, result.Message ?? string.Empty);
            }

            return Result<ReviewResultDto>.Ok(new ReviewResultDto
            {
                Success = true,
                Automatic = result.Data ? 1 : 0,
            }, result.Message);
        }


        /// <summary>
        /// 统一执行签核或驳回
        /// </summary>
        /// <param name="pageStepId">页面打开时的当前步骤，未传（旧前端）则不做重复操作判断</param>
        private async Task<Result<bool>> ExecuteReviewAsync(string formId, string? pageStepId, ReviewResult operation, Func<Task<Result<bool>>> reviewAction, long? rejectStepId = null)
        {
            long formIdValue = long.Parse(formId);
            long? pageStepIdValue = long.TryParse(pageStepId, out long parsedStepId) ? parsedStepId : null;

            long? originalStepId = null;
            Result<bool> reviewResult = Result<bool>.Ok(true);

            // 事务内：校验 + 业务执行，UseTranAsync 自动提交/回滚
            var tranResult = await _db.Ado.UseTranAsync(async () =>
            {
                // 先锁单据行
                var lockedForm = await _formchecker.LockFormAsync(formIdValue);
                if (lockedForm == null)
                {
                    reviewResult = Result<bool>.Failure(400, _localization.ReturnMsg($"{_form}.NotCanReview"));
                    return;
                }

                // 作废会清空待签，须先于待签判断，否则会提示成"无权限"
                if (lockedForm.FormStatus == FormStatus.Voided.ToEnumString())
                {
                    reviewResult = Result<bool>.Failure(400, _localization.ReturnMsg($"{_form}.NotCanReviewClosed"));
                    return;
                }

                // 多页面重复操作：页面所在步骤已处理时提示具体原因，而不是"无权限"；
                // 不能让旧页面误签掉已流转到的下一个本人步骤
                bool reviewStepPassed = false;
                if (pageStepIdValue.HasValue)
                {
                    var (stepCheck, pageStepName, nextStepName) = await _formchecker.CheckReviewStepHandled(formIdValue, lockedForm, pageStepIdValue.Value);
                    if (stepCheck != ReviewStepCheck.Pass)
                    {
                        string message = stepCheck switch
                        {
                            ReviewStepCheck.Withdrawn => _localization.ReturnMsg($"{_form}.ReviewStepWithdrawn"),
                            // 显式用 args：字符串实参会优先绑定到 ReturnMsg 的 language 重载
                            ReviewStepCheck.HandledNext => _localization.ReturnMsg($"{_form}.ReviewStepHandledNext", args: new object?[] { pageStepName, nextStepName }),
                            ReviewStepCheck.AlreadyHandled => _localization.ReturnMsg($"{_form}.ReviewStepHandled"),
                            _ => _localization.ReturnMsg($"{_form}.NotCanReview"),
                        };
                        reviewResult = Result<bool>.Failure(400, message);
                        return;
                    }

                    reviewStepPassed = true;
                }

                // 已批准的单据不再允许签核或驳回（终态先于待签判断，提示更准确）
                if (!CanBeReviewed(lockedForm.FormStatus))
                {
                    reviewResult = Result<bool>.Failure(400, _localization.ReturnMsg($"{_form}.NotCanReviewClosed"));
                    return;
                }

                // 页面步骤已判定放行时不必再查一次待签
                if (!reviewStepPassed && !await _formchecker.CanReview(formIdValue))
                {
                    reviewResult = Result<bool>.Failure(400, _localization.ReturnMsg($"{_form}.NotCanReview"));
                    return;
                }

                if (operation == ReviewResult.Approve)
                {
                    originalStepId = lockedForm.CurrentStepId;
                }

                reviewResult = await reviewAction();
                if (reviewResult.Code != 200)
                {
                    throw new ReviewBusinessException(); // 触发自动回滚，结果已存入 reviewResult
                }
            });

            // 业务校验失败或业务返回非 200：直接返回，事务已回滚
            if (reviewResult.Code != 200)
            {
                return reviewResult;
            }

            // 数据库异常（非业务异常）
            if (!tranResult.IsSuccess && tranResult.ErrorException is not ReviewBusinessException)
            {
                _logger.LogError(tranResult.ErrorException, tranResult.ErrorMessage);
                return Result<bool>.Failure(500, tranResult.ErrorMessage);
            }

            // 事务后：发送邮件通知（失败不影响主流程）
            await SendReviewNotificationsAsync(formIdValue, operation, originalStepId, rejectStepId);

            return reviewResult;
        }

        /// <summary>
        /// 单据状态是否允许签核/驳回：待送审（起始步骤提交）、审批中、已驳回（退回后重审）可审；
        /// 已作废与已批准为终态，不可再动
        /// </summary>
        private static bool CanBeReviewed(string? formStatus)
        {
            return formStatus == FormStatus.PendingSubmit.ToEnumString()
                || formStatus == FormStatus.UnderReview.ToEnumString()
                || formStatus == FormStatus.Rejected.ToEnumString();
        }

        #endregion

        #region 邮件通知

        /// <summary>
        /// 发送签核/驳回的邮件通知
        /// </summary>
        private async Task SendReviewNotificationsAsync(long formIdValue, ReviewResult operation, long? originalStepId, long? rejectStepId)
        {
            try
            {
                List<EmailMessage> messages = new();

                if (operation == ReviewResult.Approve)
                {
                    var state = await _db.Queryable<FormInstanceEntity>()
                                         .Where(instance => instance.FormId == formIdValue)
                                         .Select(instance => new { instance.FormStatus, instance.CurrentStepId })
                                         .FirstAsync();

                    if (state.FormStatus == FormStatus.Approved.ToEnumString())
                    {
                        messages = await BuildApplicantApprovedEmailsAsync(formIdValue);
                    }
                    else if (state.CurrentStepId.HasValue && state.CurrentStepId != originalStepId)
                    {
                        messages = await BuildPendingReviewerEmailsAsync(formIdValue, state.CurrentStepId.Value, ReviewResult.Approve);
                    }
                }
                else if (rejectStepId.HasValue)
                {
                    messages = await BuildPendingReviewerEmailsAsync(formIdValue, rejectStepId.Value, ReviewResult.Reject);
                }

                await _email.EnqueueAsync(messages);
            }
            catch (Exception notificationException)
            {
                _logger.LogError(notificationException, notificationException.Message);
            }
        }

        /// <summary>
        /// 生成待审批邮件
        /// </summary>
        private async Task<List<EmailMessage>> BuildPendingReviewerEmailsAsync(long formId, long stepId, ReviewResult result)
        {
            DateTime now = DateTime.Now;

            var formNotice = await _db.Queryable<FormInstanceEntity>()
                                      .With(SqlWith.NoLock)
                                      .InnerJoin<FormTypeEntity>((instance, formType) => instance.FormTypeId == formType.FormTypeId)
                                      .InnerJoin<UserInfoEntity>((instance, formType, applicant) => instance.ApplicantUserId == applicant.UserId)
                                      .InnerJoin<FormReviewRecordEntity>((instance, formType, applicant, record) => instance.FormId == record.FormId && record.ReviewDateTime == SqlFunc.Subqueryable<FormReviewRecordEntity>()
                                                                          .Where(subRecord => subRecord.FormId == instance.FormId)
                                                                          .Max(subRecord => subRecord.ReviewDateTime))
                                      .InnerJoin<WorkflowStepEntity>((instance, formType, applicant, record, step) => instance.CurrentStepId == step.StepId)
                                      .Where((instance, formType, applicant, record, step) => instance.FormId == formId)
                                      .Select((instance, formType, applicant, record, step) => new FormNoticeReviewDto
                                      {
                                          FormId = instance.FormId,
                                          FormNo = instance.FormNo,
                                          FormTypeNameCn = formType.FormTypeNameCn,
                                          FormTypeNameEn = formType.FormTypeNameEn,
                                          ApplicantUserCn = applicant.UserNameCn,
                                          ApplicantUserEn = applicant.UserNameEn,
                                          Comment = record.Comment,
                                          CurrentStepNameCn = step.StepNameCn,
                                          CurrentStepNameEn = step.StepNameEn,
                                          ReviewPath = formType.ReviewPath,
                                      }).FirstAsync();

            List<long> pendingUserIds = await _db.Queryable<PendingReviewEntity>()
                                                 .With(SqlWith.NoLock)
                                                 .Where(pending =>
                                                     pending.FormId == formId &&
                                                     pending.StepId == stepId)
                                                 .Select(pending => pending.ReviewUserId)
                                                 .ToListAsync();

            var agentRows = await _db.Queryable<UserAgentEntity>()
                                     .With(SqlWith.NoLock)
                                     .Where(agent =>
                                         pendingUserIds.Contains(agent.SubstituteUserId) &&
                                         agent.StartTime <= now &&
                                         agent.EndTime >= now)
                                     .Select(agent => new
                                     {
                                         agent.SubstituteUserId,
                                         agent.AgentUserId,
                                     })
                                     .ToListAsync();

            // 同一被代理人存在多条有效代理记录时，避免 ToDictionary 重复键异常。
            Dictionary<long, long> agentMap = agentRows
                                              .GroupBy(agent => agent.SubstituteUserId)
                                              .ToDictionary(
                                                  group => group.Key,
                                                  group => group.First().AgentUserId);

            List<long> notifyUserIds = pendingUserIds
                                       .Select(userId => agentMap.TryGetValue(userId, out long agentUserId)
                                               ? agentUserId
                                               : userId)
                                       .Distinct()
                                       .ToList();

            var userList = await _db.Queryable<UserInfoEntity>()
                                    .With(SqlWith.NoLock)
                                    .Where(user => notifyUserIds.Contains(user.UserId) && user.IsRealtimeNotification == 1 && !string.IsNullOrEmpty(user.Email))
                                    .ToListAsync();

            if (userList.Count == 0)
            {
                return new List<EmailMessage>();
            }

            DateTime expirationTime = now.AddDays(15);
            Dictionary<long, string> tokens = userList.ToDictionary(
                user => user.UserId,
                _ => GenerateSecureToken());

            var tokenEntities = tokens.Select(token => new FormNotifyTokenEntity
            {
                FormId = formNotice.FormId,
                ReviewUserId = token.Key,
                Token = token.Value,
                ExpirationTime = expirationTime,
                CreatedDate = now,
            }).ToList();

            await _db.Insertable(tokenEntities).ExecuteCommandAsync();

            string template = result == ReviewResult.Approve
                ? EmailTemplateLoader.GetApproveNotice()
                : EmailTemplateLoader.GetRejectNotice();

            var messages = new List<EmailMessage>(userList.Count);

            foreach (UserInfoEntity user in userList)
            {
                string lang = user.NoticeLanguage;
                string rawName = lang == "zh-CN" ? user.UserNameCn : user.UserNameEn;
                string name = WebUtility.HtmlEncode(rawName ?? string.Empty);

                string titleKey = user.Gender switch
                {
                    1 => $"{WorkflowLocalizationPrefix}.EmailNoticeGreetingTitleMale",
                    2 => $"{WorkflowLocalizationPrefix}.EmailNoticeGreetingTitleFemale",
                    _ => $"{WorkflowLocalizationPrefix}.EmailNoticeGreetingTitleDefault",
                };

                string title = _localization.ReturnMsg(titleKey, lang);
                string greeting = _localization.ReturnMsg($"{WorkflowLocalizationPrefix}.EmailNoticeGreetingTemplate", lang, name, title);
                string headerTitle = _localization.ReturnMsg($"{WorkflowLocalizationPrefix}.EmailNoticePendingTitle", lang);
                string subjectPrefix = headerTitle;
                string resultText = result == ReviewResult.Approve
                    ? _localization.ReturnMsg($"{WorkflowLocalizationPrefix}.EmailNoticeResultApprove", lang)
                    : _localization.ReturnMsg($"{WorkflowLocalizationPrefix}.EmailNoticeResultReject", lang);

                string formTypeName = lang == "zh-CN" ? formNotice.FormTypeNameCn : formNotice.FormTypeNameEn;
                string applicantUser = lang == "zh-CN" ? formNotice.ApplicantUserCn : formNotice.ApplicantUserEn;
                string currentStepName = lang == "zh-CN" ? formNotice.CurrentStepNameCn : formNotice.CurrentStepNameEn;

                string reviewUrl = BuildReviewUrl(_formNotice.BaseDomain, formNotice.ReviewPath, lang, tokens[user.UserId]);

                string body = template
                              .Replace("{{Title}}", WebUtility.HtmlEncode(headerTitle))
                              .Replace("{{Greeting}}", greeting)
                              .Replace("{{FormInfo}}", EncodeMessage("EmailNoticeFormInfo", lang))
                              .Replace("{{LabelFormNo}}", EncodeMessage("EmailNoticeLabelFormNo", lang))
                              .Replace("{{LabelFormType}}", EncodeMessage("EmailNoticeLabelFormType", lang))
                              .Replace("{{LabelApplicant}}", EncodeMessage("EmailNoticeLabelApplicant", lang))
                              .Replace("{{LabelResult}}", EncodeMessage("EmailNoticeLabelResult", lang))
                              .Replace("{{LabelComment}}", EncodeMessage("EmailNoticeLabelComment", lang))
                              .Replace("{{LabelStep}}", EncodeMessage("EmailNoticeLabelStep", lang))
                              .Replace("{{ResultText}}", WebUtility.HtmlEncode(resultText))
                              .Replace("{{BtnReview}}", EncodeMessage("EmailNoticeBtnReview", lang))
                              .Replace("{{BtnSignIn}}", EncodeMessage("EmailNoticeBtnSignIn", lang))
                              .Replace("{{ExpireHint}}", EncodeMessage("EmailNoticeExpireHint", lang))
                              .Replace("{{FooterText}}", EncodeMessage("EmailNoticeFooter", lang))
                              .Replace("{{FormNo}}", WebUtility.HtmlEncode(formNotice.FormNo ?? string.Empty))
                              .Replace("{{FormTypeName}}", WebUtility.HtmlEncode(formTypeName ?? string.Empty))
                              .Replace("{{ApplicantUser}}", WebUtility.HtmlEncode(applicantUser ?? string.Empty))
                              .Replace("{{Comment}}", WebUtility.HtmlEncode(formNotice.Comment ?? string.Empty))
                              .Replace("{{CurrentStepName}}", WebUtility.HtmlEncode(currentStepName ?? string.Empty))
                              .Replace("{{LoginUrl}}", _formNotice.LoginUrl)
                              .Replace("{{ReviewUrl}}", reviewUrl);

                messages.Add(new EmailMessage
                {
                    To = new List<string> { user.Email },
                    Subject = $"{subjectPrefix} {formNotice.FormNo} - {formTypeName}",
                    Body = body,
                });
            }

            return messages;
        }

        /// <summary>
        /// 生成核准完成邮件
        /// </summary>
        private async Task<List<EmailMessage>> BuildApplicantApprovedEmailsAsync(long formId)
        {
            DateTime now = DateTime.Now;
            string template = EmailTemplateLoader.GetApprovedNotice();

            var formNotice = await _db.Queryable<FormInstanceEntity>()
                                      .With(SqlWith.NoLock)
                                      .InnerJoin<FormTypeEntity>((instance, formType) => instance.FormTypeId == formType.FormTypeId)
                                      .InnerJoin<UserInfoEntity>((instance, formType, user) => instance.ApplicantUserId == user.UserId)
                                      .Where((instance, formType, user) => instance.FormId == formId)
                                      .Select((instance, formType, user) => new FormNoticeApprovedDto
                                      {
                                          FormId = instance.FormId,
                                          FormNo = instance.FormNo,
                                          FormTypeNameCn = formType.FormTypeNameCn,
                                          FormTypeNameEn = formType.FormTypeNameEn,
                                          ReviewPath = formType.ReviewPath,
                                          ViewPath = formType.ViewPath,
                                          UserId = user.UserId,
                                          UserNameCn = user.UserNameCn,
                                          UserNameEn = user.UserNameEn,
                                          Gender = user.Gender,
                                          Email = user.Email,
                                          IsRealtimeNotification = user.IsRealtimeNotification,
                                          NoticeLanguage = user.NoticeLanguage,
                                      }).FirstAsync();

            if (formNotice == null)
            {
                return new List<EmailMessage>();
            }

            long agentUserId = await _db.Queryable<UserAgentEntity>()
                                        .With(SqlWith.NoLock)
                                        .Where(agent => agent.SubstituteUserId == formNotice.UserId && agent.StartTime <= now && agent.EndTime >= now)
                                        .Select(agent => agent.AgentUserId)
                                        .FirstAsync();

            UserInfoEntity? recipient;

            if (agentUserId > 0)
            {
                recipient = await _db.Queryable<UserInfoEntity>()
                                     .With(SqlWith.NoLock)
                                     .Where(user => user.UserId == agentUserId && user.IsRealtimeNotification == 1 && !string.IsNullOrEmpty(user.Email))
                                     .FirstAsync();
            }
            else
            {
                if (formNotice.IsRealtimeNotification != 1 || string.IsNullOrWhiteSpace(formNotice.Email))
                {
                    return new List<EmailMessage>();
                }

                recipient = new UserInfoEntity
                {
                    UserId = formNotice.UserId,
                    UserNameCn = formNotice.UserNameCn,
                    UserNameEn = formNotice.UserNameEn,
                    Gender = formNotice.Gender,
                    Email = formNotice.Email,
                    NoticeLanguage = formNotice.NoticeLanguage,
                };
            }

            if (recipient == null)
            {
                return new List<EmailMessage>();
            }

            string token = GenerateSecureToken();

            await _db.Insertable(new FormNotifyTokenEntity
            {
                FormId = formNotice.FormId,
                ReviewUserId = recipient.UserId,
                Token = token,
                ExpirationTime = now.AddDays(15),
                CreatedDate = now,
            }).ExecuteCommandAsync();

            string lang = recipient.NoticeLanguage;
            string rawName = lang == "zh-CN"
                ? recipient.UserNameCn
                : recipient.UserNameEn;
            string name = WebUtility.HtmlEncode(rawName ?? string.Empty);

            string titleKey = recipient.Gender switch
            {
                1 => $"{WorkflowLocalizationPrefix}.EmailNoticeGreetingTitleMale",
                2 => $"{WorkflowLocalizationPrefix}.EmailNoticeGreetingTitleFemale",
                _ => $"{WorkflowLocalizationPrefix}.EmailNoticeGreetingTitleDefault",
            };

            string title = _localization.ReturnMsg(titleKey, lang);
            string greeting = _localization.ReturnMsg(
                $"{WorkflowLocalizationPrefix}.EmailNoticeGreetingTemplate",
                lang,
                name,
                title);

            string headerTitle = _localization.ReturnMsg(
                $"{WorkflowLocalizationPrefix}.EmailNoticeApprovedTitle",
                lang);
            string subjectPrefix = _localization.ReturnMsg(
                $"{WorkflowLocalizationPrefix}.EmailNoticeSubjectApproved",
                lang);
            string resultText = _localization.ReturnMsg(
                $"{WorkflowLocalizationPrefix}.EmailNoticeResultApproved",
                lang);
            string formTypeName = lang == "zh-CN"
                ? formNotice.FormTypeNameCn
                : formNotice.FormTypeNameEn;
            string viewUrl = BuildReviewUrl(
                _formNotice.BaseDomain,
                formNotice.ViewPath,
                lang,
                token);

            string body = template
                          .Replace("{{Title}}", WebUtility.HtmlEncode(headerTitle))
                          .Replace("{{Greeting}}", greeting)
                          .Replace("{{FormInfo}}", EncodeMessage("EmailNoticeFormInfo", lang))
                          .Replace("{{LabelFormNo}}", EncodeMessage("EmailNoticeLabelFormNo", lang))
                          .Replace("{{LabelFormType}}", EncodeMessage("EmailNoticeLabelFormType", lang))
                          .Replace("{{LabelResult}}", EncodeMessage("EmailNoticeLabelResult", lang))
                          .Replace("{{ResultText}}", WebUtility.HtmlEncode(resultText))
                          .Replace("{{BtnView}}", EncodeMessage("EmailNoticeBtnView", lang))
                          .Replace("{{BtnSignIn}}", EncodeMessage("EmailNoticeBtnSignIn", lang))
                          .Replace("{{ExpireHint}}", EncodeMessage("EmailNoticeExpireHint", lang))
                          .Replace("{{FooterText}}", EncodeMessage("EmailNoticeFooter", lang))
                          .Replace("{{FormNo}}", WebUtility.HtmlEncode(formNotice.FormNo ?? string.Empty))
                          .Replace("{{FormTypeName}}", WebUtility.HtmlEncode(formTypeName ?? string.Empty))
                          .Replace("{{LoginUrl}}", _formNotice.LoginUrl)
                          .Replace("{{ViewUrl}}", viewUrl);

            return new List<EmailMessage>
            {
                new()
                {
                    To = new List<string> { recipient.Email },
                    Subject = $"{subjectPrefix} {formNotice.FormNo} - {formTypeName}",
                    Body = body,
                },
            };
        }

        #endregion

        #region 工具

        private string EncodeMessage(string key, string lang) =>
            WebUtility.HtmlEncode(
                _localization.ReturnMsg(
                    $"{WorkflowLocalizationPrefix}.{key}",
                    lang));

        private static string GenerateSecureToken()
        {
            Span<byte> buffer = stackalloc byte[32];
            System.Security.Cryptography.RandomNumberGenerator.Fill(buffer);

            return Convert.ToBase64String(buffer)
                .Replace('+', '-')
                .Replace('/', '_')
                .TrimEnd('=');
        }

        private static string BuildReviewUrl(
            string baseDomain,
            string reviewPath,
            string noticeLanguage,
            string token) =>
            $"{baseDomain}{reviewPath}?lang={noticeLanguage}&token={Uri.EscapeDataString(token)}";

        #endregion
    }
}
