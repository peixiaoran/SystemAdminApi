using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using System.Data;

namespace SystemAdmin.Repository.FormBusiness.CompreQuery
{
    /// <summary>
    /// 附件查询数据访问类
    /// </summary>
    public class AttachmentQueryRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;

        public AttachmentQueryRepository(SqlSugarScope db, Language lang)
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
        /// 查询附件分页
        /// </summary>
        public async Task<ResultPaged<AttachmentQueryDto>> GetAttachmentPage(GetAttachmentQueryPage getPage)
        {
            RefAsync<int> totalCount = 0;
            var page = await BuildQuery(getPage).ToPageListAsync(getPage.PageIndex, getPage.PageSize, totalCount);
            return ResultPaged<AttachmentQueryDto>.Ok(page, totalCount, "");
        }

        /// <summary>
        /// 导出附件查询Excel
        /// </summary>
        public async Task<DataTable> GetAttachmentExcel(GetAttachmentQueryPage getPage)
        {
            return await BuildQuery(getPage).ToDataTableAsync();
        }

        /// <summary>
        /// 组装附件查询（分页与导出共用）
        /// </summary>
        private ISugarQueryable<AttachmentQueryDto> BuildQuery(GetAttachmentQueryPage getPage)
        {
            var query = _db.Queryable<FormAttachmentEntity>()
                           .With(SqlWith.NoLock)
                           .InnerJoin<FormInstanceEntity>((attach, instance) => attach.FormId == instance.FormId)
                           .InnerJoin<FormTypeEntity>((attach, instance, formtype) => instance.FormTypeId == formtype.FormTypeId)
                           .InnerJoin<UserInfoEntity>((attach, instance, formtype, applyuser) => instance.ApplicantUserId == applyuser.UserId)
                           .LeftJoin<DepartmentInfoEntity>((attach, instance, formtype, applyuser, applydept) =>
                               applyuser.DepartmentId == applydept.DepartmentId)
                           .LeftJoin<UserInfoEntity>((attach, instance, formtype, applyuser, applydept, uploaduser) =>
                               attach.CreatedBy == uploaduser.UserId);

            // 表单组别Id
            if (!string.IsNullOrEmpty(getPage.FormGroupId) && long.Parse(getPage.FormGroupId) > 0)
            {
                query = query.Where((attach, instance, formtype, applyuser, applydept, uploaduser) =>
                    formtype.FormGroupId == long.Parse(getPage.FormGroupId));
            }
            // 表单类别Id
            if (!string.IsNullOrEmpty(getPage.FormTypeId) && long.Parse(getPage.FormTypeId) > 0)
            {
                query = query.Where((attach, instance, formtype, applyuser, applydept, uploaduser) =>
                    formtype.FormTypeId == long.Parse(getPage.FormTypeId));
            }
            // 表单单号
            if (!string.IsNullOrEmpty(getPage.FormNo))
            {
                query = query.Where((attach, instance, formtype, applyuser, applydept, uploaduser) =>
                    instance.FormNo.Contains(getPage.FormNo));
            }
            // 上传时间范围
            if (getPage.StartDate.HasValue)
            {
                query = query.Where((attach, instance, formtype, applyuser, applydept, uploaduser) =>
                    attach.CreatedDate >= getPage.StartDate.Value);
            }
            if (getPage.EndDate.HasValue)
            {
                query = query.Where((attach, instance, formtype, applyuser, applydept, uploaduser) =>
                    attach.CreatedDate <= getPage.EndDate.Value);
            }
            // 关键字
            if (!string.IsNullOrEmpty(getPage.Keyword))
            {
                var keyword = getPage.Keyword;
                query = query.Where((attach, instance, formtype, applyuser, applydept, uploaduser) =>
                    attach.AttachmentName.Contains(keyword) ||
                    instance.FormNo.Contains(keyword) ||
                    formtype.FormTypeNameCn.Contains(keyword) ||
                    formtype.FormTypeNameEn.Contains(keyword) ||
                    applyuser.UserNo.Contains(keyword) ||
                    applyuser.UserNameCn.Contains(keyword) ||
                    applyuser.UserNameEn.Contains(keyword) ||
                    applydept.DepartmentNameCn.Contains(keyword) ||
                    applydept.DepartmentNameEn.Contains(keyword) ||
                    uploaduser.UserNo.Contains(keyword) ||
                    uploaduser.UserNameCn.Contains(keyword) ||
                    uploaduser.UserNameEn.Contains(keyword));
            }

            // 排序：按上传时间倒序
            query = query.OrderBy((attach, instance, formtype, applyuser, applydept, uploaduser) =>
                attach.CreatedDate, OrderByType.Desc);

            return query.Select((attach, instance, formtype, applyuser, applydept, uploaduser) =>
                new AttachmentQueryDto
                {
                    AttachmentId = attach.AttachmentId,
                    FormId = attach.FormId,
                    FormTypeId = formtype.FormTypeId,
                    FormTypeName = _lang.Locale == "zh-CN"
                                   ? formtype.FormTypeNameCn
                                   : formtype.FormTypeNameEn,
                    FormNo = instance.FormNo,
                    ViewPath = formtype.ViewPath,
                    AttachmentName = attach.AttachmentName,
                    AttachmentPath = attach.AttachmentPath,
                    AttachmentSize = attach.AttachmentSize,
                    UploadUserName = _lang.Locale == "zh-CN"
                                     ? uploaduser.UserNameCn
                                     : uploaduser.UserNameEn,
                    ApplyUserName = _lang.Locale == "zh-CN"
                                    ? applyuser.UserNameCn
                                    : applyuser.UserNameEn,
                    ApplyUserDeptName = _lang.Locale == "zh-CN"
                                        ? applydept.DepartmentNameCn
                                        : applydept.DepartmentNameEn,
                    CreatedDate = attach.CreatedDate,
                });
        }
    }
}
