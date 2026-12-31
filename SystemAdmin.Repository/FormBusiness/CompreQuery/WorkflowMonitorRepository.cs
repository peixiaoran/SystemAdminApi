using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Entity;
using SystemAdmin.Model.FormBusiness.FormOperate.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using System.Data;

namespace SystemAdmin.Repository.FormBusiness.CompreQuery
{
    /// <summary>
    /// 流程在途监控数据访问类
    /// </summary>
    public class WorkflowMonitorRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;

        public WorkflowMonitorRepository(SqlSugarScope db, Language lang)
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
        /// 查询流程在途分页
        /// </summary>
        public async Task<ResultPaged<WorkflowMonitorDto>> GetWorkflowMonitorPage(GetWorkflowMonitorPage getPage)
        {
            RefAsync<int> totalCount = 0;
            var page = await BuildQuery(getPage).ToPageListAsync(getPage.PageIndex, getPage.PageSize, totalCount);
            await FillMonitorInfo(page);
            return ResultPaged<WorkflowMonitorDto>.Ok(page, totalCount, "");
        }

        /// <summary>
        /// 导出流程在途Excel
        /// </summary>
        public async Task<DataTable> GetWorkflowMonitorExcel(GetWorkflowMonitorPage getPage)
        {
            var dt = await BuildQuery(getPage).ToDataTableAsync();
            await FillMonitorInfo(dt);
            return dt;
        }

        /// <summary>
        /// 组装流程在途查询（分页与导出共用）
        /// </summary>
        private ISugarQueryable<WorkflowMonitorDto> BuildQuery(GetWorkflowMonitorPage getPage)
        {
            var underReview = FormStatus.UnderReview.ToEnumString();
            var query = _db.Queryable<FormInstanceEntity>()
                           .With(SqlWith.NoLock)
                           .InnerJoin<DictionaryInfoEntity>((instance, dic) =>
                               dic.DicType == "FormStatus" && instance.FormStatus == dic.DicCode && instance.FormStatus == underReview)
                           .InnerJoin<FormTypeEntity>((instance, dic, formtype) => instance.FormTypeId == formtype.FormTypeId)
                           .InnerJoin<UserInfoEntity>((instance, dic, formtype, applyuser) => instance.ApplicantUserId == applyuser.UserId)
                           .InnerJoin<DepartmentInfoEntity>((instance, dic, formtype, applyuser, applydept) =>
                               applyuser.DepartmentId == applydept.DepartmentId)
                           .LeftJoin<WorkflowStepEntity>((instance, dic, formtype, applyuser, applydept, step) =>
                               instance.CurrentStepId == step.StepId)
                           .LeftJoin<FormSearchEntity>((instance, dic, formtype, applyuser, applydept, step, search) =>
                               instance.FormId == search.FormId);

            // 表单组别Id
            if (!string.IsNullOrEmpty(getPage.FormGroupId) && long.Parse(getPage.FormGroupId) > 0)
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, step, search) =>
                    formtype.FormGroupId == long.Parse(getPage.FormGroupId));
            }
            // 表单类别Id
            if (!string.IsNullOrEmpty(getPage.FormTypeId) && long.Parse(getPage.FormTypeId) > 0)
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, step, search) =>
                    formtype.FormTypeId == long.Parse(getPage.FormTypeId));
            }
            // 表单单号
            if (!string.IsNullOrEmpty(getPage.FormNo))
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, step, search) =>
                    instance.FormNo.Contains(getPage.FormNo));
            }
            // 申请时间范围
            if (getPage.StartDate.HasValue)
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, step, search) =>
                    instance.CreatedDate >= getPage.StartDate.Value);
            }
            if (getPage.EndDate.HasValue)
            {
                query = query.Where((instance, dic, formtype, applyuser, applydept, step, search) =>
                    instance.CreatedDate <= getPage.EndDate.Value);
            }
            // 关键字
            if (!string.IsNullOrEmpty(getPage.Keyword))
            {
                var keyword = getPage.Keyword;
                query = query.Where((instance, dic, formtype, applyuser, applydept, step, search) =>
                    instance.FormNo.Contains(keyword) ||
                    formtype.FormTypeNameCn.Contains(keyword) ||
                    formtype.FormTypeNameEn.Contains(keyword) ||
                    applyuser.UserNo.Contains(keyword) ||
                    applyuser.UserNameCn.Contains(keyword) ||
                    applyuser.UserNameEn.Contains(keyword) ||
                    applydept.DepartmentNameCn.Contains(keyword) ||
                    applydept.DepartmentNameEn.Contains(keyword) ||
                    step.StepNameCn.Contains(keyword) ||
                    step.StepNameEn.Contains(keyword) ||
                    search.FormText.Contains(keyword) ||
                    search.DetailText.Contains(keyword) ||
                    search.AttachmentText.Contains(keyword) ||
                    search.AddReviewText.Contains(keyword));
            }

            // 排序：按申请时间倒序
            query = query.OrderBy((instance, dic, formtype, applyuser, applydept, step, search) =>
                instance.CreatedDate, OrderByType.Desc);

            return query.Select((instance, dic, formtype, applyuser, applydept, step, search) =>
                new WorkflowMonitorDto
                {
                    FormId = instance.FormId,
                    FormTypeId = formtype.FormTypeId,
                    FormTypeName = _lang.Locale == "zh-CN"
                                   ? formtype.FormTypeNameCn
                                   : formtype.FormTypeNameEn,
                    FormNo = instance.FormNo,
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
                    CreatedDate = instance.CreatedDate,
                    CurrentStepId = instance.CurrentStepId ?? 0,
                    StepName = _lang.Locale == "zh-CN"
                               ? step.StepNameCn
                               : step.StepNameEn,
                    ViewPath = formtype.ViewPath
                });
        }

        private async Task FillMonitorInfo(List<WorkflowMonitorDto> list)
        {
            if (list.Count == 0)
            {
                return;
            }

            var formIds = list.Select(item => item.FormId).Distinct().ToList();
            var pendingMap = await GetPendingUserNameMap(formIds);
            var stepStartMap = await GetStepStartTimeMap(formIds);

            foreach (var item in list)
            {
                item.PendingUserName = pendingMap.TryGetValue(item.FormId, out var names) ? names : string.Empty;
                item.StepStartTime = stepStartMap.TryGetValue(item.FormId, out var startTime) ? startTime : item.CreatedDate;
            }
        }

        private async Task FillMonitorInfo(DataTable dt)
        {
            dt.Columns.Add(nameof(WorkflowMonitorDto.PendingUserName), typeof(string));
            dt.Columns.Add(nameof(WorkflowMonitorDto.StepStartTime), typeof(DateTime));
            if (dt.Rows.Count == 0)
            {
                return;
            }

            var formIds = dt.Rows.Cast<DataRow>()
                            .Select(row => Convert.ToInt64(row[nameof(WorkflowMonitorDto.FormId)]))
                            .Distinct()
                            .ToList();
            var pendingMap = await GetPendingUserNameMap(formIds);
            var stepStartMap = await GetStepStartTimeMap(formIds);

            foreach (DataRow row in dt.Rows)
            {
                var formId = Convert.ToInt64(row[nameof(WorkflowMonitorDto.FormId)]);
                row[nameof(WorkflowMonitorDto.PendingUserName)] = pendingMap.TryGetValue(formId, out var names)
                    ? names
                    : string.Empty;
                row[nameof(WorkflowMonitorDto.StepStartTime)] = stepStartMap.TryGetValue(formId, out var startTime)
                    ? startTime
                    : row[nameof(WorkflowMonitorDto.CreatedDate)];
            }
        }

        private async Task<Dictionary<long, string>> GetPendingUserNameMap(List<long> formIds)
        {
            var separator = _lang.Locale == "zh-CN" ? "、" : ", ";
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

            return pendings.GroupBy(pending => pending.FormId)
                           .ToDictionary(group => group.Key,
                                         group => string.Join(separator, group.Select(pending => pending.UserName).Distinct()));
        }

        private async Task<Dictionary<long, DateTime>> GetStepStartTimeMap(List<long> formIds)
        {
            var records = await _db.Queryable<FormReviewRecordEntity>()
                                   .With(SqlWith.NoLock)
                                   .Where(record => formIds.Contains(record.FormId))
                                   .Select(record => new { record.FormId, record.ReviewDateTime })
                                   .ToListAsync();

            return records.GroupBy(record => record.FormId)
                          .ToDictionary(group => group.Key, group => group.Max(record => record.ReviewDateTime));
        }
    }
}
