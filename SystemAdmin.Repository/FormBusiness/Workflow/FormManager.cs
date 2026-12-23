using Mapster;
using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormAudit.Entity;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.FormOperate.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Dto;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Queries;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewAction.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 表单基础
    /// </summary>
    public class FormManager
    {
        private readonly CurrentUser _loginuser;
        private readonly SqlSugarScope _db;
        private readonly Language _lang;
        private readonly LocalizationService _localization;
        private readonly WorkflowRuleConditions _workflowRuleConditions;

        public FormManager(CurrentUser loginuser, SqlSugarScope db, Language lang, WorkflowRuleConditions workflowRuleConditions, LocalizationService localization)
        {
            _loginuser = loginuser;
            _db = db;
            _lang = lang;
            _localization = localization;
            _workflowRuleConditions = workflowRuleConditions;
        }

        /// <summary>
        /// 查询表单通知Token信息
        /// </summary>
        public async Task<FormNotifyUserDto> GetFormNotifyTokenWithUser(string tokenValue)
        {
            return await _db.Queryable<FormNotifyTokenEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<UserInfoEntity>((token, user) => token.ReviewUserId == user.UserId)
                            .Where((token, user) => token.Token == tokenValue)
                            .Select((token, user) => new FormNotifyUserDto
                            {
                                user = user,
                                FormId = token.FormId,
                                ExpirationTime = token.ExpirationTime
                            }).FirstAsync();
        }

        /// <summary>
        /// 查询表单前缀（表单类别上的前缀，用于分发到对应业务表单）
        /// </summary>
        public async Task<string> GetFormPrefix(long formId)
        {
            return await _db.Queryable<FormInstanceEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<FormTypeEntity>((instance, formtype) => instance.FormTypeId == formtype.FormTypeId)
                            .Where((instance, formtype) => instance.FormId == formId)
                            .Select((instance, formtype) => formtype.Prefix)
                            .FirstAsync();
        }

        /// <summary>
        /// 初始化表单
        /// </summary>
        public async Task<string> InitFormInstance(long formTypeId)
        {
            await ReviewTaskLock.AcquireAsync(_db, _localization);
            var now = DateTime.Now;
            var ym = now.ToString("yyyyMM");
            var formId = SnowFlakeSingle.Instance.NextId();

            // 同类型同月份并发生成单号时串行，事务提交或回滚时自动释放
            await LockFormSequenceAsync(formTypeId, ym);

            var prefix = await _db.Queryable<FormTypeEntity>()
                                  .With(SqlWith.NoLock)
                                  .Where(formtype => formtype.FormTypeId == formTypeId)
                                  .Select(formtype => formtype.Prefix)
                                  .FirstAsync();

            long? startStepId = await _db.Queryable<WorkflowStepEntity>()
                                         .With(SqlWith.NoLock)
                                         .Where(step => step.FormTypeId == formTypeId && step.IsStartStep == 1)
                                         .Select(step => (long?)step.StepId)
                                         .FirstAsync();

            var sequence = await _db.Queryable<FormSequenceEntity>()
                                    .Where(sequence => sequence.FormTypeId == formTypeId && sequence.Ym == ym)
                                    .FirstAsync();

            int nextNo;

            if (sequence == null)
            {
                nextNo = 1;

                await _db.Insertable(new FormSequenceEntity
                {
                    FormTypeId = formTypeId,
                    Ym = ym,
                    Total = nextNo,
                    CreatedBy = _loginuser.UserId,
                    CreatedDate = now
                }).ExecuteCommandAsync();
            }
            else
            {
                nextNo = sequence.Total + 1;

                await _db.Updateable<FormSequenceEntity>()
                         .SetColumns(s => new FormSequenceEntity
                         {
                             Total = nextNo,
                             ModifiedBy = _loginuser.UserId,
                             ModifiedDate = now
                         }).Where(s => s.FormTypeId == formTypeId && s.Ym == ym)
                         .ExecuteCommandAsync();
            }

            var formNo = $"{prefix}-{ym}{nextNo:D4}";

            await _db.Insertable(new FormInstanceEntity
            {
                FormId = formId,
                FormTypeId = formTypeId,
                FormNo = formNo,
                FormStatus = FormStatus.PendingSubmit.ToEnumString(),
                ApplicantUserId = _loginuser.UserId,
                ApplicantDate = DateOnly.FromDateTime(now),
                RuleId = null,
                CurrentStepId = startStepId,
                CreatedBy = _loginuser.UserId,
                CreatedDate = now
            }).ExecuteCommandAsync();

            await _db.Insertable(new PendingReviewEntity
            {
                FormId = formId,
                StepId = startStepId,
                AppointmentType = AppointmentType.Actual.ToEnumString(),
                ReviewUserId = _loginuser.UserId
            }).ExecuteCommandAsync();

            return formId.ToString();
        }

        /// <summary>
        /// 单号计数加事务级排他锁（须在事务内调用）
        /// </summary>
        private async Task LockFormSequenceAsync(long formTypeId, string ym)
        {
            // 返回值 >= 0 表示已获得锁
            var code = await _db.Ado.GetIntAsync(
                "DECLARE @code INT; EXEC @code = sp_getapplock @Resource = @Resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = @Timeout; SELECT @code;",
                new SugarParameter("@Resource", $"FormSequence:{formTypeId}:{ym}"),
                new SugarParameter("@Timeout", 10000));

            if (code < 0)
            {
                throw new InvalidOperationException("单号生成繁忙，请稍后重试");
            }
        }

        /// <summary>
        /// 匹配工作流规则
        /// </summary>
        public async Task<long?> MatchWorkflowRule(long formId)
        {
            // 表单类别、申请人职级、申请日期（申请日期需在规则生效区间内）
            var formInfo = await _db.Queryable<FormInstanceEntity>()
                                    .With(SqlWith.NoLock)
                                    .InnerJoin<UserInfoEntity>((instance, user) => instance.ApplicantUserId == user.UserId)
                                    .Where((instance, user) => instance.FormId == formId)
                                    .Select((instance, user) => new
                                    {
                                        instance.FormTypeId,
                                        instance.ApplicantDate,
                                        user.PositionId
                                    }).FirstAsync();

            var formTypeId = formInfo.FormTypeId;
            var applicantDate = formInfo.ApplicantDate;
            var appPositionId = formInfo.PositionId;

            var ruleList = await _db.Queryable<WorkflowRuleEntity>()
                                    .With(SqlWith.NoLock)
                                    .Where(rule => rule.FormTypeId == formTypeId
                                                && rule.EffectiveStartDate <= applicantDate
                                                && (rule.EffectiveEndDate == null || rule.EffectiveEndDate >= applicantDate))
                                    .OrderBy(rule => rule.SortOrder)
                                    .ToListAsync();

            // 没有匹配到规则时保持 null
            long? ruleId = null;

            // 优先级1：职级Id、导向都不为 null —— 职级要匹配，导向条件也要成立
            foreach (var rule in ruleList.Where(rule => rule.PositionId != null
                                                     && !string.IsNullOrWhiteSpace(rule.Guidance)
                                                     && rule.PositionId == appPositionId))
            {
                if (await _workflowRuleConditions.Resolve(rule.Guidance!, formId))
                {
                    ruleId = rule.RuleId;
                    break;
                }
            }

            // 优先级2：职级Id 不为 null、导向为 null —— 只判断职级
            if (ruleId == null)
            {
                ruleId = ruleList.FirstOrDefault(rule => rule.PositionId != null
                                                      && string.IsNullOrWhiteSpace(rule.Guidance)
                                                      && rule.PositionId == appPositionId)?.RuleId;
            }

            // 优先级3：职级Id、导向都为 null —— 默认规则
            if (ruleId == null)
            {
                ruleId = ruleList.FirstOrDefault(rule => rule.PositionId == null
                                                      && string.IsNullOrWhiteSpace(rule.Guidance))?.RuleId;
            }

            await _db.Updateable<FormInstanceEntity>()
                     .SetColumns(instance => new FormInstanceEntity
                     {
                         RuleId = ruleId
                     }).Where(instance => instance.FormId == formId)
                     .ExecuteCommandAsync();

            return ruleId;
        }

        /// <summary>
        /// 保存表单实例
        /// </summary>
        public async Task<int> SaveFormInstance(long formId)
        {
            // 每次保存都重新匹配工作流规则
            await MatchWorkflowRule(formId);

            return await _db.Updateable<FormInstanceEntity>()
                            .SetColumns(f => new FormInstanceEntity
                            {
                                ModifiedBy = _loginuser.UserId,
                                ModifiedDate = DateTime.Now
                            }).Where(instance => instance.FormId == formId)
                            .ExecuteCommandAsync();
        }

        /// <summary>
        /// 保存表单检索文本（按 FormId 新增或修改）
        /// </summary>
        /// <param name="formId">表单Id</param>
        /// <param name="detailValues">明细表字段值</param>
        /// <param name="dictionaries">关联字典的字段：(DicType, DicCode)，会换成 DicNameCn / DicNameEn 后写入</param>
        public async Task<int> SaveFormSearch(long formId, List<string?> detailValues, List<(string DicType, string? DicCode)>? dictionaries = null)
        {
            var texts = detailValues.ToList();

            var dicRefs = (dictionaries ?? [])
                          .Where(dic => !string.IsNullOrWhiteSpace(dic.DicCode))
                          .ToList();
            if (dicRefs.Count > 0)
            {
                var dicTypes = dicRefs.Select(dic => dic.DicType).Distinct().ToList();
                var dicList = await _db.Queryable<DictionaryInfoEntity>()
                                       .With(SqlWith.NoLock)
                                       .Where(dic => dicTypes.Contains(dic.DicType))
                                       .ToListAsync();

                foreach (var (dicType, dicCode) in dicRefs)
                {
                    var matched = dicList.FirstOrDefault(dic => dic.DicType == dicType && dic.DicCode == dicCode);
                    texts.Add(matched?.DicNameCn);
                    texts.Add(matched?.DicNameEn);
                }
            }

            return await _db.Storageable(new FormSearchEntity
            {
                FormId = formId,
                FormText = await BuildFormText(formId),
                DetailText = JoinText(texts),
                AttachmentText = await BuildAttachmentText(formId),
                AddReviewText = await BuildAddReviewText(formId),
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = DateTime.Now
            }).ExecuteCommandAsync();
        }

        /// <summary>
        /// 附件变更后刷新附件检索文本
        /// </summary>
        public async Task<int> RefreshAttachmentText(long formId)
        {
            return await RefreshSearchText(formId, attachmentText: await BuildAttachmentText(formId));
        }

        /// <summary>
        /// 加审人变更后刷新加审人检索文本
        /// </summary>
        public async Task<int> RefreshAddReviewText(long formId)
        {
            return await RefreshSearchText(formId, addReviewText: await BuildAddReviewText(formId));
        }

        /// <summary>
        /// 只更新传入的检索列；表单还没有检索记录时插入一条，明细文本留空等业务保存时补齐
        /// </summary>
        private async Task<int> RefreshSearchText(long formId, string? attachmentText = null, string? addReviewText = null)
        {
            var count = await _db.Updateable<FormSearchEntity>()
                                 .SetColumns(search => new FormSearchEntity
                                 {
                                     ModifiedBy = _loginuser.UserId,
                                     ModifiedDate = DateTime.Now
                                 })
                                 .SetColumnsIF(attachmentText != null, search => new FormSearchEntity { AttachmentText = attachmentText! })
                                 .SetColumnsIF(addReviewText != null, search => new FormSearchEntity { AddReviewText = addReviewText! })
                                 .Where(search => search.FormId == formId)
                                 .ExecuteCommandAsync();
            if (count > 0)
            {
                return count;
            }

            return await _db.Insertable(new FormSearchEntity
            {
                FormId = formId,
                FormText = await BuildFormText(formId),
                DetailText = string.Empty,
                AttachmentText = attachmentText ?? await BuildAttachmentText(formId),
                AddReviewText = addReviewText ?? await BuildAddReviewText(formId),
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = DateTime.Now
            }).ExecuteCommandAsync();
        }

        /// <summary>
        /// 标准表检索文本：单号、申请日期、申请人工号/姓名、部门
        /// </summary>
        private async Task<string> BuildFormText(long formId)
        {
            var form = await _db.Queryable<FormInstanceEntity>()
                                .With(SqlWith.NoLock)
                                .InnerJoin<UserInfoEntity>((instance, user) => instance.ApplicantUserId == user.UserId)
                                .InnerJoin<DepartmentInfoEntity>((instance, user, dept) => user.DepartmentId == dept.DepartmentId)
                                .Where((instance, user, dept) => instance.FormId == formId)
                                .Select((instance, user, dept) => new
                                {
                                    instance.FormNo,
                                    instance.ApplicantDate,
                                    user.UserNo,
                                    user.UserNameCn,
                                    user.UserNameEn,
                                    dept.DepartmentNameCn,
                                    dept.DepartmentNameEn
                                }).FirstAsync();

            return form == null
                ? string.Empty
                : JoinText([form.FormNo,
                            form.ApplicantDate.ToString("yyyy-MM-dd"),
                            form.UserNo,
                            form.UserNameCn,
                            form.UserNameEn,
                            form.DepartmentNameCn,
                            form.DepartmentNameEn]);
        }

        /// <summary>
        /// 附件表检索文本：附件文件名
        /// </summary>
        private async Task<string> BuildAttachmentText(long formId)
        {
            var names = await _db.Queryable<FormAttachmentEntity>()
                                 .With(SqlWith.NoLock)
                                 .Where(attach => attach.FormId == formId)
                                 .Select(attach => attach.AttachmentName)
                                 .ToListAsync();

            return JoinText(names);
        }

        /// <summary>
        /// 加审人检索文本：按顺序 部门 工号 姓名
        /// </summary>
        private async Task<string> BuildAddReviewText(long formId)
        {
            var list = await _db.Queryable<FormAddReviewEntity>()
                                .With(SqlWith.NoLock)
                                .Where(addreview => addreview.FormId == formId)
                                .OrderBy(addreview => addreview.SortOrder)
                                .ToListAsync();

            return JoinText(list.Select(addreview => $"{addreview.DeptName} {addreview.UserNo} {addreview.UserName}"));
        }

        private static string JoinText(IEnumerable<string?> texts)
        {
            return string.Join(" | ", texts.Where(text => !string.IsNullOrWhiteSpace(text))
                                           .Select(text => text!.Trim()));
        }

        /// <summary>
        /// 查询附件列表
        /// </summary>
        public async Task<List<FormAttachmentDto>> GetAttachmentList(long formId)
        {
            var list = await _db.Queryable<FormAttachmentEntity>()
                                .With(SqlWith.NoLock)
                                .Where(formfile => formfile.FormId == formId)
                                .ToListAsync();

            return list.Adapt<List<FormAttachmentDto>>();
        }

        /// <summary>
        /// 新增附件
        /// </summary>
        public async Task<int> InsertAttachment(FormAttachmentEntity entity)
        {
            var count = await _db.Insertable(entity).ExecuteCommandAsync();
            await RefreshAttachmentText(entity.FormId);
            return count;
        }

        /// <summary>
        /// 删除附件
        /// </summary>
        public async Task<int> DeleteAttachment(long attachmentId)
        {
            var formId = await _db.Queryable<FormAttachmentEntity>()
                                  .With(SqlWith.NoLock)
                                  .Where(attach => attach.AttachmentId == attachmentId)
                                  .Select(attach => attach.FormId)
                                  .FirstAsync();

            var count = await _db.Deleteable<FormAttachmentEntity>()
                                 .Where(attach => attach.AttachmentId == attachmentId)
                                 .ExecuteCommandAsync();
            if (count > 0)
            {
                await RefreshAttachmentText(formId);
            }
            return count;
        }

        /// <summary>
        /// 部门树下拉
        /// </summary>
        public async Task<List<DepartmentDropDto>> GetDepartmentDrop()
        {
            return await _db.Queryable<DepartmentInfoEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<DepartmentLevelEntity>((dept, deptlevel) => dept.DepartmentLevelId == deptlevel.DepartmentLevelId)
                            .OrderBy(dept => dept.SortOrder)
                            .Select((dept, deptlevel) => new DepartmentDropDto
                            {
                                DepartmentId = dept.DepartmentId,
                                DepartmentName = _lang.Locale == "zh-CN"
                                                 ? dept.DepartmentNameCn
                                                 : dept.DepartmentNameEn,
                                ParentId = dept.ParentId,
                            }).ToTreeAsync(dept => dept.DepartmentChildList, dept => dept.ParentId, null);
        }

        /// <summary>
        /// 查询加审用户分页
        /// </summary>
        public async Task<ResultPaged<AddReviewUserDto>> GetAddReviewUserPage(GetAddReviewUserPage getPage)
        {
            RefAsync<int> totalCount = 0;
            var query = _db.Queryable<UserInfoEntity>()
                           .With(SqlWith.NoLock)
                           .InnerJoin<DepartmentInfoEntity>((user, dept) => user.DepartmentId == dept.DepartmentId)
                           .InnerJoin<PositionInfoEntity>((user, dept, position) => user.PositionId == position.PositionId)
                           .InnerJoin<UserLaborEntity>((user, dept, position, labor) => user.LaborId == labor.LaborId)
                           .InnerJoin<NationalityInfoEntity>((user, dept, position, labor, nation) =>
                            user.NationalityId == nation.NationalityId)
                           .Where((user, dept, position, labor, nation) => user.IsEmployed == 1 && user.IsFreeze == 0);

            // 用户工号
            if (!string.IsNullOrEmpty(getPage.UserNo))
            {
                query = query.Where((user, dept, position, labor, nation) => user.UserNo.Contains(getPage.UserNo));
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

            var page = await query.Select((user, dept, position, labor, nation) => new AddReviewUserDto
            {
                UserId = user.UserId,
                UserNo = user.UserNo,
                UserName = _lang.Locale == "zh-CN"
                           ? user.UserNameCn
                           : user.UserNameEn,
                DepartmentName = _lang.Locale == "zh-CN"
                           ? dept.DepartmentNameCn
                           : dept.DepartmentNameEn,
                PositionName = _lang.Locale == "zh-CN"
                           ? position.PositionNameCn
                           : position.PositionNameEn,
                LaborName = _lang.Locale == "zh-CN"
                           ? labor.LaborNameCn
                           : labor.LaborNameEn,
                NationalityName = _lang.Locale == "zh-CN"
                           ? nation.NationNameCn
                           : nation.NationNameEn,
                IsAgent = user.IsAgent,
                IsReview = user.IsReview,
            }).ToPageListAsync(getPage.PageIndex, getPage.PageSize, totalCount);

            return ResultPaged<AddReviewUserDto>.Ok(page, totalCount, "");
        }

        /// <summary>
        /// 查询表单加审人列表
        /// </summary>
        public async Task<List<FormAddReviewDto>> GetAddReviewList(long formId)
        {
            var list = await _db.Queryable<FormAddReviewEntity>()
                                .With(SqlWith.NoLock)
                                .Where(addreview => addreview.FormId == formId)
                                .OrderBy(addreview => addreview.SortOrder)
                                .ToListAsync();

            return list.Adapt<List<FormAddReviewDto>>();
        }

        /// <summary>
        /// 查询该表单是否已加审过此人
        /// </summary>
        public async Task<bool> IsAddReviewExist(long formId, long userId)
        {
            return await _db.Queryable<FormAddReviewEntity>()
                            .With(SqlWith.NoLock)
                            .Where(addReview => addReview.FormId == formId && addReview.UserId == userId)
                            .AnyAsync();
        }

        /// <summary>
        /// 新增加审人
        /// </summary>
        public async Task<int> InsertAddReview(FormAddReviewEntity entity)
        {
            var count = await _db.Insertable(entity).ExecuteCommandAsync();
            await RefreshAddReviewText(entity.FormId);
            return count;
        }

        /// <summary>
        /// 删除加审人
        /// </summary>
        public async Task<int> DeleteAddReview(long formId, long userId, int sortOrder)
        {
            var count = await _db.Deleteable<FormAddReviewEntity>()
                                 .Where(addreview => addreview.FormId == formId
                                                  && addreview.UserId == userId
                                                  && addreview.SortOrder == sortOrder)
                                 .ExecuteCommandAsync();
            if (count > 0)
            {
                await RefreshAddReviewText(formId);
            }
            return count;
        }

        /// <summary>
        /// 覆盖加审
        /// </summary>
        public async Task<int> UpdateAddReview(long formId, List<FormAddReviewEntity> entities)
        {
            var deleteCount = await _db.Deleteable<FormAddReviewEntity>()
                                       .Where(addreview => addreview.FormId == formId)
                                       .ExecuteCommandAsync();

            var insertCount = entities.Count > 0
                ? await _db.Insertable(entities).ExecuteCommandAsync()
                : 0;

            await RefreshAddReviewText(formId);

            return deleteCount + insertCount;
        }

        /// <summary>
        /// 查询审批记录列表
        /// </summary>
        public async Task<List<FormReviewRecordDto>> GetReviewRecordList(long formId)
        {
            var list = await _db.Queryable<FormReviewRecordEntity>()
                                .With(SqlWith.NoLock)
                                .InnerJoin<WorkflowStepEntity>((record, step) => record.StepId == step.StepId)
                                .InnerJoin<DictionaryInfoEntity>((record, step, reviewresult) =>
                                    reviewresult.DicType == "ReviewResult" &&
                                    record.ReviewResult == reviewresult.DicCode)
                                .LeftJoin<WorkflowStepEntity>((record, step, reviewresult, rejectstep) =>
                                    record.RejectStepId == rejectstep.StepId)
                                .InnerJoin<DictionaryInfoEntity>((record, step, reviewresult, rejectstep, reviewtype) =>
                                    reviewtype.DicType == "ReviewType" &&
                                    record.ReviewType == reviewtype.DicCode)
                                .InnerJoin<DictionaryInfoEntity>((record, step, reviewresult, rejectstep, reviewtype, appointmenttype) =>
                                    appointmenttype.DicType == "AppointmentType" &&
                                    record.AppointmentType == appointmenttype.DicCode)
                                .InnerJoin<UserInfoEntity>((record, step, reviewresult, rejectstep, reviewtype, appointmenttype, originaluser) =>
                                    record.OriginalUserId == originaluser.UserId)
                                .InnerJoin<UserInfoEntity>((record, step, reviewresult, rejectstep, reviewtype, appointmenttype, originaluser, operationuser) =>
                                    record.OperationUserId == operationuser.UserId)
                                .Where((record, step, reviewresult, rejectstep, reviewtype, appointmenttype, originaluser, operationuser) =>
                                    record.FormId == formId)
                                .OrderBy((record, step, reviewresult, rejectstep, reviewtype, appointmenttype, originaluser, operationuser) =>
                                    record.ReviewDateTime)
                                .Select((record, step, reviewresult, rejectstep, reviewtype, appointmenttype, originaluser, operationuser) =>
                                    new FormReviewRecordDto
                                    {
                                        FormId = record.FormId,
                                        StepId = record.StepId,
                                        StepName = _lang.Locale == "zh-CN" ? step.StepNameCn : step.StepNameEn,
                                        ReviewResult = record.ReviewResult,
                                        ReviewResultName = _lang.Locale == "zh-CN" ? reviewresult.DicNameCn : reviewresult.DicNameEn,
                                        RejectStepName = _lang.Locale == "zh-CN" ? rejectstep.StepNameCn : rejectstep.StepNameEn,
                                        Comment = record.Comment,
                                        ReviewType = record.ReviewType,
                                        ReviewTypeName = _lang.Locale == "zh-CN" ? reviewtype.DicNameCn : reviewtype.DicNameEn,
                                        AppointmentType = record.AppointmentType,
                                        AppointmentTypeName = _lang.Locale == "zh-CN" ? appointmenttype.DicNameCn : appointmenttype.DicNameEn,
                                        OriginalUserName = _lang.Locale == "zh-CN" ? originaluser.UserNameCn : originaluser.UserNameEn,
                                        OperationUserName = _lang.Locale == "zh-CN" ? operationuser.UserNameCn : operationuser.UserNameEn,
                                        ReviewDateTime = record.ReviewDateTime,
                                    }).ToListAsync();

            var records = list.Adapt<List<FormReviewRecordDto>>();

            // 撤回前的记录属于上一轮，标记为无效（仍全部返回，由前端置灰）
            DateTime? roundStart = ReviewRound.Start(records.Select(record => (record.ReviewResult, record.ReviewDateTime)));
            foreach (var record in records)
            {
                record.IsValid = ReviewRound.IsEffective(record.ReviewDateTime, roundStart);
            }

            return records;
        }

        /// <summary>
        /// 查询步骤栏位权限列表
        /// </summary>
        /// <param name="type">Verification=全部固定可见且禁用；Review=按当前步骤取权限；其余（View，含 PDF 打印）=按已参与步骤综合取最大权限</param>
        public async Task<List<StepFieldPermissionDto>> GetStepFieldPermissionList(long formId, long loginUserId, string type = "View")
        {
            if (type == "Verification")
            {
                var verificationFields = await _db.Queryable<FormInstanceEntity>()
                                      .InnerJoin<FormTypeFieldEntity>((formInstance, formTypeField) => formInstance.FormTypeId == formTypeField.FormTypeId)
                                      .Where((formInstance, formTypeField) => formInstance.FormId == formId)
                                      .OrderBy((formInstance, formTypeField) => formTypeField.SortOrder)
                                      .Select((formInstance, formTypeField) => formTypeField)
                                      .ToListAsync();

                return verificationFields.Select(field => new StepFieldPermissionDto
                {
                    FieldKey = field.FieldKey,
                    IsVisible = 1,
                    IsDisabled = 1
                }).ToList();
            }

            var fields = await _db.Queryable<FormInstanceEntity>()
                                  .InnerJoin<FormTypeFieldEntity>((formInstance, formTypeField) => formInstance.FormTypeId == formTypeField.FormTypeId)
                                  .Where((formInstance, formTypeField) => formInstance.FormId == formId)
                                  .OrderBy((formInstance, formTypeField) => formTypeField.SortOrder)
                                  .Select((formInstance, formTypeField) => formTypeField)
                                  .ToListAsync();

            var isReview = type == "Review";

            var stepIds = isReview
                ? await GetCurrentStepIdIfOwnedByUser(formId, loginUserId)
                : await GetParticipatedStepIds(formId, loginUserId);

            var permissions = await _db.Queryable<StepFieldPermissionEntity>()
                                       .Where(permission => stepIds.Contains(permission.StepId))
                                       .ToListAsync();

            // IsVisible 取 Max（有一个步骤可见即可见），IsDisabled：Review 取 Min（权限最大化），View 维持 Max
            var mergedPermissionByFieldId = permissions
                                            .GroupBy(permission => permission.FieldId)
                                            .ToDictionary(
                                                group => group.Key,
                                                group => new
                                                {
                                                    IsVisible = group.Max(permission => permission.IsVisible),
                                                    IsDisabled = isReview
                                                        ? group.Min(permission => permission.IsDisabled)
                                                        : group.Max(permission => permission.IsDisabled)
                                                });

            // 无权限配置的栏位默认 0/0（不显示、不可编辑）
            return fields.Select(field =>
            {
                mergedPermissionByFieldId.TryGetValue(field.FieldId, out var permission);
                return new StepFieldPermissionDto
                {
                    FieldKey = field.FieldKey,
                    IsVisible = permission?.IsVisible ?? 0,
                    IsDisabled = permission?.IsDisabled ?? 0
                };
            }).ToList();
        }

        /// <summary>
        /// 该用户在此表单参与过的所有步骤（待审批 + 历史审批记录，含代理）
        /// </summary>
        private async Task<List<long>> GetParticipatedStepIds(long formId, long loginUserId)
        {
            var pendingStepIds = await _db.Queryable<PendingReviewEntity>()
                                          .LeftJoin<UserAgentEntity>((pending, useragent) => pending.ReviewUserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime > DateTime.Now)
                                          .Where((pending, useragent) => pending.FormId == formId && (pending.ReviewUserId == loginUserId || useragent.AgentUserId == loginUserId))
                                          .Select((pending, useragent) => pending.StepId)
                                          .ToListAsync();

            var recordStepIds = await _db.Queryable<FormReviewRecordEntity>()
                                         .LeftJoin<UserAgentEntity>((record, useragent) => record.OriginalUserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime > DateTime.Now)
                                         .Where((record, useragent) => record.FormId == formId && (record.OriginalUserId == loginUserId || record.OperationUserId == loginUserId || useragent.AgentUserId == loginUserId))
                                         .Select((record, useragent) => record.StepId)
                                         .ToListAsync();

            return pendingStepIds.Where(stepId => stepId.HasValue)
                                 .Select(stepId => stepId!.Value)
                                 .Concat(recordStepIds)
                                 .Distinct()
                                 .ToList();
        }

        /// <summary>
        /// 表单当前步骤Id：仅当该用户确实是当前步骤的待审批人（或其代理人）时才返回，否则视为无权限
        /// </summary>
        private async Task<List<long>> GetCurrentStepIdIfOwnedByUser(long formId, long loginUserId)
        {
            var currentStepId = await _db.Queryable<FormInstanceEntity>()
                                         .Where(instance => instance.FormId == formId)
                                         .Select(instance => instance.CurrentStepId)
                                         .FirstAsync();

            if (currentStepId == null)
            {
                return [];
            }

            var isOwnedByUser = await _db.Queryable<PendingReviewEntity>()
                                         .LeftJoin<UserAgentEntity>((pending, useragent) => pending.ReviewUserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime > DateTime.Now)
                                         .Where((pending, useragent) => pending.FormId == formId
                                                                      && pending.StepId == currentStepId
                                                                      && (pending.ReviewUserId == loginUserId || useragent.AgentUserId == loginUserId))
                                         .AnyAsync();

            return isOwnedByUser ? [currentStepId.Value] : [];
        }
    }
}
