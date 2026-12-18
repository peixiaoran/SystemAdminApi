using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Queries;

namespace SystemAdmin.Repository.SystemBasicMgmt.SystemConfig
{
    public class EmailOutboxRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;
        private readonly LocalizationService _localization;
        private readonly string _this = "SystemBasicMgmt.SystemConfig.EmailOutbox";

        public EmailOutboxRepository(SqlSugarScope db, Language lang, LocalizationService localization)
        {
            _db = db;
            _lang = lang;
            _localization = localization;
        }

        /// <summary>
        /// 邮件发送状态下拉
        /// </summary>
        /// <returns></returns>
        public async Task<List<EmailOutboxStatusDropDto>> GetStatusDrop()
        {
            return await _db.Queryable<DictionaryInfoEntity>()
                            .With(SqlWith.NoLock)
                            .Where(dic => dic.DicType == "EmailOutBox")
                            .OrderBy(dic => dic.SortOrder)
                            .Select(dic => new EmailOutboxStatusDropDto
                            {
                                Status = dic.DicCode,
                                StatusName = _lang.Locale == "zh-CN"
                                             ? dic.DicNameCn
                                             : dic.DicNameEn,
                            }).ToListAsync();
        }

        /// <summary>
        /// 查询邮件发送记录分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<EmailOutboxDto>> GetEmailOutboxPage(GetEmailOutboxPage getPage)
        {
            RefAsync<int> totalCount = 0;
            var query = _db.Queryable<EmailOutboxEntity>()
                           .With(SqlWith.NoLock);

            // 收件人 / 抄送
            if (!string.IsNullOrEmpty(getPage.ToAddress))
            {
                query = query.Where(email => email.ToAddress.Contains(getPage.ToAddress)
                    || (email.CcAddress != null && email.CcAddress.Contains(getPage.ToAddress)));
            }
            // 主题
            if (!string.IsNullOrEmpty(getPage.Subject))
            {
                query = query.Where(email => email.Subject.Contains(getPage.Subject));
            }
            // 状态
            if (!string.IsNullOrEmpty(getPage.Status))
            {
                query = query.Where(email => email.Status == getPage.Status);
            }
            // 开始时间
            if (getPage.StartTime.HasValue)
            {
                query = query.Where(email => email.CreatedDate >= getPage.StartTime.Value);
            }
            // 结束时间
            if (getPage.EndTime.HasValue)
            {
                query = query.Where(email => email.CreatedDate <= getPage.EndTime.Value);
            }

            query = query.OrderByDescending(email => email.CreatedDate);

            var page = await query.Select(email => new EmailOutboxDto
            {
                EmailId = email.EmailId,
                ToAddress = email.ToAddress,
                CcAddress = email.CcAddress,
                Subject = email.Subject,
                Status = email.Status,
                RetryCount = email.RetryCount,
                ErrorMessage = email.ErrorMessage,
                CreatedDate = email.CreatedDate,
                SentDate = email.SentDate,
            }).ToPageListAsync(getPage.PageIndex, getPage.PageSize, totalCount);

            foreach (var item in page)
            {
                item.StatusName = GetStatusName(item.Status);
            }

            return ResultPaged<EmailOutboxDto>.Ok(page, totalCount, "");
        }

        /// <summary>
        /// 查询邮件发送记录详情
        /// </summary>
        /// <param name="emailId"></param>
        /// <returns></returns>
        public async Task<EmailOutboxDetailDto?> GetEmailOutboxEntity(long emailId)
        {
            var entity = await _db.Queryable<EmailOutboxEntity>()
                                  .With(SqlWith.NoLock)
                                  .Where(email => email.EmailId == emailId)
                                  .FirstAsync();
            if (entity == null)
            {
                return null;
            }

            return new EmailOutboxDetailDto
            {
                EmailId = entity.EmailId,
                ToAddress = entity.ToAddress,
                CcAddress = entity.CcAddress,
                BccAddress = entity.BccAddress,
                Subject = entity.Subject,
                Body = entity.Body,
                IsHtml = entity.IsHtml,
                Attachments = entity.Attachments,
                Status = entity.Status,
                StatusName = GetStatusName(entity.Status),
                RetryCount = entity.RetryCount,
                NextRetryDate = entity.NextRetryDate,
                ErrorMessage = entity.ErrorMessage,
                CreatedDate = entity.CreatedDate,
                SentDate = entity.SentDate,
            };
        }

        /// <summary>
        /// 查询邮件附件字段
        /// </summary>
        /// <param name="emailId"></param>
        /// <returns></returns>
        public async Task<string?> GetEmailAttachments(long emailId)
        {
            return await _db.Queryable<EmailOutboxEntity>()
                            .With(SqlWith.NoLock)
                            .Where(email => email.EmailId == emailId)
                            .Select(email => email.Attachments)
                            .FirstAsync();
        }

        /// <summary>
        /// 获取邮件状态名称
        /// </summary>
        /// <param name="status"></param>
        /// <returns></returns>
        private string GetStatusName(string status)
        {
            return status switch
            {
                "Pending" => _localization.ReturnMsg($"{_this}StatusPending"),
                "Sending" => _localization.ReturnMsg($"{_this}StatusSending"),
                "Sent" => _localization.ReturnMsg($"{_this}StatusSuccess"),
                "Failed" => _localization.ReturnMsg($"{_this}StatusFailed"),
                _ => string.Empty,
            };
        }
    }
}
