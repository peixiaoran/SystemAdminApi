using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;

namespace SystemAdmin.Repository.FormBusiness.CompreQuery
{
    /// <summary>
    /// 综合统计报表数据访问类
    /// </summary>
    public class StatisticsReportRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;

        public StatisticsReportRepository(SqlSugarScope db, Language lang)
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
        /// 查询综合统计报表
        /// </summary>
        public async Task<StatisticsReportDto> GetStatisticsReport(GetStatisticsReportQuery query)
        {
            var instanceQuery = _db.Queryable<FormInstanceEntity>()
                                   .With(SqlWith.NoLock)
                                   .InnerJoin<FormTypeEntity>((instance, formtype) => instance.FormTypeId == formtype.FormTypeId)
                                   .InnerJoin<FormGroupEntity>((instance, formtype, formgroup) => formtype.FormGroupId == formgroup.FormGroupId);

            // 表单组别Id
            if (!string.IsNullOrEmpty(query.FormGroupId) && long.Parse(query.FormGroupId) > 0)
            {
                instanceQuery = instanceQuery.Where((instance, formtype, formgroup) =>
                    formtype.FormGroupId == long.Parse(query.FormGroupId));
            }
            // 表单类别Id
            if (!string.IsNullOrEmpty(query.FormTypeId) && long.Parse(query.FormTypeId) > 0)
            {
                instanceQuery = instanceQuery.Where((instance, formtype, formgroup) =>
                    formtype.FormTypeId == long.Parse(query.FormTypeId));
            }
            // 申请时间范围
            if (query.StartDate.HasValue)
            {
                instanceQuery = instanceQuery.Where((instance, formtype, formgroup) =>
                    instance.CreatedDate >= query.StartDate.Value);
            }
            if (query.EndDate.HasValue)
            {
                instanceQuery = instanceQuery.Where((instance, formtype, formgroup) =>
                    instance.CreatedDate <= query.EndDate.Value);
            }

            var rows = await instanceQuery.Select((instance, formtype, formgroup) => new
            {
                instance.FormStatus,
                formgroup.FormGroupId,
                formgroup.FormGroupNameCn,
                formgroup.FormGroupNameEn,
                FormGroupSort = formgroup.SortOrder,
                formtype.FormTypeId,
                formtype.FormTypeNameCn,
                formtype.FormTypeNameEn,
                FormTypeSort = formtype.SortOrder,
            }).ToListAsync();

            var pendingSubmit = FormStatus.PendingSubmit.ToEnumString();
            var underReview = FormStatus.UnderReview.ToEnumString();
            var rejected = FormStatus.Rejected.ToEnumString();
            var approved = FormStatus.Approved.ToEnumString();
            var voided = FormStatus.Voided.ToEnumString();

            var report = new StatisticsReportDto();
            report.Summary.TotalCount = rows.Count;
            report.Summary.PendingSubmitCount = rows.Count(row => row.FormStatus == pendingSubmit);
            report.Summary.UnderReviewCount = rows.Count(row => row.FormStatus == underReview);
            report.Summary.RejectedCount = rows.Count(row => row.FormStatus == rejected);
            report.Summary.ApprovedCount = rows.Count(row => row.FormStatus == approved);
            report.Summary.VoidedCount = rows.Count(row => row.FormStatus == voided);

            report.Items = rows.GroupBy(row => new { row.FormGroupId, row.FormTypeId })
                               .Select(group =>
                               {
                                   var first = group.First();
                                   return new
                                   {
                                       Item = new StatisticsItemDto
                                       {
                                           FormGroupId = first.FormGroupId,
                                           FormGroupName = _lang.Locale == "zh-CN"
                                                           ? first.FormGroupNameCn
                                                           : first.FormGroupNameEn,
                                           FormTypeId = first.FormTypeId,
                                           FormTypeName = _lang.Locale == "zh-CN"
                                                          ? first.FormTypeNameCn
                                                          : first.FormTypeNameEn,
                                           TotalCount = group.Count(),
                                           PendingSubmitCount = group.Count(row => row.FormStatus == pendingSubmit),
                                           UnderReviewCount = group.Count(row => row.FormStatus == underReview),
                                           RejectedCount = group.Count(row => row.FormStatus == rejected),
                                           ApprovedCount = group.Count(row => row.FormStatus == approved),
                                           VoidedCount = group.Count(row => row.FormStatus == voided),
                                       },
                                       first.FormGroupSort,
                                       first.FormTypeSort,
                                   };
                               })
                               .OrderBy(item => item.FormGroupSort)
                               .ThenBy(item => item.FormTypeSort)
                               .Select(item => item.Item)
                               .ToList();

            return report;
        }
    }
}
