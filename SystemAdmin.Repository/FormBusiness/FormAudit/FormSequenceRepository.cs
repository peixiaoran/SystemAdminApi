using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormAudit.Dto;
using SystemAdmin.Model.FormBusiness.FormAudit.Entity;
using SystemAdmin.Model.FormBusiness.FormAudit.Queries;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;

namespace SystemAdmin.Repository.FormBusiness.FormAudit
{
    /// <summary>
    /// 表单编号序列数据访问类
    /// </summary>
    public class FormSequenceRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;

        public FormSequenceRepository(SqlSugarScope db, Language lang)
        {
            _db = db;
            _lang = lang;
        }

        /// <summary>
        /// 查询表单计数信息分页
        /// </summary>
        public async Task<ResultPaged<FormSequenceDto>> GetFormCountingPage(GetFormSequencePage getPage)
        {
            RefAsync<int> totalCount = 0;
            var query = _db.Queryable<FormTypeEntity>()
                           .With(SqlWith.NoLock)
                           .LeftJoin<FormSequenceEntity>((formtype, formcounting) => formcounting.FormTypeId == formtype.FormTypeId);

            // 表单组别Id
            if (!string.IsNullOrEmpty(getPage.FormTypeId))
            {
                query = query.Where(formtype => formtype.FormTypeId == long.Parse(getPage.FormTypeId));
            }

            // 排序
            query = query.OrderBy((formtype, formcounting) => formcounting.Ym);

            var page = await query.Select((formtype, formcounting) => new FormSequenceDto
            {
                FormTypeId = formtype.FormTypeId,
                FormTypeName = _lang.Locale == "zh-CN"
                               ? formtype.FormTypeNameCn
                               : formtype.FormTypeNameEn,
                Ym = formcounting.Ym,
                Total = formcounting.Total,
            }).ToPageListAsync(getPage.PageIndex, getPage.PageSize, totalCount);
            return ResultPaged<FormSequenceDto>.Ok(page, totalCount, "");
        }
    }
}
