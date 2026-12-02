using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.FormOperate.Dto;
using SystemAdmin.Model.FormBusiness.FormOperate.Entity;
using SystemAdmin.Model.FormBusiness.FormOperate.Queries;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewAction.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;
using System.Data;

namespace SystemAdmin.Repository.FormBusiness.FormOperate
{
    public class ApplyHistoryRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;

        public ApplyHistoryRepository(SqlSugarScope db, Language lang)
        {
            _db = db;
            _lang = lang;
        }

        /// <summary>
        /// 表单组别下拉
        /// </summary>
        public async Task<List<FormGroupDropDto>> GetFormGroupDrop()
        {
            return await _db.Queryable<FormGroupEntity>()
                            .With(SqlWith.NoLock)
                            .OrderBy(formgroup => formgroup.SortOrder)
                            .Select(formgroup => new FormGroupDropDto
                            {
                                FormGroupId = formgroup.FormGroupId,
                                FormGroupName = _lang.Locale == "zh-CN"
                                                ? formgroup.FormGroupNameCn
                                                : formgroup.FormGroupNameEn,
                            }).ToListAsync();
        }

        /// <summary>
        /// 表单类别下拉
        /// </summary>
        public async Task<List<FormTypeDropDto>> GetFormTypeDrop(long formGroupId)
        {
            return await _db.Queryable<FormTypeEntity>()
                            .With(SqlWith.NoLock)
                            .Where(formgroup => formgroup.FormGroupId == formGroupId)
                            .OrderBy(formgroup => formgroup.SortOrder)
                            .Select(formgroup => new FormTypeDropDto
                            {
                                FormTypeId = formgroup.FormTypeId,
                                FormTypeName = _lang.Locale == "zh-CN"
                                               ? formgroup.FormTypeNameCn
                                               : formgroup.FormTypeNameEn,
                            }).ToListAsync();
        }

        /// <summary>
        /// 查询申请记录分页
        /// </summary>
        public async Task<ResultPaged<FormHistoryDto>> GetApplyHistoryPage(GetApplyHistoryPage getPage, long loginUserId)
        {
            RefAsync<int> totalCount = 0;
            var query = _db.Queryable<FormInstanceEntity>()
                           .With(SqlWith.NoLock)
                           .InnerJoin<DictionaryInfoEntity>((instance, dic) => dic.DicType == "FormStatus" && dic.DicCode == instance.FormStatus && instance.FormStatus != FormStatus.PendingSubmit.ToEnumString() && instance.FormStatus != FormStatus.Voided.ToEnumString())
                           .InnerJoin<FormTypeEntity>((instance, dic, formtype) => instance.FormTypeId == formtype.FormTypeId)
                           .LeftJoin<UserInfoEntity>((instance, dic, formtype, applyuser) => instance.ApplicantUserId == applyuser.UserId)
                           .LeftJoin<DepartmentInfoEntity>((instance, dic, formtype, applyuser, applydept) => applyuser.DepartmentId == applydept.DepartmentId)
                           .LeftJoin<UserAgentEntity>((instance, dic, formtype, applyuser, applydept, useragent) => applyuser.UserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime >= DateTime.Now)
                           .LeftJoin<FormSearchEntity>((instance, dic, formtype, applyuser, applydept, useragent, search) => instance.FormId == search.FormId)
                           .Where((instance, dic, formtype, applyuser, applydept, useragent, search) => instance.ApplicantUserId == loginUserId || useragent.AgentUserId == loginUserId);

            // 表单组别Id
            if (!string.IsNullOrEmpty(getPage.FormGroupId) && long.Parse(getPage.FormGroupId) > 0)
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, useragent, search) =>
                    formtype.FormGroupId == long.Parse(getPage.FormGroupId));
            }
            // 表单类别Id
            if (!string.IsNullOrEmpty(getPage.FormTypeId) && long.Parse(getPage.FormTypeId) > 0)
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, useragent, search) =>
                    formtype.FormTypeId == long.Parse(getPage.FormTypeId));
            }
            // 表单单号
            if (!string.IsNullOrEmpty(getPage.FormNo))
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, useragent, search) =>
                    instance.FormNo.Contains(getPage.FormNo));
            }
            // 表单状态
            if (!string.IsNullOrEmpty(getPage.FormStatus))
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, useragent, search) =>
                    instance.FormStatus == getPage.FormStatus);
            }
            // 申请日期范围
            if (getPage.StartDate.HasValue)
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, useragent, search) =>
                    instance.ApplicantDate >= getPage.StartDate.Value);
            }
            if (getPage.EndDate.HasValue)
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, useragent, search) =>
                    instance.ApplicantDate <= getPage.EndDate.Value);
            }
            // 关键字
            if (!string.IsNullOrEmpty(getPage.Keyword))
            {
                var keyword = getPage.Keyword;
                query = query.Where((instance, dic, formtype, applyuser, applydept, useragent, search) =>
                    instance.FormNo.Contains(keyword) ||
                    formtype.FormTypeNameCn.Contains(keyword) ||
                    formtype.FormTypeNameEn.Contains(keyword) ||
                    dic.DicNameCn.Contains(keyword) ||
                    dic.DicNameEn.Contains(keyword) ||
                    applyuser.UserNameCn.Contains(keyword) ||
                    applyuser.UserNameEn.Contains(keyword) ||
                    applydept.DepartmentNameCn.Contains(keyword) ||
                    applydept.DepartmentNameEn.Contains(keyword) ||
                    search.FormText.Contains(keyword) ||
                    search.DetailText.Contains(keyword) ||
                    search.AttachmentText.Contains(keyword) ||
                    search.AddReviewText.Contains(keyword));
            }

            // 排序：按创建时间倒序
            query = query.OrderByDescending((instance, dic, formtype, applyuser, applydept, useragent, search) => instance.CreatedDate);

            var page = await query.Select((instance, dic, formtype, applyuser, applydept, useragent, search) => new FormHistoryDto
            {
                FormId = instance.FormId,
                FormNo = instance.FormNo,
                FormTypeId = formtype.FormTypeId,
                FormTypeName = _lang.Locale == "zh-CN"
                               ? formtype.FormTypeNameCn
                               : formtype.FormTypeNameEn,
                FormStatus = instance.FormStatus,
                FormStatusName = _lang.Locale == "zh-CN"
                               ? dic.DicNameCn
                               : dic.DicNameEn,
                ApplyUserName = _lang.Locale == "zh-CN"
                               ? applyuser.UserNameCn
                               : applyuser.UserNameEn,
                ApplyUserDeptName = _lang.Locale == "zh-CN"
                               ? applydept.DepartmentNameCn
                               : applydept.DepartmentNameEn,
                ApplicantDate = instance.ApplicantDate,
                ViewPath = formtype.ViewPath
            }).ToPageListAsync(getPage.PageIndex, getPage.PageSize, totalCount);
            return ResultPaged<FormHistoryDto>.Ok(page, totalCount, "");
        }

        /// <summary>
        /// 导出申请记录Excel（不分页）
        /// </summary>
        public async Task<DataTable> GetApplyHistoryExcel(GetApplyHistoryPage getPage, long loginUserId)
        {
            var query = _db.Queryable<FormInstanceEntity>()
                           .With(SqlWith.NoLock)
                           .InnerJoin<DictionaryInfoEntity>((instance, dic) => dic.DicType == "FormStatus" && dic.DicCode == instance.FormStatus && instance.FormStatus != FormStatus.PendingSubmit.ToEnumString() && instance.FormStatus != FormStatus.Rejected.ToEnumString() && instance.FormStatus != FormStatus.Voided.ToEnumString())
                           .InnerJoin<FormTypeEntity>((instance, dic, formtype) => instance.FormTypeId == formtype.FormTypeId)
                           .LeftJoin<UserInfoEntity>((instance, dic, formtype, applyuser) => instance.ApplicantUserId == applyuser.UserId)
                           .LeftJoin<DepartmentInfoEntity>((instance, dic, formtype, applyuser, applydept) => applyuser.DepartmentId == applydept.DepartmentId)
                           .LeftJoin<UserAgentEntity>((instance, dic, formtype, applyuser, applydept, useragent) => applyuser.UserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime >= DateTime.Now)
                           .LeftJoin<FormSearchEntity>((instance, dic, formtype, applyuser, applydept, useragent, search) => instance.FormId == search.FormId)
                           .Where((instance, dic, formtype, applyuser, applydept, useragent, search) => instance.ApplicantUserId == loginUserId || useragent.AgentUserId == loginUserId);

            // 表单组别Id
            if (!string.IsNullOrEmpty(getPage.FormGroupId) && long.Parse(getPage.FormGroupId) > 0)
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, useragent, search) =>
                    formtype.FormGroupId == long.Parse(getPage.FormGroupId));
            }
            // 表单类别Id
            if (!string.IsNullOrEmpty(getPage.FormTypeId) && long.Parse(getPage.FormTypeId) > 0)
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, useragent, search) =>
                    formtype.FormTypeId == long.Parse(getPage.FormTypeId));
            }
            // 表单单号
            if (!string.IsNullOrEmpty(getPage.FormNo))
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, useragent, search) =>
                    instance.FormNo.Contains(getPage.FormNo));
            }
            // 表单状态
            if (!string.IsNullOrEmpty(getPage.FormStatus))
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, useragent, search) =>
                    instance.FormStatus == getPage.FormStatus);
            }
            // 申请日期范围
            if (getPage.StartDate.HasValue)
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, useragent, search) =>
                    instance.ApplicantDate >= getPage.StartDate.Value);
            }
            if (getPage.EndDate.HasValue)
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, useragent, search) =>
                    instance.ApplicantDate <= getPage.EndDate.Value);
            }
            // 关键字
            if (!string.IsNullOrEmpty(getPage.Keyword))
            {
                var keyword = getPage.Keyword;
                query = query.Where((instance, dic, formtype, applyuser, applydept, useragent, search) =>
                    instance.FormNo.Contains(keyword) ||
                    formtype.FormTypeNameCn.Contains(keyword) ||
                    formtype.FormTypeNameEn.Contains(keyword) ||
                    dic.DicNameCn.Contains(keyword) ||
                    dic.DicNameEn.Contains(keyword) ||
                    applyuser.UserNameCn.Contains(keyword) ||
                    applyuser.UserNameEn.Contains(keyword) ||
                    applydept.DepartmentNameCn.Contains(keyword) ||
                    applydept.DepartmentNameEn.Contains(keyword) ||
                    search.FormText.Contains(keyword) ||
                    search.DetailText.Contains(keyword) ||
                    search.AttachmentText.Contains(keyword) ||
                    search.AddReviewText.Contains(keyword));
            }

            // 排序：按创建时间倒序
            query = query.OrderByDescending((instance, dic, formtype, applyuser, applydept, useragent, search) => instance.CreatedDate);

            var dt = await query.Select((instance, dic, formtype, applyuser, applydept, useragent, search) => new FormHistoryDto
            {
                FormId = instance.FormId,
                FormNo = instance.FormNo,
                FormTypeId = formtype.FormTypeId,
                FormTypeName = _lang.Locale == "zh-CN"
                               ? formtype.FormTypeNameCn
                               : formtype.FormTypeNameEn,
                FormStatus = instance.FormStatus,
                FormStatusName = _lang.Locale == "zh-CN"
                               ? dic.DicNameCn
                               : dic.DicNameEn,
                ApplyUserName = _lang.Locale == "zh-CN"
                               ? applyuser.UserNameCn
                               : applyuser.UserNameEn,
                ApplyUserDeptName = _lang.Locale == "zh-CN"
                               ? applydept.DepartmentNameCn
                               : applydept.DepartmentNameEn,
                ApplicantDate = instance.ApplicantDate,
                ViewPath = formtype.ViewPath
            }).ToDataTableAsync();

            await FillPendingUserName(dt);
            return dt;
        }

        /// <summary>
        /// 补充待审批人列
        /// </summary>
        private async Task FillPendingUserName(DataTable dt)
        {
            dt.Columns.Add(nameof(FormHistoryDto.PendingUserName), typeof(string));
            if (dt.Rows.Count == 0)
            {
                return;
            }

            var formIds = dt.Rows.Cast<DataRow>()
                            .Select(row => Convert.ToInt64(row[nameof(FormHistoryDto.FormId)]))
                            .Distinct()
                            .ToList();

            var pendings = await _db.Queryable<PendingReviewEntity>()
                                    .With(SqlWith.NoLock)
                                    .InnerJoin<UserInfoEntity>((pending, user) => pending.ReviewUserId == user.UserId)
                                    .Where((pending, user) => formIds.Contains(pending.FormId))
                                    .Select((pending, user) => new
                                    {
                                        pending.FormId,
                                        UserName = _lang.Locale == "zh-CN"
                                                   ? user.UserNameCn
                                                   : user.UserNameEn,
                                    }).ToListAsync();

            var separator = _lang.Locale == "zh-CN" ? "、" : ", ";
            var nameMap = pendings.GroupBy(pending => pending.FormId)
                                  .ToDictionary(group => group.Key,
                                                group => string.Join(separator, group.Select(pending => pending.UserName).Distinct()));

            foreach (DataRow row in dt.Rows)
            {
                var formId = Convert.ToInt64(row[nameof(FormHistoryDto.FormId)]);
                row[nameof(FormHistoryDto.PendingUserName)] = nameMap.TryGetValue(formId, out var names) ? names : string.Empty;
            }
        }

        /// <summary>
        /// 查询待审批用户
        /// </summary>
        public async Task<List<FormPendingUserDto>> GetFormPendingUsers(long formId)
        {
            return await _db.Queryable<PendingReviewEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<WorkflowStepEntity>((pending, step) => pending.StepId == step.StepId)
                            .InnerJoin<DictionaryInfoEntity>((pending, step, dic) => dic.DicType == "AppointmentType" && pending.AppointmentType == dic.DicCode)
                            .InnerJoin<UserInfoEntity>((pending, step, dic, user) => pending.ReviewUserId == user.UserId)
                            .LeftJoin<UserAgentEntity>((pending, step, dic, user, useragent) => user.UserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime >= DateTime.Now)
                            .LeftJoin<UserInfoEntity>((pending, step, dic, user, useragent, agentuser) => useragent.AgentUserId == agentuser.UserId)
                            .Where((pending, step, dic, user, useragent, agentuser) => pending.FormId == formId)
                            .Select((pending, step, dic, user, useragent, agentuser) => new FormPendingUserDto
                            {
                                StepName = _lang.Locale == "zh-CN"
                                           ? step.StepNameCn
                                           : step.StepNameEn,
                                AppointmentType = pending.AppointmentType,
                                AppointmentTypeName = _lang.Locale == "zh-CN"
                                           ? dic.DicNameCn
                                           : dic.DicNameEn,
                                ReviewUserName = _lang.Locale == "zh-CN"
                                           ? user.UserNameCn
                                           : user.UserNameEn,
                                AgentUserName = _lang.Locale == "zh-CN"
                                           ? agentuser.UserNameCn
                                           : agentuser.UserNameEn,
                            }).ToListAsync();
        }

        /// <summary>
        /// 表单撤回：重置待审批人为申请人（历史记录以撤回记录为分界，无需标记作废）
        /// </summary>
        public async Task<int> WithdrawPendingSubmit(long formId, long loginUserId)
        {
            var formTypeId = await _db.Queryable<FormInstanceEntity>()
                                      .With(SqlWith.NoLock)
                                      .Where(instance => instance.FormId == formId)
                                      .Select(instance => instance.FormTypeId)
                                      .FirstAsync();

            var startStepId = await _db.Queryable<WorkflowStepEntity>()
                                       .With(SqlWith.NoLock)
                                       .Where(step => step.FormTypeId == formTypeId && step.IsStartStep == 1)
                                       .Select(step => step.StepId)
                                       .FirstAsync();

            await _db.Deleteable<PendingReviewEntity>()
                     .Where(pending => pending.FormId == formId)
                     .ExecuteCommandAsync();

            return await _db.Insertable(new PendingReviewEntity
            {
                FormId = formId,
                StepId = startStepId,
                AppointmentType = AppointmentType.Actual.ToEnumString(),
                ReviewUserId = loginUserId
            }).ExecuteCommandAsync();
        }

        /// <summary>
        /// 查询表单开始步骤信息
        /// </summary>
        public async Task<WorkflowStepEntity> GetStartStepInfo(long formId)
        {
            return await _db.Queryable<FormInstanceEntity>()
                            .With(SqlWith.NoLock)
                            .InnerJoin<WorkflowStepEntity>((instance, step) => instance.FormTypeId == step.FormTypeId)
                            .Where((instance, step) => instance.FormId == formId && step.IsStartStep == 1)
                            .Select((instance, step) => step)
                            .FirstAsync();
        }

        /// <summary>
        /// 新增审批记录
        /// </summary>
        public async Task<int> InsertReviewRecords(long formId, long stepId, ReviewResult result, long? rejectStepId, List<UserAppointment> appointments, string? comment, ReviewType reviewType, long operatorUserId)
        {
            if (!appointments.Any())
            {
                return 0;
            }
            else
            {
                var agentActual = AppointmentType.Agent.ToEnumString();
                var agentConcurrent = AppointmentType.ConcurrentAgent.ToEnumString();
                var autoAgentActual = AppointmentType.AutoAgent.ToEnumString();
                var autoAgentConc = AppointmentType.AutoConcurrentAgent.ToEnumString();

                var records = appointments.Select(appoint =>
                {
                    bool isAgentOp = appoint.AgentUserId != null && appoint.AgentUserId == operatorUserId;

                    // 代理操作取代理人并保持代理身份，本人操作取归属人并还原实/兼身份
                    string appointmentCode;
                    long reviewUserId;

                    if (isAgentOp)
                    {
                        appointmentCode = appoint.AppointmentType;
                        reviewUserId = operatorUserId;
                    }
                    else
                    {
                        appointmentCode = appoint.AppointmentType switch
                        {
                            var c when c == agentActual => AppointmentType.Actual.ToEnumString(),
                            var c when c == agentConcurrent => AppointmentType.Concurrent.ToEnumString(),
                            var c when c == autoAgentActual => AppointmentType.AutoActual.ToEnumString(),
                            var c when c == autoAgentConc => AppointmentType.AutoConcurrent.ToEnumString(),
                            _ => appoint.AppointmentType,
                        };
                        reviewUserId = appoint.ReviewUserId;
                    }

                    return new FormReviewRecordEntity
                    {
                        FormId = formId,
                        StepId = stepId,
                        ReviewResult = result.ToEnumString(),
                        RejectStepId = rejectStepId,
                        Comment = comment,
                        ReviewType = reviewType.ToEnumString(),
                        AppointmentType = appointmentCode,
                        OriginalUserId = appoint.ReviewUserId,
                        OperationUserId = reviewUserId,
                        ReviewDateTime = DateTime.Now
                    };
                }).ToList();
                return await _db.Insertable(records).ExecuteCommandAsync();
            }
        }

        /// <summary>
        /// 表单撤回
        /// </summary>
        public Task<int> WithdrawForm(long formId, long stepId, long loginUserId)
        {
            return _db.Updateable<FormInstanceEntity>()
                      .SetColumns(instance => new FormInstanceEntity
                      {
                          FormStatus = FormStatus.PendingSubmit.ToEnumString(),
                          CurrentStepId = stepId,
                          ModifiedBy = loginUserId,
                          ModifiedDate = DateTime.Now,
                      }).Where(instance => instance.FormId == formId)
                      .ExecuteCommandAsync();
        }

        /// <summary>
        /// 表单作废
        /// </summary>
        public async Task<int> VoidedForm(long formId, long loginUserId)
        {
            int count = await _db.Updateable<FormInstanceEntity>()
                                 .SetColumns(instance => new FormInstanceEntity
                                 {
                                     FormStatus = FormStatus.Voided.ToEnumString(),
                                     ModifiedBy = loginUserId,
                                     ModifiedDate = DateTime.Now,
                                 }).Where(instance => instance.FormId == formId)
                                 .ExecuteCommandAsync();

            // 作废后清空待签：否则残留的待审批人仍能签核，把单据从已作废改回审批中
            if (count >= 1)
            {
                await _db.Deleteable<PendingReviewEntity>()
                         .Where(pending => pending.FormId == formId)
                         .ExecuteCommandAsync();
            }

            return count;
        }
    }
}
