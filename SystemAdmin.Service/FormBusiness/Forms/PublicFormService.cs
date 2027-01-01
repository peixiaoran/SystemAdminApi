using Mapster;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SqlSugar;
using System.Net;
using System.Text;
using SystemAdmin.Common.EmailTemplates;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.FormOperate.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Dto;
using SystemAdmin.Model.FormBusiness.Forms.ContractReview.Commands;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Queries;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Upsert;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Dto;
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
    /// <summary>
    /// 表单公共操作服务类
    /// </summary>
    public class PublicFormService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<PublicFormService> _logger;
        private readonly JwtTokenService _jwt;
        private readonly SqlSugarScope _db;
        private readonly IEmailQueue _email;
        private readonly AppUrlOptions _formNotice;
        private readonly FileUploadOptions _attachmentUpload;
        private readonly IFileStorage _minioService;
        private readonly FormManager _formmanger;
        private readonly FormPermissionChecker _formchecker;
        private readonly IFormReviewAction _formction;
        private readonly IFormReviewFlow _formflow;
        private readonly ContractReviewService _contractReview;
        private readonly LocalizationService _localization;
        private readonly string _form = "FormBusiness.Forms";
        private const string WorkflowLocalizationPrefix = "FormBusiness.Workflow";

        public PublicFormService(CurrentUser loginuser, ILogger<PublicFormService> logger, SqlSugarScope db, IEmailQueue email, IOptions<AppUrlOptions> formNotice, IOptions<FileUploadOptions> attachmentUpload, IFileStorage minioService, JwtTokenService jwt, FormManager formmanger, FormPermissionChecker formchecker, IFormReviewAction formaction, IFormReviewFlow formflow, LocalizationService localization, ContractReviewService contractReview)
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
            _contractReview = contractReview;
            _localization = localization;
        }

        /// <summary>
        /// 查询表单通知Token信息
        /// </summary>
        public async Task<Result<FormNotifyReturnDto>> GetFormNotifyToken(HttpResponse httpResponse, string token)
        {
            var entity = await _formmanger.GetFormNotifyTokenWithUser(token);
            if (entity == null)
            {
                return Result<FormNotifyReturnDto>.Failure(_localization.ReturnMsg($"{_form}.NotCanView"), ResultStatus.Unauthorized);
            }
            if (entity.ExpirationTime <= DateTime.Now)
            {
                return Result<FormNotifyReturnDto>.Failure(_localization.ReturnMsg($"{_form}.TokenExpired"), ResultStatus.Unauthorized);
            }
            else
            {
                // 邮件登录不沿用之前账号的刷新令牌。
                _jwt.ClearRefreshTokenCookie(httpResponse);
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
        public async Task<Result<List<FormAttachmentDto>>> UploadAttachment(string formId, List<IFormFile> attachments)
        {
            if (attachments == null || attachments.Count == 0)
            {
                return Result<List<FormAttachmentDto>>.Failure(_localization.ReturnMsg($"{_form}.AttachmentNotNull"));
            }

            foreach (var attachment in attachments)
            {
                if (attachment == null || attachment.Length == 0)
                {
                    return Result<List<FormAttachmentDto>>.Failure(_localization.ReturnMsg($"{_form}.AttachmentNotNull"));
                }

                var attachmentExt = Path.GetExtension(attachment.FileName)?.ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(attachmentExt) || !_attachmentUpload.AllowExtensions.Contains(attachmentExt))
                {
                    return Result<List<FormAttachmentDto>>.Failure(_localization.ReturnMsg($"{_form}.AttachmentExtensionNotAllow"));
                }
            }

            var id = long.Parse(formId);
            var isContract = await _formmanger.GetFormPrefix(id) == "CRF";
            if (isContract && !await _contractReview.CanEditAttachments(id))
                return _formchecker.AccessDenied<List<FormAttachmentDto>>("Review");

            // 校验全部通过后再并发上传到 Minio，避免网络 I/O 逐个排队等待
            var uploadResults = await Task.WhenAll(attachments.Select(async attachment =>
            {
                using var stream = attachment.OpenReadStream();
                var attachmentPath = await _minioService.UploadFile(attachment.FileName, stream, attachment.ContentType);
                return (attachment, attachmentPath);
            }));

            var formAttachmentList = new List<FormAttachmentDto>();

            var saved = await _db.ExecuteInTranAsync(async () =>
            {
                if (isContract)
                {
                    await _formchecker.LockFormAsync(id);
                    if (!await _contractReview.CanEditAttachments(id)) return false;
                }
                foreach (var (attachment, attachmentPath) in uploadResults)
                {
                    int attachmentSizeKb = (int)(attachment.Length / 1024);

                    var attachmentItem = new FormAttachmentEntity
                    {
                        AttachmentId = SnowFlakeSingle.Instance.NextId(),
                        FormId = id,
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
                return true;
            });

            if (!saved)
            {
                foreach (var (_, path) in uploadResults) await _minioService.DeleteFile(path);
                return _formchecker.AccessDenied<List<FormAttachmentDto>>("Review");
            }

            return Result<List<FormAttachmentDto>>.Ok(formAttachmentList, _localization.ReturnMsg($"{_form}.UploadSuccess"));
        }

        /// <summary>
        /// 删除附件
        /// </summary>
        public async Task<Result<int>> DeleteAttachment(string attachmentId, string attachmentPath)
        {
            if (string.IsNullOrEmpty(attachmentId))
            {
                return Result<int>.Failure(_localization.ReturnMsg($"{_form}.AttachmentIdNotNull"));
            }

            var id = long.Parse(attachmentId);
            var file = await _db.Queryable<FormAttachmentEntity>().Where(a => a.AttachmentId == id).FirstAsync();
            if (file == null) return Result<int>.Failure(_localization.ReturnMsg($"{_form}.AttachmentIdNotNull"));
            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                if (await _formmanger.GetFormPrefix(file.FormId) == "CRF")
                {
                    await _formchecker.LockFormAsync(file.FormId);
                    if (!await _contractReview.CanEditAttachments(file.FormId))
                        throw new BusinessException(_localization.ReturnMsg($"{_form}.NotCanReview"), ResultStatus.FormReviewDenied);
                }
                var count = await _formmanger.DeleteAttachment(id);
                return new { count };
            });
            var count = txResult.count;

            if (count > 0) await _minioService.DeleteFile(file.AttachmentPath);
            return Result<int>.Ok(count, "");
        }

        #region 加审

        /// <summary>
        /// 部门树下拉
        /// </summary>
        public async Task<Result<List<DepartmentDropDto>>> GetDepartmentDrop()
        {
            var drop = await _formmanger.GetDepartmentDrop();
            return Result<List<DepartmentDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 查询加审用户分页
        /// </summary>
        public async Task<ResultPaged<AddReviewUserDto>> GetAddReviewUserPage(GetAddReviewUserPage getPage)
        {
            return await _formmanger.GetAddReviewUserPage(getPage);
        }

        /// <summary>
        /// 新增加审人
        /// </summary>
        public async Task<Result<int>> InsertFormAddReview(FormAddReviewUpsert upsert)
        {
            long formId = long.Parse(upsert.FormId);
            long userId = long.Parse(upsert.UserId);

            // 合同评审使用覆盖接口校验完整名单。
            if (await _formmanger.GetFormPrefix(formId) == "CRF")
                return Result<int>.Failure(_localization.ReturnMsg($"{_form}.ContractReviewersInvalid"));

            if (await _formmanger.IsAddReviewExist(formId, userId))
            {
                return Result<int>.Failure(_localization.ReturnMsg($"{_form}.AddReviewExist"));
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

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _formmanger.InsertAddReview(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_form}.AddReviewInsertSuccess"))
                    : Result<int>.Failure(_localization.ReturnMsg($"{_form}.AddReviewInsertFailed"));
        }

        /// <summary>
        /// 覆盖加审
        /// </summary>
        public async Task<Result<int>> UpdateFormAddReview(List<FormAddReviewUpsert> upserts)
        {
            if (upserts == null || upserts.Count == 0)
            {
                return Result<int>.Failure(_localization.ReturnMsg($"{_form}.AddReviewUpdateFailed"));
            }

            long formId = long.Parse(upserts[0].FormId);
            if (await _formmanger.GetFormPrefix(formId) == "CRF")
            {
                if (upserts.Any(item => item.FormId != upserts[0].FormId))
                    return Result<int>.Failure(_localization.ReturnMsg($"{_form}.ContractReviewersInvalid"));
                return await _contractReview.SaveContractReviewers(new ContractReviewSave
                {
                    FormId = upserts[0].FormId,
                    AddReview = upserts.Select(item => new ContractReviewer(item.UserId, item.SortOrder)).ToList()
                });
            }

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

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                int count = await _formmanger.UpdateAddReview(formId, entities);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_form}.AddReviewUpdateSuccess"))
                    : Result<int>.Failure(_localization.ReturnMsg($"{_form}.AddReviewUpdateFailed"));
        }

        /// <summary>
        /// 删除加审人
        /// </summary>
        public async Task<Result<int>> DeleteFormAddReview(string formId, string userId, int sortOrder)
        {
            long formIdValue = long.Parse(formId);
            long userIdValue = long.Parse(userId);
            if (await _formmanger.GetFormPrefix(formIdValue) == "CRF")
                return await _contractReview.SaveContractReviewers(new ContractReviewSave
                {
                    FormId = formId,
                    AddReview = []
                }, userId, sortOrder);

            var count = await _db.ExecuteInTranAsync(async () =>
            {
                var deleted = await _formmanger.DeleteAddReview(formIdValue, userIdValue, sortOrder);
                if (deleted == 0)
                {
                    throw new BusinessException(_localization.ReturnMsg($"{_form}.AddReviewNotFound"));
                }
                return deleted;
            });

            return Result<int>.Ok(count, _localization.ReturnMsg($"{_form}.AddReviewDeleteSuccess"));
        }

        #endregion

        /// <summary>
        /// 查询驳回步骤下拉
        /// </summary>
        public async Task<Result<List<RejectStepDrop>>> GetRejectStepDrop(string formId)
        {
            var drop = await _formflow.GetRejectStepDrop(long.Parse(formId));
            return Result<List<RejectStepDrop>>.Ok(drop);
        }

        /// <summary>
        /// 查询完整审批流程
        /// </summary>
        public async Task<Result<FormReview>> GetFullReviewFlow(string formId)
        {
            var fullflow = await _formflow.GetFullReviewFlow(long.Parse(formId));
            return Result<FormReview>.Ok(fullflow);
        }

        #region 核准与驳回

        /// <summary>
        /// 核准表单；成功且 Data=false 时需当前用户继续手动签核
        /// </summary>
        public async Task<Result<ReviewResultDto>> FromApprove(ApproveForm reviewForm) =>
            ToReviewResult(await ExecuteReviewAsync(
                reviewForm.FormId,
                reviewForm.StepId,
                ReviewResult.Approve,
                reviewForm.Comment,
                () => _formction.FromApprove(reviewForm)));

        /// <summary>
        /// 表单驳回
        /// </summary>
        public async Task<Result<ReviewResultDto>> FromReject(RejectForm rejectForm)
        {
            // 校验驳回步骤编号
            if (!long.TryParse(rejectForm.RejectStepId, out long rejectStepId))
            {
                return Result<ReviewResultDto>.Failure(_localization.ReturnMsg($"{_form}.RejectStepInvalid"));
            }

            return ToReviewResult(await ExecuteReviewAsync(
                rejectForm.FormId,
                rejectForm.StepId,
                ReviewResult.Reject,
                rejectForm.Comment,
                () => _formction.FromReject(rejectForm, rejectStepId),
                rejectStepId));
        }

        /// <summary>
        /// 仓储层 Data=false 转为 Automatic=0
        /// </summary>
        private static Result<ReviewResultDto> ToReviewResult(Result<bool> result)
        {
            if (!result.Succeeded)
            {
                return Result<ReviewResultDto>.Failure(result.Message ?? string.Empty, result.Status);
            }

            return Result<ReviewResultDto>.Ok(new ReviewResultDto
            {
                Success = true,
                Automatic = result.Data ? 1 : 0,
            }, result.Message);
        }


        /// <summary>
        /// 统一执行签核或驳回，传入页面步骤时校验重复操作
        /// </summary>
        private async Task<Result<bool>> ExecuteReviewAsync(string formId, string? pageStepId, ReviewResult operation, string? comment, Func<Task<Result<bool>>> reviewAction, long? rejectStepId = null)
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
                    reviewResult = Result<bool>.Failure(_localization.ReturnMsg($"{_form}.FormUnavailable"));
                    return;
                }

                // 作废会清空待签，须先于待签判断，否则会提示成"无权限"
                if (lockedForm.FormStatus == FormStatus.Voided.ToEnumString())
                {
                    reviewResult = Result<bool>.Failure(_localization.ReturnMsg($"{_form}.NotCanReviewClosed"));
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
                        var status = stepCheck == ReviewStepCheck.NoPermission ? ResultStatus.FormReviewDenied : ResultStatus.BusinessFailure;
                        reviewResult = Result<bool>.Failure(message, status);
                        return;
                    }

                    reviewStepPassed = true;
                }

                // 已批准的单据不再允许签核或驳回（终态先于待签判断，提示更准确）
                if (!CanBeReviewed(lockedForm.FormStatus))
                {
                    reviewResult = Result<bool>.Failure(_localization.ReturnMsg($"{_form}.NotCanReviewClosed"));
                    return;
                }

                // 页面步骤已判定放行时不必再查一次待签
                if (!reviewStepPassed && !await _formchecker.CanReview(formIdValue))
                {
                    reviewResult = _formchecker.AccessDenied<bool>("Review");
                    return;
                }

                if (await _formmanger.GetFormPrefix(formIdValue) == "CRF")
                {
                    reviewResult = await _contractReview.ValidateReview(formIdValue, lockedForm.ApplicantUserId,
                        lockedForm.CurrentStepId, comment, operation == ReviewResult.Reject);
                    if (!reviewResult.Succeeded) return;
                }

                if (operation == ReviewResult.Approve)
                {
                    originalStepId = lockedForm.CurrentStepId;
                }

                reviewResult = await reviewAction();
                if (!reviewResult.Succeeded)
                {
                    throw new BusinessException(reviewResult.Message ?? string.Empty, reviewResult.Status); // 触发自动回滚，结果已存入 reviewResult
                }
            });

            // 保留审批失败原因
            if (!reviewResult.Succeeded)
            {
                return reviewResult;
            }

            // 数据库异常（非业务异常）：交给全局异常中间件统一记录并返回脱敏响应
            if (!tranResult.IsSuccess && tranResult.ErrorException is not BusinessException)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(tranResult.ErrorException!).Throw();
            }

            // 事务后：发送邮件通知（失败不影响主流程）
            await SendReviewNotificationsAsync(formIdValue, operation, originalStepId, rejectStepId);

            return reviewResult;
        }

        /// <summary>
        /// 检查单据状态是否允许签核或驳回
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
                _logger.LogError(notificationException, "发送签核/驳回邮件通知失败. FormId={FormId}", formIdValue);
            }
        }

        /// <summary>
        /// 发送审批人员交接通知（交接双方各一封，含交接表单、代理和兼任关系）
        /// </summary>
        public async Task SendReviewHandoverNotificationsAsync(ReviewHandoverNoticeDto notice)
        {
            try
            {
                var now = DateTime.Now;
                var userIds = new[] { notice.SourceUserId, notice.TargetUserId, notice.OperationUserId }.Distinct().ToList();
                var users = await _db.Queryable<UserInfoEntity>()
                                     .With(SqlWith.NoLock)
                                     .Where(user => userIds.Contains(user.UserId))
                                     .ToListAsync();
                var userMap = users.ToDictionary(user => user.UserId);
                userMap.TryGetValue(notice.SourceUserId, out var sourceUser);
                userMap.TryGetValue(notice.TargetUserId, out var targetUser);
                userMap.TryGetValue(notice.OperationUserId, out var operationUser);

                var forms = await LoadHandoverNoticeFormsAsync(notice);
                var (agents, partTimes) = await LoadHandoverNoticeRelationsAsync(notice.SourceUserId, now);
                string template = EmailTemplateLoader.GetHandoverNotice();
                var messages = new List<EmailMessage>();

                foreach (long recipientId in new[] { notice.SourceUserId, notice.TargetUserId }.Distinct())
                {
                    if (!userMap.TryGetValue(recipientId, out var recipient) ||
                        recipient.IsEmployed != 1 || recipient.IsFreeze != 0 ||
                        recipient.IsRealtimeNotification != 1 || string.IsNullOrWhiteSpace(recipient.Email))
                    {
                        continue;
                    }

                    bool isTarget = recipientId == notice.TargetUserId;
                    string lang = string.IsNullOrWhiteSpace(recipient.NoticeLanguage) ? "zh-CN" : recipient.NoticeLanguage;
                    bool chinese = lang == "zh-CN";

                    string rawName = (chinese ? recipient.UserNameCn : recipient.UserNameEn) ?? string.Empty;
                    string name = WebUtility.HtmlEncode(rawName);

                    string titleKey = recipient.Gender switch
                    {
                        1 => $"{WorkflowLocalizationPrefix}.EmailNoticeGreetingTitleMale",
                        2 => $"{WorkflowLocalizationPrefix}.EmailNoticeGreetingTitleFemale",
                        _ => $"{WorkflowLocalizationPrefix}.EmailNoticeGreetingTitleDefault",
                    };

                    string greetingTitle = _localization.ReturnMsg(titleKey, lang);
                    string greeting = _localization.ReturnMsg($"{WorkflowLocalizationPrefix}.EmailNoticeGreetingTemplate", lang, name, greetingTitle);
                    string headerTitle = _localization.ReturnMsg($"{WorkflowLocalizationPrefix}.EmailHandoverTitle", lang);
                    string badgeText = _localization.ReturnMsg($"{WorkflowLocalizationPrefix}.{(isTarget ? "EmailHandoverBadgeTarget" : "EmailHandoverBadgeSource")}", lang);
                    UserInfoEntity? otherUser = isTarget ? sourceUser : targetUser;
                    string intro = _localization.ReturnMsg(
                        $"{WorkflowLocalizationPrefix}.{(isTarget ? "EmailHandoverIntroTarget" : "EmailHandoverIntroSource")}",
                        lang,
                        DisplayHandoverUser(otherUser, chinese));

                    string body = template
                                  .Replace("{{Title}}", WebUtility.HtmlEncode(headerTitle))
                                  .Replace("{{BadgeText}}", WebUtility.HtmlEncode(badgeText))
                                  .Replace("{{Greeting}}", greeting)
                                  .Replace("{{Intro}}", WebUtility.HtmlEncode(intro))
                                  .Replace("{{SummaryTitle}}", EncodeMessage("EmailHandoverSummaryTitle", lang))
                                  .Replace("{{SummaryRows}}", BuildHandoverSummaryRows(notice, sourceUser, targetUser, operationUser, chinese, lang))
                                  .Replace("{{FormsTitle}}", EncodeMessage("EmailHandoverFormsTitle", lang))
                                  .Replace("{{FormsTable}}", BuildHandoverFormsTable(forms, chinese, lang))
                                  .Replace("{{AgentTitle}}", EncodeMessage("EmailHandoverAgentTitle", lang))
                                  .Replace("{{AgentTable}}", BuildHandoverAgentTable(agents, chinese, lang))
                                  .Replace("{{PartTimeTitle}}", EncodeMessage("EmailHandoverPartTimeTitle", lang))
                                  .Replace("{{PartTimeTable}}", BuildHandoverPartTimeTable(partTimes, chinese, lang))
                                  .Replace("{{BtnSignIn}}", EncodeMessage("EmailNoticeBtnSignIn", lang))
                                  .Replace("{{LoginUrl}}", WebUtility.HtmlEncode(_formNotice.LoginUrl))
                                  .Replace("{{FooterText}}", EncodeMessage("EmailNoticeFooter", lang));

                    messages.Add(new EmailMessage
                    {
                        To = new List<string> { recipient.Email },
                        Subject = $"{headerTitle} {DisplayHandoverUser(sourceUser, chinese)} → {DisplayHandoverUser(targetUser, chinese)}",
                        Body = body,
                    });
                }

                if (messages.Count > 0)
                {
                    await _email.EnqueueAsync(messages);
                }
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "发送审批交接通知失败. SourceUserId={SourceUserId}, TargetUserId={TargetUserId}",
                    notice.SourceUserId, notice.TargetUserId);
            }
        }

        /// <summary>
        /// 查询交接通知中的表单信息
        /// </summary>
        private async Task<List<HandoverNoticeForm>> LoadHandoverNoticeFormsAsync(ReviewHandoverNoticeDto notice)
        {
            var forms = new List<HandoverNoticeForm>();
            var keys = notice.Tasks.DistinctBy(key => (key.FormId, key.StepId))
                                .OrderBy(key => key.FormId)
                                .ThenBy(key => key.StepId)
                                .ToList();
            if (keys.Count == 0) return forms;

            var formIds = keys.Select(key => key.FormId).Distinct().ToList();
            var stepIds = keys.Select(key => key.StepId).Distinct().ToList();
            var formRows = await _db.Queryable<FormInstanceEntity>()
                                    .With(SqlWith.NoLock)
                                    .InnerJoin<FormTypeEntity>((instance, type) => instance.FormTypeId == type.FormTypeId)
                                    .LeftJoin<UserInfoEntity>((instance, type, applicant) => instance.ApplicantUserId == applicant.UserId)
                                    .Where((instance, type, applicant) => formIds.Contains(instance.FormId))
                                    .Select((instance, type, applicant) => new
                                    {
                                        instance.FormId,
                                        instance.FormNo,
                                        type.FormTypeNameCn,
                                        type.FormTypeNameEn,
                                        ApplicantNameCn = applicant.UserNameCn,
                                        ApplicantNameEn = applicant.UserNameEn
                                    }).ToListAsync();
            var stepRows = await _db.Queryable<WorkflowStepEntity>()
                                    .With(SqlWith.NoLock)
                                    .Where(step => stepIds.Contains(step.StepId))
                                    .Select(step => new { step.StepId, step.StepNameCn, step.StepNameEn })
                                    .ToListAsync();
            var formMap = formRows.ToDictionary(row => row.FormId);
            var stepMap = stepRows.ToDictionary(row => row.StepId);

            foreach (var key in keys)
            {
                formMap.TryGetValue(key.FormId, out var form);
                stepMap.TryGetValue(key.StepId, out var step);
                forms.Add(new HandoverNoticeForm
                {
                    FormNo = form?.FormNo ?? string.Empty,
                    FormTypeNameCn = form?.FormTypeNameCn ?? string.Empty,
                    FormTypeNameEn = form?.FormTypeNameEn ?? string.Empty,
                    ApplicantNameCn = form?.ApplicantNameCn ?? string.Empty,
                    ApplicantNameEn = form?.ApplicantNameEn ?? string.Empty,
                    StepNameCn = step?.StepNameCn ?? string.Empty,
                    StepNameEn = step?.StepNameEn ?? string.Empty
                });
            }

            return forms;
        }

        /// <summary>
        /// 查询交出人当前有效的代理和兼任关系
        /// </summary>
        private async Task<(List<HandoverNoticeAgent> Agents, List<HandoverNoticePartTime> PartTimes)>
            LoadHandoverNoticeRelationsAsync(long sourceUserId, DateTime now)
        {
            var agentRows = await _db.Queryable<UserAgentEntity>()
                                     .With(SqlWith.NoLock)
                                     .Where(agent => (agent.SubstituteUserId == sourceUserId || agent.AgentUserId == sourceUserId) &&
                                         agent.StartTime < agent.EndTime && agent.EndTime > now)
                                     .OrderBy(agent => agent.StartTime)
                                     .ToListAsync();
            var otherIds = agentRows
                .Select(agent => agent.SubstituteUserId == sourceUserId ? agent.AgentUserId : agent.SubstituteUserId)
                .Where(id => id != sourceUserId)
                .Distinct()
                .ToList();
            var otherUsers = otherIds.Count == 0
                ? new List<UserInfoEntity>()
                : await _db.Queryable<UserInfoEntity>()
                           .With(SqlWith.NoLock)
                           .Where(user => otherIds.Contains(user.UserId))
                           .ToListAsync();
            var otherMap = otherUsers.ToDictionary(user => user.UserId);

            var agents = new List<HandoverNoticeAgent>();
            foreach (var agent in agentRows)
            {
                bool passive = agent.SubstituteUserId == sourceUserId;
                long otherId = passive ? agent.AgentUserId : agent.SubstituteUserId;
                if (otherId == sourceUserId) continue;
                otherMap.TryGetValue(otherId, out var other);
                agents.Add(new HandoverNoticeAgent
                {
                    Passive = passive,
                    UserNo = other?.UserNo ?? string.Empty,
                    UserNameCn = other?.UserNameCn ?? string.Empty,
                    UserNameEn = other?.UserNameEn ?? string.Empty,
                    StartTime = agent.StartTime,
                    EndTime = agent.EndTime
                });
            }

            var partTimes = await _db.Queryable<UserPartTimeEntity>()
                                     .With(SqlWith.NoLock)
                                     .InnerJoin<DepartmentInfoEntity>((partTime, dept) => partTime.PartTimeDeptId == dept.DepartmentId)
                                     .InnerJoin<PositionInfoEntity>((partTime, dept, position) => partTime.PartTimePositionId == position.PositionId)
                                     .Where((partTime, dept, position) => partTime.UserId == sourceUserId &&
                                         partTime.StartTime < partTime.EndTime && partTime.EndTime > now)
                                     .OrderBy((partTime, dept, position) => partTime.StartTime)
                                     .Select((partTime, dept, position) => new HandoverNoticePartTime
                                     {
                                         DepartmentNameCn = dept.DepartmentNameCn,
                                         DepartmentNameEn = dept.DepartmentNameEn,
                                         PositionNameCn = position.PositionNameCn,
                                         PositionNameEn = position.PositionNameEn,
                                         StartTime = partTime.StartTime,
                                         EndTime = partTime.EndTime
                                     }).ToListAsync();

            return (agents, partTimes);
        }

        /// <summary>
        /// 用户展示名：工号 姓名
        /// </summary>
        private static string DisplayHandoverUser(UserInfoEntity? user, bool chinese)
        {
            if (user == null) return string.Empty;
            string name = (chinese ? user.UserNameCn : user.UserNameEn) ?? string.Empty;
            return $"{user.UserNo} {name}".Trim();
        }

        /// <summary>
        /// 生成交接信息表格行
        /// </summary>
        private string BuildHandoverSummaryRows(ReviewHandoverNoticeDto notice, UserInfoEntity? source, UserInfoEntity? target,
            UserInfoEntity? operation, bool chinese, string lang)
        {
            string kindName = EncodeMessage("EmailHandoverKindPending", lang);
            string timeText = WebUtility.HtmlEncode(notice.HandoverDate.ToString("yyyy-MM-dd HH:mm"));
            string sourceText = WebUtility.HtmlEncode(DisplayHandoverUser(source, chinese));
            string targetText = WebUtility.HtmlEncode(DisplayHandoverUser(target, chinese));
            string operationText = WebUtility.HtmlEncode(DisplayHandoverUser(operation, chinese));

            string cell(string labelKey, string value) =>
                $"<td width=\"50%\" style=\"width:50%;padding:9px 14px;vertical-align:top;\"><div style=\"font-size:12px;color:#909399;line-height:1.5;\">{EncodeMessage(labelKey, lang)}</div><div style=\"padding-top:2px;font-size:14px;color:#303133;font-weight:500;line-height:1.5;word-break:break-word;\">{value}</div></td>";
            const string divider = "<tr><td colspan=\"2\" style=\"height:1px;background-color:#eef2f7;font-size:0;line-height:0;\">&nbsp;</td></tr>";

            return $"<tr>{cell("EmailHandoverLabelKind", kindName)}{cell("EmailHandoverLabelTime", timeText)}</tr>{divider}" +
                   $"<tr>{cell("EmailHandoverLabelSource", sourceText)}{cell("EmailHandoverLabelTarget", targetText)}</tr>{divider}" +
                   $"<tr>{cell("EmailHandoverLabelOperator", operationText)}{cell("EmailHandoverLabelCount", notice.AffectedCount.ToString())}</tr>";
        }

        /// <summary>
        /// 生成交接表单表格
        /// </summary>
        private string BuildHandoverFormsTable(List<HandoverNoticeForm> forms, bool chinese, string lang)
        {
            const string tableStyle = "width:100%;border-collapse:collapse;background-color:#ffffff;border:1px solid #eef2f7;";
            const string thStyle = "padding:8px 10px;text-align:left;font-size:12px;font-weight:600;color:#909399;background-color:#f8fafc;border-bottom:1px solid #eef2f7;";
            const string tdStyle = "padding:8px 10px;font-size:13px;color:#303133;border-bottom:1px solid #eef2f7;word-break:break-word;";

            var sb = new StringBuilder();
            sb.Append($"<table role=\"presentation\" width=\"100%\" border=\"0\" cellspacing=\"0\" cellpadding=\"0\" style=\"{tableStyle}\"><tr>");
            sb.Append($"<th style=\"{thStyle}\">{EncodeMessage("EmailHandoverLabelFormNo", lang)}</th>");
            sb.Append($"<th style=\"{thStyle}\">{EncodeMessage("EmailHandoverLabelFormType", lang)}</th>");
            sb.Append($"<th style=\"{thStyle}\">{EncodeMessage("EmailHandoverLabelApplicant", lang)}</th>");
            sb.Append($"<th style=\"{thStyle}\">{EncodeMessage("EmailHandoverLabelStep", lang)}</th>");
            sb.Append("</tr>");

            if (forms.Count == 0)
            {
                sb.Append($"<tr><td colspan=\"4\" style=\"{tdStyle}color:#909399;\">{EncodeMessage("EmailHandoverEmpty", lang)}</td></tr>");
            }
            else
            {
                foreach (var form in forms)
                {
                    sb.Append("<tr>");
                    sb.Append($"<td style=\"{tdStyle}\">{WebUtility.HtmlEncode(form.FormNo)}</td>");
                    sb.Append($"<td style=\"{tdStyle}\">{WebUtility.HtmlEncode(chinese ? form.FormTypeNameCn : form.FormTypeNameEn)}</td>");
                    sb.Append($"<td style=\"{tdStyle}\">{WebUtility.HtmlEncode(chinese ? form.ApplicantNameCn : form.ApplicantNameEn)}</td>");
                    sb.Append($"<td style=\"{tdStyle}\">{WebUtility.HtmlEncode(chinese ? form.StepNameCn : form.StepNameEn)}</td>");
                    sb.Append("</tr>");
                }
            }
            sb.Append("</table>");
            return sb.ToString();
        }

        /// <summary>
        /// 生成代理关系表格
        /// </summary>
        private string BuildHandoverAgentTable(List<HandoverNoticeAgent> agents, bool chinese, string lang)
        {
            const string tableStyle = "width:100%;border-collapse:collapse;background-color:#ffffff;border:1px solid #eef2f7;";
            const string thStyle = "padding:8px 10px;text-align:left;font-size:12px;font-weight:600;color:#909399;background-color:#f8fafc;border-bottom:1px solid #eef2f7;";
            const string tdStyle = "padding:8px 10px;font-size:13px;color:#303133;border-bottom:1px solid #eef2f7;word-break:break-word;";

            var sb = new StringBuilder();
            sb.Append($"<table role=\"presentation\" width=\"100%\" border=\"0\" cellspacing=\"0\" cellpadding=\"0\" style=\"{tableStyle}\"><tr>");
            sb.Append($"<th style=\"{thStyle}\">{EncodeMessage("EmailHandoverLabelRelation", lang)}</th>");
            sb.Append($"<th style=\"{thStyle}\">{EncodeMessage("EmailHandoverLabelUser", lang)}</th>");
            sb.Append($"<th style=\"{thStyle}\">{EncodeMessage("EmailHandoverLabelPeriod", lang)}</th>");
            sb.Append("</tr>");

            if (agents.Count == 0)
            {
                sb.Append($"<tr><td colspan=\"3\" style=\"{tdStyle}color:#909399;\">{EncodeMessage("EmailHandoverEmpty", lang)}</td></tr>");
            }
            else
            {
                foreach (var agent in agents)
                {
                    string otherName = chinese ? agent.UserNameCn : agent.UserNameEn;
                    string other = $"{agent.UserNo} {otherName}".Trim();
                    string relationKey = agent.Passive ? "EmailHandoverAgentPassive" : "EmailHandoverAgentProactive";
                    string relation = _localization.ReturnMsg($"{WorkflowLocalizationPrefix}.{relationKey}", lang, other);
                    sb.Append($"<tr><td style=\"{tdStyle}\">{WebUtility.HtmlEncode(relation)}</td>");
                    sb.Append($"<td style=\"{tdStyle}\">{WebUtility.HtmlEncode(other)}</td>");
                    sb.Append($"<td style=\"{tdStyle}\">{FormatHandoverPeriod(agent.StartTime, agent.EndTime)}</td></tr>");
                }
            }
            sb.Append("</table>");
            return sb.ToString();
        }

        /// <summary>
        /// 生成兼任关系表格
        /// </summary>
        private string BuildHandoverPartTimeTable(List<HandoverNoticePartTime> partTimes, bool chinese, string lang)
        {
            const string tableStyle = "width:100%;border-collapse:collapse;background-color:#ffffff;border:1px solid #eef2f7;";
            const string thStyle = "padding:8px 10px;text-align:left;font-size:12px;font-weight:600;color:#909399;background-color:#f8fafc;border-bottom:1px solid #eef2f7;";
            const string tdStyle = "padding:8px 10px;font-size:13px;color:#303133;border-bottom:1px solid #eef2f7;word-break:break-word;";

            var sb = new StringBuilder();
            sb.Append($"<table role=\"presentation\" width=\"100%\" border=\"0\" cellspacing=\"0\" cellpadding=\"0\" style=\"{tableStyle}\"><tr>");
            sb.Append($"<th style=\"{thStyle}\">{EncodeMessage("EmailHandoverLabelDepartment", lang)}</th>");
            sb.Append($"<th style=\"{thStyle}\">{EncodeMessage("EmailHandoverLabelPosition", lang)}</th>");
            sb.Append($"<th style=\"{thStyle}\">{EncodeMessage("EmailHandoverLabelPeriod", lang)}</th>");
            sb.Append("</tr>");

            if (partTimes.Count == 0)
            {
                sb.Append($"<tr><td colspan=\"3\" style=\"{tdStyle}color:#909399;\">{EncodeMessage("EmailHandoverEmpty", lang)}</td></tr>");
            }
            else
            {
                foreach (var partTime in partTimes)
                {
                    string department = chinese ? partTime.DepartmentNameCn : partTime.DepartmentNameEn;
                    string position = chinese ? partTime.PositionNameCn : partTime.PositionNameEn;
                    sb.Append($"<tr><td style=\"{tdStyle}\">{WebUtility.HtmlEncode(department)}</td>");
                    sb.Append($"<td style=\"{tdStyle}\">{WebUtility.HtmlEncode(position)}</td>");
                    sb.Append($"<td style=\"{tdStyle}\">{FormatHandoverPeriod(partTime.StartTime, partTime.EndTime)}</td></tr>");
                }
            }
            sb.Append("</table>");
            return sb.ToString();
        }

        private static string FormatHandoverPeriod(DateTime start, DateTime end) =>
            $"{start:yyyy-MM-dd} ~ {end:yyyy-MM-dd}";

        /// <summary>
        /// 交接通知单据信息
        /// </summary>
        private sealed class HandoverNoticeForm
        {
            public string FormNo { get; set; } = string.Empty;
            public string FormTypeNameCn { get; set; } = string.Empty;
            public string FormTypeNameEn { get; set; } = string.Empty;
            public string ApplicantNameCn { get; set; } = string.Empty;
            public string ApplicantNameEn { get; set; } = string.Empty;
            public string StepNameCn { get; set; } = string.Empty;
            public string StepNameEn { get; set; } = string.Empty;
        }

        /// <summary>
        /// 交接通知代理信息
        /// </summary>
        private sealed class HandoverNoticeAgent
        {
            public bool Passive { get; set; }
            public string UserNo { get; set; } = string.Empty;
            public string UserNameCn { get; set; } = string.Empty;
            public string UserNameEn { get; set; } = string.Empty;
            public DateTime StartTime { get; set; }
            public DateTime EndTime { get; set; }
        }

        /// <summary>
        /// 交接通知兼任信息
        /// </summary>
        private sealed class HandoverNoticePartTime
        {
            public string DepartmentNameCn { get; set; } = string.Empty;
            public string DepartmentNameEn { get; set; } = string.Empty;
            public string PositionNameCn { get; set; } = string.Empty;
            public string PositionNameEn { get; set; } = string.Empty;
            public DateTime StartTime { get; set; }
            public DateTime EndTime { get; set; }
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
                                      .Where((instance, formType, applicant, record, step) => instance.FormId == formId && instance.CurrentStepId == stepId)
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

            if (formNotice == null) return new List<EmailMessage>();

            List<long> pendingUserIds = await _db.Queryable<PendingReviewEntity>()
                                                 .With(SqlWith.NoLock)
                                                 .Where(pending =>
                                                     pending.FormId == formId &&
                                                     pending.StepId == stepId)
                                                 .Select(pending => pending.ReviewUserId)
                                                 .ToListAsync();

            if (pendingUserIds.Count == 0) return new List<EmailMessage>();

            var agentRows = await _db.Queryable<UserAgentEntity>()
                                     .With(SqlWith.NoLock)
                                     .InnerJoin<UserInfoEntity>((agent, user) => agent.AgentUserId == user.UserId)
                                     .Where((agent, user) =>
                                         pendingUserIds.Contains(agent.SubstituteUserId) &&
                                         agent.StartTime <= now &&
                                         now < agent.EndTime && user.IsEmployed == 1 && user.IsFreeze == 0)
                                     .Select((agent, user) => new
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
                                    .Where(user => notifyUserIds.Contains(user.UserId) && user.IsEmployed == 1 && user.IsFreeze == 0 && user.IsRealtimeNotification == 1 && !string.IsNullOrEmpty(user.Email))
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
                              .Replace("{{LoginUrl}}", WebUtility.HtmlEncode(_formNotice.LoginUrl))
                              .Replace("{{ReviewUrl}}", WebUtility.HtmlEncode(reviewUrl));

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
                                        .Where(agent => agent.SubstituteUserId == formNotice.UserId && agent.StartTime <= now && agent.EndTime > now)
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
                          .Replace("{{LabelApplicant}}", EncodeMessage("EmailNoticeLabelApplicant", lang))
                          .Replace("{{LabelResult}}", EncodeMessage("EmailNoticeLabelResult", lang))
                          .Replace("{{ResultText}}", WebUtility.HtmlEncode(resultText))
                          .Replace("{{BtnView}}", EncodeMessage("EmailNoticeBtnView", lang))
                          .Replace("{{BtnSignIn}}", EncodeMessage("EmailNoticeBtnSignIn", lang))
                          .Replace("{{ExpireHint}}", EncodeMessage("EmailNoticeExpireHint", lang))
                          .Replace("{{FooterText}}", EncodeMessage("EmailNoticeFooter", lang))
                          .Replace("{{FormNo}}", WebUtility.HtmlEncode(formNotice.FormNo ?? string.Empty))
                          .Replace("{{FormTypeName}}", WebUtility.HtmlEncode(formTypeName ?? string.Empty))
                          .Replace("{{ApplicantUser}}", WebUtility.HtmlEncode((lang == "zh-CN" ? formNotice.UserNameCn : formNotice.UserNameEn) ?? string.Empty))
                          .Replace("{{LoginUrl}}", WebUtility.HtmlEncode(_formNotice.LoginUrl))
                          .Replace("{{ViewUrl}}", WebUtility.HtmlEncode(viewUrl));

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
            $"{baseDomain}{reviewPath}?lang={Uri.EscapeDataString(Language.NormalizeNoticeLanguage(noticeLanguage))}&token={Uri.EscapeDataString(token)}";

        #endregion
    }
}
