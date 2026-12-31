using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using System.Data;

namespace SystemAdmin.Repository.FormBusiness.CompreQuery
{
    /// <summary>
    /// 高级组合查询数据访问类
    /// </summary>
    public class AdvancedQueryRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;

        public AdvancedQueryRepository(SqlSugarScope db, Language lang)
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
        /// 表单状态下拉
        /// </summary>
        public async Task<List<FormStatusDropDto>> GetFormStatusDrop()
        {
            return await _db.Queryable<DictionaryInfoEntity>()
                            .With(SqlWith.NoLock)
                            .Where(dic => dic.DicType == "FormStatus")
                            .OrderBy(dic => dic.SortOrder)
                            .Select(dic => new FormStatusDropDto
                            {
                                FormStatus = dic.DicCode,
                                FormStatusName = _lang.Locale == "zh-CN"
                                                ? dic.DicNameCn
                                                : dic.DicNameEn,
                            }).ToListAsync();
        }

        /// <summary>
        /// 查询高级组合查询分页
        /// </summary>
        public async Task<ResultPaged<FormQueryDto>> GetAdvancedQueryPage(GetAdvancedQueryPage getPage)
        {
            RefAsync<int> totalCount = 0;
            var page = await BuildQuery(getPage).ToPageListAsync(getPage.PageIndex, getPage.PageSize, totalCount);
            return ResultPaged<FormQueryDto>.Ok(page, totalCount, "");
        }

        /// <summary>
        /// 导出高级组合查询Excel
        /// </summary>
        public async Task<DataTable> GetAdvancedQueryExcel(GetAdvancedQueryPage getPage)
        {
            return await BuildQuery(getPage).ToDataTableAsync();
        }

        /// <summary>
        /// 组装高级组合查询（分页与导出共用）
        /// </summary>
        private ISugarQueryable<FormQueryDto> BuildQuery(GetAdvancedQueryPage getPage)
        {
            var query = _db.Queryable<FormInstanceEntity>()
                           .With(SqlWith.NoLock)
                           .InnerJoin<DictionaryInfoEntity>((instance, dic) => dic.DicType == "FormStatus" && instance.FormStatus == dic.DicCode)
                           .InnerJoin<FormTypeEntity>((instance, dic, formtype) => instance.FormTypeId == formtype.FormTypeId)
                           .InnerJoin<UserInfoEntity>((instance, dic, formtype, applyuser) => instance.ApplicantUserId == applyuser.UserId)
                           .InnerJoin<DepartmentInfoEntity>((instance, dic, formtype, applyuser, applydept) => applyuser.DepartmentId == applydept.DepartmentId)
                           .LeftJoin<FormSearchEntity>((instance, dic, formtype, applyuser, applydept, search) => instance.FormId == search.FormId);

            // 表单组别Id
            if (!string.IsNullOrEmpty(getPage.FormGroupId) && long.Parse(getPage.FormGroupId) > 0)
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, search) =>
                    formtype.FormGroupId == long.Parse(getPage.FormGroupId));
            }
            // 表单类别Id
            if (!string.IsNullOrEmpty(getPage.FormTypeId) && long.Parse(getPage.FormTypeId) > 0)
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, search) =>
                    formtype.FormTypeId == long.Parse(getPage.FormTypeId));
            }
            // 表单状态
            if (!string.IsNullOrEmpty(getPage.FormStatus))
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, search) =>
                    instance.FormStatus == getPage.FormStatus);
            }
            // 表单单号
            if (!string.IsNullOrEmpty(getPage.FormNo))
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, search) =>
                    instance.FormNo.Contains(getPage.FormNo));
            }
            // 申请时间范围
            if (getPage.StartDate.HasValue)
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, search) =>
                    instance.CreatedDate >= getPage.StartDate.Value);
            }
            if (getPage.EndDate.HasValue)
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, search) =>
                    instance.CreatedDate <= getPage.EndDate.Value);
            }
            // 关键字
            if (!string.IsNullOrEmpty(getPage.Keyword))
            {
                var keyword = getPage.Keyword;
                query = query.Where((instance, dic, formtype, applyuser, applydept, search) =>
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

            // 组合条件（各条件之间为 AND）
            foreach (var condition in getPage.Conditions ?? new List<AdvancedQueryCondition>())
            {
                if (string.IsNullOrWhiteSpace(condition?.Value))
                {
                    continue;
                }
                var field = (condition.Field ?? string.Empty).Trim().ToLowerInvariant();
                var op = (condition.Operator ?? "contains").Trim().ToLowerInvariant();
                var value = condition.Value.Trim();
                var isEquals = op == "equals";

                if (field == "formno")
                {
                    query = isEquals
                        ? query.Where((instance, dic, formtype, applyuser, applydept, search) => instance.FormNo == value)
                        : query.Where((instance, dic, formtype, applyuser, applydept, search) => instance.FormNo.Contains(value));
                }
                else if (field == "applicant")
                {
                    query = isEquals
                        ? query.Where((instance, dic, formtype, applyuser, applydept, search) =>
                            applyuser.UserNo == value || applyuser.UserNameCn == value || applyuser.UserNameEn == value)
                        : query.Where((instance, dic, formtype, applyuser, applydept, search) =>
                            applyuser.UserNo.Contains(value) || applyuser.UserNameCn.Contains(value) || applyuser.UserNameEn.Contains(value));
                }
                else if (field == "department")
                {
                    query = isEquals
                        ? query.Where((instance, dic, formtype, applyuser, applydept, search) =>
                            applydept.DepartmentNameCn == value || applydept.DepartmentNameEn == value)
                        : query.Where((instance, dic, formtype, applyuser, applydept, search) =>
                            applydept.DepartmentNameCn.Contains(value) || applydept.DepartmentNameEn.Contains(value));
                }
                else if (field == "formcontent")
                {
                    query = isEquals
                        ? query.Where((instance, dic, formtype, applyuser, applydept, search) => search.DetailText == value)
                        : query.Where((instance, dic, formtype, applyuser, applydept, search) => search.DetailText.Contains(value));
                }
                else if (field == "attachment")
                {
                    query = isEquals
                        ? query.Where((instance, dic, formtype, applyuser, applydept, search) => search.AttachmentText == value)
                        : query.Where((instance, dic, formtype, applyuser, applydept, search) => search.AttachmentText.Contains(value));
                }
                else if (field == "addreviewer")
                {
                    query = isEquals
                        ? query.Where((instance, dic, formtype, applyuser, applydept, search) => search.AddReviewText == value)
                        : query.Where((instance, dic, formtype, applyuser, applydept, search) => search.AddReviewText.Contains(value));
                }
            }

            // 排序：按申请日期倒序
            query = query.OrderBy((instance, dic, formtype, applyuser, applydept, search) => instance.ApplicantDate, OrderByType.Desc);

            return query.Select((instance, dic, formtype, applyuser, applydept, search) => new FormQueryDto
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
                ViewPath = formtype.ViewPath,
                ApplicantDate = instance.ApplicantDate
            });
        }
    }
}
