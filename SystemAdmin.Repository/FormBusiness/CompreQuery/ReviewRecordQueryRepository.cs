using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using System.Data;

namespace SystemAdmin.Repository.FormBusiness.CompreQuery
{
    /// <summary>
    /// 审批记录查询数据访问类
    /// </summary>
    public class ReviewRecordQueryRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;

        public ReviewRecordQueryRepository(SqlSugarScope db, Language lang)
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
                            .Where(formtype => formtype.FormGroupId == formGroupId)
                            .OrderBy(formtype => formtype.SortOrder)
                            .Select(formtype => new FormTypeDropDto
                            {
                                FormTypeId = formtype.FormTypeId,
                                FormTypeName = _lang.Locale == "zh-CN"
                                               ? formtype.FormTypeNameCn
                                               : formtype.FormTypeNameEn,
                            }).ToListAsync();
        }

        /// <summary>
        /// 审批结果下拉
        /// </summary>
        public async Task<List<DictionaryDropDto>> GetReviewResultDrop()
        {
            return await GetDictionaryDrop("ReviewResult");
        }

        /// <summary>
        /// 审批类型下拉
        /// </summary>
        public async Task<List<DictionaryDropDto>> GetReviewTypeDrop()
        {
            return await GetDictionaryDrop("ReviewType");
        }

        private async Task<List<DictionaryDropDto>> GetDictionaryDrop(string dicType)
        {
            return await _db.Queryable<DictionaryInfoEntity>()
                            .With(SqlWith.NoLock)
                            .Where(dic => dic.DicType == dicType)
                            .OrderBy(dic => dic.SortOrder)
                            .Select(dic => new DictionaryDropDto
                            {
                                Code = dic.DicCode,
                                Name = _lang.Locale == "zh-CN"
                                       ? dic.DicNameCn
                                       : dic.DicNameEn,
                            }).ToListAsync();
        }

        /// <summary>
        /// 查询审批记录分页
        /// </summary>
        public async Task<ResultPaged<ReviewRecordQueryDto>> GetReviewRecordPage(GetReviewRecordPage getPage)
        {
            RefAsync<int> totalCount = 0;
            var page = await BuildQuery(getPage).ToPageListAsync(getPage.PageIndex, getPage.PageSize, totalCount);
            return ResultPaged<ReviewRecordQueryDto>.Ok(page, totalCount, "");
        }

        /// <summary>
        /// 导出审批记录Excel
        /// </summary>
        public async Task<DataTable> GetReviewRecordExcel(GetReviewRecordPage getPage)
        {
            return await BuildQuery(getPage).ToDataTableAsync();
        }

        /// <summary>
        /// 组装审批记录查询（分页与导出共用）
        /// </summary>
        private ISugarQueryable<ReviewRecordQueryDto> BuildQuery(GetReviewRecordPage getPage)
        {
            var query = _db.Queryable<FormReviewRecordEntity>()
                           .With(SqlWith.NoLock)
                           .InnerJoin<FormInstanceEntity>((record, instance) => record.FormId == instance.FormId)
                           .InnerJoin<FormTypeEntity>((record, instance, formtype) => instance.FormTypeId == formtype.FormTypeId)
                           .InnerJoin<WorkflowStepEntity>((record, instance, formtype, step) => record.StepId == step.StepId)
                           .InnerJoin<DictionaryInfoEntity>((record, instance, formtype, step, resultdic) =>
                               resultdic.DicType == "ReviewResult" && record.ReviewResult == resultdic.DicCode)
                           .InnerJoin<DictionaryInfoEntity>((record, instance, formtype, step, resultdic, typedict) =>
                               typedict.DicType == "ReviewType" && record.ReviewType == typedict.DicCode)
                           .InnerJoin<DictionaryInfoEntity>((record, instance, formtype, step, resultdic, typedict, appointmentdic) =>
                               appointmentdic.DicType == "AppointmentType" && record.AppointmentType == appointmentdic.DicCode)
                           .InnerJoin<UserInfoEntity>((record, instance, formtype, step, resultdic, typedict, appointmentdic, originaluser) =>
                               record.OriginalUserId == originaluser.UserId)
                           .InnerJoin<UserInfoEntity>((record, instance, formtype, step, resultdic, typedict, appointmentdic, originaluser, operationuser) =>
                               record.OperationUserId == operationuser.UserId);

            // 表单组别Id
            if (!string.IsNullOrEmpty(getPage.FormGroupId) && long.Parse(getPage.FormGroupId) > 0)
            {
                query = query.Where((record, instance, formtype, step, resultdic, typedict, appointmentdic, originaluser, operationuser) =>
                    formtype.FormGroupId == long.Parse(getPage.FormGroupId));
            }
            // 表单类别Id
            if (!string.IsNullOrEmpty(getPage.FormTypeId) && long.Parse(getPage.FormTypeId) > 0)
            {
                query = query.Where((record, instance, formtype, step, resultdic, typedict, appointmentdic, originaluser, operationuser) =>
                    formtype.FormTypeId == long.Parse(getPage.FormTypeId));
            }
            // 表单单号
            if (!string.IsNullOrEmpty(getPage.FormNo))
            {
                query = query.Where((record, instance, formtype, step, resultdic, typedict, appointmentdic, originaluser, operationuser) =>
                    instance.FormNo.Contains(getPage.FormNo));
            }
            // 审批结果
            if (!string.IsNullOrEmpty(getPage.ReviewResult))
            {
                query = query.Where((record, instance, formtype, step, resultdic, typedict, appointmentdic, originaluser, operationuser) =>
                    record.ReviewResult == getPage.ReviewResult);
            }
            // 审批类型
            if (!string.IsNullOrEmpty(getPage.ReviewType))
            {
                query = query.Where((record, instance, formtype, step, resultdic, typedict, appointmentdic, originaluser, operationuser) =>
                    record.ReviewType == getPage.ReviewType);
            }
            // 审批时间范围
            if (getPage.StartDate.HasValue)
            {
                query = query.Where((record, instance, formtype, step, resultdic, typedict, appointmentdic, originaluser, operationuser) =>
                    record.ReviewDateTime >= getPage.StartDate.Value);
            }
            if (getPage.EndDate.HasValue)
            {
                query = query.Where((record, instance, formtype, step, resultdic, typedict, appointmentdic, originaluser, operationuser) =>
                    record.ReviewDateTime <= getPage.EndDate.Value);
            }
            // 关键字
            if (!string.IsNullOrEmpty(getPage.Keyword))
            {
                var keyword = getPage.Keyword;
                query = query.Where((record, instance, formtype, step, resultdic, typedict, appointmentdic, originaluser, operationuser) =>
                    instance.FormNo.Contains(keyword) ||
                    formtype.FormTypeNameCn.Contains(keyword) ||
                    formtype.FormTypeNameEn.Contains(keyword) ||
                    step.StepNameCn.Contains(keyword) ||
                    step.StepNameEn.Contains(keyword) ||
                    resultdic.DicNameCn.Contains(keyword) ||
                    resultdic.DicNameEn.Contains(keyword) ||
                    typedict.DicNameCn.Contains(keyword) ||
                    typedict.DicNameEn.Contains(keyword) ||
                    originaluser.UserNo.Contains(keyword) ||
                    originaluser.UserNameCn.Contains(keyword) ||
                    originaluser.UserNameEn.Contains(keyword) ||
                    operationuser.UserNo.Contains(keyword) ||
                    operationuser.UserNameCn.Contains(keyword) ||
                    operationuser.UserNameEn.Contains(keyword) ||
                    (record.Comment ?? string.Empty).Contains(keyword));
            }

            // 排序：按审批时间倒序
            query = query.OrderBy((record, instance, formtype, step, resultdic, typedict, appointmentdic, originaluser, operationuser) =>
                record.ReviewDateTime, OrderByType.Desc);

            return query.Select((record, instance, formtype, step, resultdic, typedict, appointmentdic, originaluser, operationuser) =>
                new ReviewRecordQueryDto
                {
                    FormId = record.FormId,
                    FormTypeId = formtype.FormTypeId,
                    FormTypeName = _lang.Locale == "zh-CN"
                                   ? formtype.FormTypeNameCn
                                   : formtype.FormTypeNameEn,
                    FormNo = instance.FormNo,
                    ViewPath = formtype.ViewPath,
                    StepId = record.StepId,
                    StepName = _lang.Locale == "zh-CN"
                               ? step.StepNameCn
                               : step.StepNameEn,
                    ReviewType = record.ReviewType,
                    ReviewTypeName = _lang.Locale == "zh-CN"
                                     ? typedict.DicNameCn
                                     : typedict.DicNameEn,
                    AppointmentType = record.AppointmentType,
                    AppointmentTypeName = _lang.Locale == "zh-CN"
                                          ? appointmentdic.DicNameCn
                                          : appointmentdic.DicNameEn,
                    ReviewResult = record.ReviewResult,
                    ReviewResultName = _lang.Locale == "zh-CN"
                                       ? resultdic.DicNameCn
                                       : resultdic.DicNameEn,
                    OriginalUserName = _lang.Locale == "zh-CN"
                                       ? originaluser.UserNameCn
                                       : originaluser.UserNameEn,
                    OperationUserName = _lang.Locale == "zh-CN"
                                        ? operationuser.UserNameCn
                                        : operationuser.UserNameEn,
                    ReviewDateTime = record.ReviewDateTime,
                    Comment = record.Comment ?? string.Empty,
                });
        }
    }
}
