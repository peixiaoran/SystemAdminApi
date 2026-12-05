using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.FormOperate.Dto;
using SystemAdmin.Model.FormBusiness.FormOperate.Entity;
using SystemAdmin.Model.FormBusiness.FormOperate.Queries;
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

namespace SystemAdmin.Repository.FormBusiness.FormOperate
{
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
        /// <returns></returns>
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
        /// <returns></returns>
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
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<VoidedFormDto>> GetVoidedFormsPage(GetVoidedFormPage getPage, long loginUserId)
        {
            RefAsync<int> totalCount = 0;
            var query = _db.Queryable<FormInstanceEntity>()
                           .InnerJoin<DictionaryInfoEntity>((instance, dic) => dic.DicType == "FormStatus" && dic.DicCode == instance.FormStatus && instance.FormStatus == FormStatus.Voided.ToEnumString())
                           .InnerJoin<FormTypeEntity>((instance, dic, formtype) => instance.FormTypeId == formtype.FormTypeId)
                           .LeftJoin<UserInfoEntity>((instance, dic, formtype, applyuser) => instance.ApplicantUserId == applyuser.UserId)
                           .LeftJoin<DepartmentInfoEntity>((instance, dic, formtype, applyuser, applyuserdept) => applyuser.DepartmentId == applyuserdept.DepartmentId)
                           .LeftJoin<UserAgentEntity>((instance, dic, formtype, applyuser, applyuserdept, useragent) => applyuser.UserId == useragent.SubstituteUserId && useragent.StartTime <= DateTime.Now && useragent.EndTime >= DateTime.Now)
                           .Where((instance, dic, formtype, applyuser, applyuserdept, useragent) => instance.ApplicantUserId == loginUserId || useragent.AgentUserId == loginUserId);

            // 表单组别Id
            if (!string.IsNullOrEmpty(getPage.FormGroupId) && long.Parse(getPage.FormGroupId) > 0)
            {
                query = query.Where((instance, dic, formtype, applyuser, applyuserdept, useragent) =>
                    formtype.FormGroupId == long.Parse(getPage.FormGroupId));
            }
            // 表单类别Id
            if (!string.IsNullOrEmpty(getPage.FormTypeId) && long.Parse(getPage.FormTypeId) > 0)
            {
                query = query.Where((instance, dic, formtype, applyuser, applyuserdept, useragent) =>
                    formtype.FormTypeId == long.Parse(getPage.FormTypeId));
            }

            // 排序：按创建时间倒序
            query = query.OrderByDescending((instance, dic, formtype, applyuser, applyuserdept, useragent) => instance.CreatedDate);

            var page = await query.Select((instance, dic, formtype, applyuser, applyuserdept, useragent) => new VoidedFormDto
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
        /// 删除表单及其全部关联数据
        /// </summary>
        /// <param name="formId"></param>
        /// <returns></returns>
        public async Task<int> DeleteForm(long formId)
        {
            await _db.Deleteable<FormInstanceEntity>().Where(instance => instance.FormId == formId).ExecuteCommandAsync();
            await _db.Deleteable<PendingReviewEntity>().Where(pending => pending.FormId == formId).ExecuteCommandAsync();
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
