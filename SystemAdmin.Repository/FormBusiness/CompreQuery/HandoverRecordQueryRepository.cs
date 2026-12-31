using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using System.Data;

namespace SystemAdmin.Repository.FormBusiness.CompreQuery
{
    /// <summary>
    /// 审批交接记录查询数据访问类
    /// </summary>
    public class HandoverRecordQueryRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;

        public HandoverRecordQueryRepository(SqlSugarScope db, Language lang)
        {
            _db = db;
            _lang = lang;
        }

        /// <summary>
        /// 查询交接记录分页
        /// </summary>
        public async Task<ResultPaged<HandoverRecordQueryDto>> GetHandoverRecordPage(GetHandoverRecordQuery getPage)
        {
            RefAsync<int> totalCount = 0;
            var page = await BuildQuery(getPage).ToPageListAsync(getPage.PageIndex, getPage.PageSize, totalCount);
            FillNames(page);
            return ResultPaged<HandoverRecordQueryDto>.Ok(page, totalCount, "");
        }

        /// <summary>
        /// 导出交接记录Excel
        /// </summary>
        public async Task<DataTable> GetHandoverRecordExcel(GetHandoverRecordQuery getPage)
        {
            var dt = await BuildQuery(getPage).ToDataTableAsync();
            FillNames(dt);
            return dt;
        }

        /// <summary>
        /// 组装交接记录查询（分页与导出共用）
        /// </summary>
        private ISugarQueryable<HandoverRecordQueryDto> BuildQuery(GetHandoverRecordQuery getPage)
        {
            var query = _db.Queryable<ReviewHandoverRecordEntity>()
                           .With(SqlWith.NoLock)
                           .LeftJoin<ReviewHandoverDetailEntity>((record, detail) =>
                               record.HandoverRecordId == detail.HandoverRecordId)
                           .LeftJoin<UserInfoEntity>((record, detail, sourceUser) =>
                               record.SourceUserId == sourceUser.UserId)
                           .LeftJoin<UserInfoEntity>((record, detail, sourceUser, targetUser) =>
                               record.TargetUserId == targetUser.UserId)
                           .LeftJoin<UserInfoEntity>((record, detail, sourceUser, targetUser, operationUser) =>
                               record.OperationUserId == operationUser.UserId);

            // 原审批人
            if (!string.IsNullOrEmpty(getPage.SourceUserKeyword))
            {
                var sourceKeyword = getPage.SourceUserKeyword.Trim();
                query = query.Where((record, detail, sourceUser, targetUser, operationUser) =>
                    sourceUser.UserNo.Contains(sourceKeyword) ||
                    sourceUser.UserNameCn.Contains(sourceKeyword) ||
                    sourceUser.UserNameEn.Contains(sourceKeyword));
            }
            // 接手审批人
            if (!string.IsNullOrEmpty(getPage.TargetUserKeyword))
            {
                var targetKeyword = getPage.TargetUserKeyword.Trim();
                query = query.Where((record, detail, sourceUser, targetUser, operationUser) =>
                    targetUser.UserNo.Contains(targetKeyword) ||
                    targetUser.UserNameCn.Contains(targetKeyword) ||
                    targetUser.UserNameEn.Contains(targetKeyword));
            }
            // 操作人
            if (!string.IsNullOrEmpty(getPage.OperationUserKeyword))
            {
                var operationKeyword = getPage.OperationUserKeyword.Trim();
                query = query.Where((record, detail, sourceUser, targetUser, operationUser) =>
                    operationUser.UserNo.Contains(operationKeyword) ||
                    operationUser.UserNameCn.Contains(operationKeyword) ||
                    operationUser.UserNameEn.Contains(operationKeyword));
            }
            // 表单单号
            if (!string.IsNullOrEmpty(getPage.FormNo))
            {
                query = query.Where((record, detail, sourceUser, targetUser, operationUser) =>
                    detail.FormNo.Contains(getPage.FormNo));
            }
            // 交接时间范围
            if (getPage.StartDate.HasValue)
            {
                query = query.Where((record, detail, sourceUser, targetUser, operationUser) =>
                    record.HandoverDate >= getPage.StartDate.Value);
            }
            if (getPage.EndDate.HasValue)
            {
                query = query.Where((record, detail, sourceUser, targetUser, operationUser) =>
                    record.HandoverDate <= getPage.EndDate.Value);
            }
            // 关键字
            if (!string.IsNullOrEmpty(getPage.Keyword))
            {
                var keyword = getPage.Keyword.Trim();
                query = query.Where((record, detail, sourceUser, targetUser, operationUser) =>
                    detail.FormNo.Contains(keyword) ||
                    detail.FormTypeNameCn.Contains(keyword) ||
                    detail.FormTypeNameEn.Contains(keyword) ||
                    detail.StepNameCn.Contains(keyword) ||
                    detail.StepNameEn.Contains(keyword) ||
                    detail.ApplyUserNameCn.Contains(keyword) ||
                    detail.ApplyUserNameEn.Contains(keyword) ||
                    detail.ApplyUserDeptNameCn.Contains(keyword) ||
                    detail.ApplyUserDeptNameEn.Contains(keyword) ||
                    sourceUser.UserNo.Contains(keyword) ||
                    sourceUser.UserNameCn.Contains(keyword) ||
                    sourceUser.UserNameEn.Contains(keyword) ||
                    targetUser.UserNo.Contains(keyword) ||
                    targetUser.UserNameCn.Contains(keyword) ||
                    targetUser.UserNameEn.Contains(keyword) ||
                    operationUser.UserNo.Contains(keyword) ||
                    operationUser.UserNameCn.Contains(keyword) ||
                    operationUser.UserNameEn.Contains(keyword));
            }

            // 排序：按交接时间倒序
            query = query.OrderBy((record, detail, sourceUser, targetUser, operationUser) =>
                    record.HandoverDate, OrderByType.Desc)
                         .OrderBy((record, detail, sourceUser, targetUser, operationUser) =>
                    record.HandoverRecordId, OrderByType.Desc);

            return query.Select((record, detail, sourceUser, targetUser, operationUser) =>
                new HandoverRecordQueryDto
                {
                    HandoverRecordId = record.HandoverRecordId,
                    Kind = record.Kind,
                    SourceUserNo = sourceUser.UserNo,
                    SourceUserName = _lang.Locale == "zh-CN"
                                     ? sourceUser.UserNameCn
                                     : sourceUser.UserNameEn,
                    TargetUserNo = targetUser.UserNo,
                    TargetUserName = _lang.Locale == "zh-CN"
                                     ? targetUser.UserNameCn
                                     : targetUser.UserNameEn,
                    OperationUserNo = operationUser.UserNo,
                    OperationUserName = _lang.Locale == "zh-CN"
                                        ? operationUser.UserNameCn
                                        : operationUser.UserNameEn,
                    FormId = detail.FormId,
                    FormNo = detail.FormNo,
                    FormTypeName = _lang.Locale == "zh-CN"
                                   ? detail.FormTypeNameCn
                                   : detail.FormTypeNameEn,
                    StepName = _lang.Locale == "zh-CN"
                               ? detail.StepNameCn
                               : detail.StepNameEn,
                    ReviewMode = detail.ReviewMode,
                    ApplyUserName = _lang.Locale == "zh-CN"
                                    ? detail.ApplyUserNameCn
                                    : detail.ApplyUserNameEn,
                    ApplyUserDeptName = _lang.Locale == "zh-CN"
                                        ? detail.ApplyUserDeptNameCn
                                        : detail.ApplyUserDeptNameEn,
                    HandoverDate = record.HandoverDate
                });
        }

        private void FillNames(List<HandoverRecordQueryDto> list)
        {
            foreach (var item in list)
            {
                item.KindName = GetKindName(item.Kind);
                item.ReviewModeName = GetReviewModeName(item.ReviewMode);
            }
        }

        private void FillNames(DataTable dt)
        {
            dt.Columns.Add(nameof(HandoverRecordQueryDto.KindName), typeof(string));
            dt.Columns.Add(nameof(HandoverRecordQueryDto.ReviewModeName), typeof(string));
            foreach (DataRow row in dt.Rows)
            {
                row[nameof(HandoverRecordQueryDto.KindName)] = GetKindName(Convert.ToString(row[nameof(HandoverRecordQueryDto.Kind)]) ?? string.Empty);
                row[nameof(HandoverRecordQueryDto.ReviewModeName)] = GetReviewModeName(Convert.ToString(row[nameof(HandoverRecordQueryDto.ReviewMode)]) ?? string.Empty);
            }
        }

        private string GetKindName(string kind)
        {
            return kind switch
            {
                "Pending" => _lang.Locale == "zh-CN" ? "当前待审" : "Pending",
                _ => kind,
            };
        }

        private string GetReviewModeName(string mode)
        {
            return mode switch
            {
                "Review" => _lang.Locale == "zh-CN" ? "单审" : "Single",
                "OrReview" => _lang.Locale == "zh-CN" ? "或审" : "Any one",
                "AndReview" => _lang.Locale == "zh-CN" ? "会审" : "All",
                _ => mode,
            };
        }
    }
}
