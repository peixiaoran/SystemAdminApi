using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.FormOperate.Dto;
using SystemAdmin.Model.FormBusiness.FormOperate.Entity;
using SystemAdmin.Model.FormBusiness.FormOperate.Queries;
using SystemAdmin.Model.FormBusiness.Forms.ContractReview.Entity;
using SystemAdmin.Model.FormBusiness.Forms.DocumentCirculate.Entity;
using SystemAdmin.Model.FormBusiness.Forms.InformationRequest.Entity;
using SystemAdmin.Model.FormBusiness.Forms.LeaveCancell.Entity;
using SystemAdmin.Model.FormBusiness.Forms.LeaveRequest.Entity;
using SystemAdmin.Model.FormBusiness.Forms.OverseasTripApp.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.FormBusiness.Forms.SystemAccountRequest.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewAction.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;
using System.Data;

namespace SystemAdmin.Repository.FormBusiness.FormOperate
{
    /// <summary>
    /// 作废表单数据访问类
    /// </summary>
    public class VoidedFormRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;

        public VoidedFormRepository(SqlSugarScope db, Language lang)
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
        /// 查询待送审分页
        /// </summary>
        public async Task<ResultPaged<VoidedFormDto>> GetVoidedFormsPage(GetVoidedFormPage getPage, long loginUserId)
        {
            RefAsync<int> totalCount = 0;
            var query = _db.Queryable<FormInstanceEntity>()
                           .InnerJoin<DictionaryInfoEntity>((instance, dic) => dic.DicType == "FormStatus" && dic.DicCode == instance.FormStatus && instance.FormStatus == FormStatus.Voided.ToEnumString())
                           .InnerJoin<FormTypeEntity>((instance, dic, formtype) => instance.FormTypeId == formtype.FormTypeId)
                           .LeftJoin<UserInfoEntity>((instance, dic, formtype, applyuser) => instance.ApplicantUserId == applyuser.UserId)
                           .LeftJoin<DepartmentInfoEntity>((instance, dic, formtype, applyuser, applyuserdept) => applyuser.DepartmentId == applyuserdept.DepartmentId)
                           .LeftJoin<UserAgentEntity>((instance, dic, formtype, applyuser, applyuserdept, useragent) => applyuser.UserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime > DateTime.Now)
                           .LeftJoin<FormSearchEntity>((instance, dic, formtype, applyuser, applyuserdept, useragent, search) => search.FormId == instance.FormId)
                           .Where((instance, dic, formtype, applyuser, applyuserdept, useragent, search) => instance.ApplicantUserId == loginUserId || useragent.AgentUserId == loginUserId);

            // 表单组别Id
            if (!string.IsNullOrEmpty(getPage.FormGroupId) && long.Parse(getPage.FormGroupId) > 0)
            {
                query = query.Where((instance, dic, formtype, applyuser, applyuserdept, useragent, search) =>
                    formtype.FormGroupId == long.Parse(getPage.FormGroupId));
            }
            // 表单类别Id
            if (!string.IsNullOrEmpty(getPage.FormTypeId) && long.Parse(getPage.FormTypeId) > 0)
            {
                query = query.Where((instance, dic, formtype, applyuser, applyuserdept, useragent, search) =>
                    formtype.FormTypeId == long.Parse(getPage.FormTypeId));
            }
            // 表单单号
            if (!string.IsNullOrEmpty(getPage.FormNo))
            {
                query = query.Where((instance, dic, formtype, applyuser, applyuserdept, useragent, search) =>
                    instance.FormNo.Contains(getPage.FormNo));
            }
            // 申请时间范围
            if (getPage.StartDate.HasValue)
            {
                query = query.Where((instance, dic, formtype, applyuser, applyuserdept, useragent, search) =>
                    instance.CreatedDate >= getPage.StartDate.Value);
            }
            if (getPage.EndDate.HasValue)
            {
                query = query.Where((instance, dic, formtype, applyuser, applyuserdept, useragent, search) =>
                    instance.CreatedDate <= getPage.EndDate.Value);
            }
            // 关键字
            if (!string.IsNullOrEmpty(getPage.Keyword))
            {
                var keyword = getPage.Keyword;
                query = query.Where((instance, dic, formtype, applyuser, applyuserdept, useragent, search) =>
                    instance.FormNo.Contains(keyword) ||
                    formtype.FormTypeNameCn.Contains(keyword) ||
                    formtype.FormTypeNameEn.Contains(keyword) ||
                    dic.DicNameCn.Contains(keyword) ||
                    dic.DicNameEn.Contains(keyword) ||
                    applyuser.UserNameCn.Contains(keyword) ||
                    applyuser.UserNameEn.Contains(keyword) ||
                    applyuserdept.DepartmentNameCn.Contains(keyword) ||
                    applyuserdept.DepartmentNameEn.Contains(keyword) ||
                    search.FormText.Contains(keyword) ||
                    search.DetailText.Contains(keyword) ||
                    search.AttachmentText.Contains(keyword) ||
                    search.AddReviewText.Contains(keyword));
            }

            // 排序：按创建时间倒序
            query = query.OrderByDescending((instance, dic, formtype, applyuser, applyuserdept, useragent, search) => instance.CreatedDate);

            var page = await query.Select((instance, dic, formtype, applyuser, applyuserdept, useragent, search) => new VoidedFormDto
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
                ApplicantDate = instance.ApplicantDate,
                VoidedDate = instance.ModifiedDate!.Value,
                ViewPath = formtype.ViewPath
            }).ToPageListAsync(getPage.PageIndex, getPage.PageSize, totalCount);
            return ResultPaged<VoidedFormDto>.Ok(page, totalCount, "");
        }

        /// <summary>
        /// 导出作废表单Excel（不分页）
        /// </summary>
        public async Task<DataTable> GetVoidedFormsExcel(GetVoidedFormPage getPage, long loginUserId)
        {
            var query = _db.Queryable<FormInstanceEntity>()
                           .With(SqlWith.NoLock)
                           .InnerJoin<DictionaryInfoEntity>((instance, dic) => dic.DicType == "FormStatus" && dic.DicCode == instance.FormStatus && instance.FormStatus == FormStatus.Voided.ToEnumString())
                           .InnerJoin<FormTypeEntity>((instance, dic, formtype) => instance.FormTypeId == formtype.FormTypeId)
                           .LeftJoin<UserInfoEntity>((instance, dic, formtype, applyuser) => instance.ApplicantUserId == applyuser.UserId)
                           .LeftJoin<DepartmentInfoEntity>((instance, dic, formtype, applyuser, applyuserdept) => applyuser.DepartmentId == applyuserdept.DepartmentId)
                           .LeftJoin<UserAgentEntity>((instance, dic, formtype, applyuser, applyuserdept, useragent) => applyuser.UserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime > DateTime.Now)
                           .LeftJoin<FormSearchEntity>((instance, dic, formtype, applyuser, applyuserdept, useragent, search) => search.FormId == instance.FormId)
                           .Where((instance, dic, formtype, applyuser, applyuserdept, useragent, search) => instance.ApplicantUserId == loginUserId || useragent.AgentUserId == loginUserId);

            // 表单组别Id
            if (!string.IsNullOrEmpty(getPage.FormGroupId) && long.Parse(getPage.FormGroupId) > 0)
            {
                query = query.Where((instance, dic, formtype, applyuser, applyuserdept, useragent, search) =>
                    formtype.FormGroupId == long.Parse(getPage.FormGroupId));
            }
            // 表单类别Id
            if (!string.IsNullOrEmpty(getPage.FormTypeId) && long.Parse(getPage.FormTypeId) > 0)
            {
                query = query.Where((instance, dic, formtype, applyuser, applyuserdept, useragent, search) =>
                    formtype.FormTypeId == long.Parse(getPage.FormTypeId));
            }
            // 表单单号
            if (!string.IsNullOrEmpty(getPage.FormNo))
            {
                query = query.Where((instance, dic, formtype, applyuser, applyuserdept, useragent, search) =>
                    instance.FormNo.Contains(getPage.FormNo));
            }
            // 申请时间范围
            if (getPage.StartDate.HasValue)
            {
                query = query.Where((instance, dic, formtype, applyuser, applyuserdept, useragent, search) =>
                    instance.CreatedDate >= getPage.StartDate.Value);
            }
            if (getPage.EndDate.HasValue)
            {
                query = query.Where((instance, dic, formtype, applyuser, applyuserdept, useragent, search) =>
                    instance.CreatedDate <= getPage.EndDate.Value);
            }
            // 关键字
            if (!string.IsNullOrEmpty(getPage.Keyword))
            {
                var keyword = getPage.Keyword;
                query = query.Where((instance, dic, formtype, applyuser, applyuserdept, useragent, search) =>
                    instance.FormNo.Contains(keyword) ||
                    formtype.FormTypeNameCn.Contains(keyword) ||
                    formtype.FormTypeNameEn.Contains(keyword) ||
                    dic.DicNameCn.Contains(keyword) ||
                    dic.DicNameEn.Contains(keyword) ||
                    applyuser.UserNameCn.Contains(keyword) ||
                    applyuser.UserNameEn.Contains(keyword) ||
                    applyuserdept.DepartmentNameCn.Contains(keyword) ||
                    applyuserdept.DepartmentNameEn.Contains(keyword) ||
                    search.FormText.Contains(keyword) ||
                    search.DetailText.Contains(keyword) ||
                    search.AttachmentText.Contains(keyword) ||
                    search.AddReviewText.Contains(keyword));
            }

            // 排序：按创建时间倒序
            query = query.OrderByDescending((instance, dic, formtype, applyuser, applyuserdept, useragent, search) => instance.CreatedDate);

            return await query.Select((instance, dic, formtype, applyuser, applyuserdept, useragent, search) => new VoidedFormExcelDto
            {
                FormTypeName = _lang.Locale == "zh-CN"
                               ? formtype.FormTypeNameCn
                               : formtype.FormTypeNameEn,
                FormNo = instance.FormNo,
                ApplicantDate = instance.ApplicantDate,
                FormStatusName = _lang.Locale == "zh-CN"
                               ? dic.DicNameCn
                               : dic.DicNameEn,
                VoidedDate = instance.ModifiedDate!.Value,
                ApplyUserName = _lang.Locale == "zh-CN"
                               ? applyuser.UserNameCn
                               : applyuser.UserNameEn,
                ApplyUserDeptName = _lang.Locale == "zh-CN"
                               ? applyuserdept.DepartmentNameCn
                               : applyuserdept.DepartmentNameEn
            }).ToDataTableAsync();
        }

        /// <summary>
        /// 删除表单及其全部关联数据
        /// </summary>
        public async Task<int> DeleteForm(long formId)
        {
            await _db.Deleteable<FormInstanceEntity>().Where(instance => instance.FormId == formId).ExecuteCommandAsync();
            await _db.Deleteable<PendingReviewEntity>().Where(pending => pending.FormId == formId).ExecuteCommandAsync();
            await _db.Deleteable<FormReviewHandoverEntity>().Where(log => log.FormId == formId).ExecuteCommandAsync();
            await _db.Deleteable<FormReviewRecordEntity>().Where(record => record.FormId == formId).ExecuteCommandAsync();
            await _db.Deleteable<FormAttachmentEntity>().Where(attach => attach.FormId == formId).ExecuteCommandAsync();
            await _db.Deleteable<FormAddReviewEntity>().Where(addreview => addreview.FormId == formId).ExecuteCommandAsync();
            await _db.Deleteable<FormSearchEntity>().Where(search => search.FormId == formId).ExecuteCommandAsync();
            await _db.Deleteable<FormNotifyTokenEntity>().Where(token => token.FormId == formId).ExecuteCommandAsync();

            // 业务表统一按 FormId 删，不再按前缀匹配，新增表单类型也不会漏
            int count = 0;
            count += await _db.Deleteable<LeaveRequestEntity>().Where(leave => leave.FormId == formId).ExecuteCommandAsync();
            count += await _db.Deleteable<LeaveCancellEntity>().Where(cancell => cancell.FormId == formId).ExecuteCommandAsync();
            count += await _db.Deleteable<OverseasTripAppEntity>().Where(trip => trip.FormId == formId).ExecuteCommandAsync();
            count += await _db.Deleteable<SystemAccountRequestDetailsEntity>().Where(detail => detail.FormId == formId).ExecuteCommandAsync();
            count += await _db.Deleteable<SystemAccountRequestEntity>().Where(request => request.FormId == formId).ExecuteCommandAsync();
            count += await _db.Deleteable<PersonInChargeResultEntity>().Where(result => result.FormId == formId).ExecuteCommandAsync();
            count += await _db.Deleteable<InformationRequestEntity>().Where(info => info.FormId == formId).ExecuteCommandAsync();
            count += await _db.Deleteable<DocumentCirculateEntity>().Where(circulate => circulate.FormId == formId).ExecuteCommandAsync();
            count += await _db.Deleteable<ContractReviewEntity>().Where(contract => contract.FormId == formId).ExecuteCommandAsync();

            return count;
        }

        /// <summary>
        /// 单据附件对象名（须在删除附件行之前取）
        /// </summary>
        public async Task<List<string>> GetAttachmentPaths(long formId)
        {
            return await _db.Queryable<FormAttachmentEntity>()
                            .With(SqlWith.NoLock)
                            .Where(attach => attach.FormId == formId)
                            .Select(attach => attach.AttachmentPath)
                            .ToListAsync();
        }
    }
}
