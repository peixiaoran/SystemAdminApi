using Microsoft.Extensions.Logging;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Queries;
using SystemAdmin.Repository.SystemBasicMgmt.SystemConfig;

namespace SystemAdmin.Service.SystemBasicMgmt.SystemConfig
{
    public class EmailOutboxService
    {
        private readonly ILogger<EmailOutboxService> _logger;
        private readonly EmailOutboxRepository _emailOutboxRepo;
        private readonly MinioService _minioService;
        private readonly LocalizationService _localization;
        private readonly string _this = "SystemBasicMgmt.SystemConfig.EmailOutbox";

        public EmailOutboxService(
            ILogger<EmailOutboxService> logger,
            EmailOutboxRepository emailOutboxRepo,
            MinioService minioService,
            LocalizationService localization)
        {
            _logger = logger;
            _emailOutboxRepo = emailOutboxRepo;
            _minioService = minioService;
            _localization = localization;
        }

        /// <summary>
        /// 查询邮件发送记录分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<EmailOutboxDto>> GetEmailOutboxPage(GetEmailOutboxPage getPage)
        {
            try
            {
                var page = await _emailOutboxRepo.GetEmailOutboxPage(getPage);
                return page;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return ResultPaged<EmailOutboxDto>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 邮件发送状态下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<EmailOutboxStatusDropDto>>> GetStatusDrop()
        {
            try
            {
                var drop = await _emailOutboxRepo.GetStatusDrop();
                return Result<List<EmailOutboxStatusDropDto>>.Ok(drop, "");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return Result<List<EmailOutboxStatusDropDto>>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 查询邮件发送记录详情
        /// </summary>
        /// <param name="getEntity"></param>
        /// <returns></returns>
        public async Task<Result<EmailOutboxDetailDto?>> GetEmailOutboxEntity(GetEmailOutboxEntity getEntity)
        {
            try
            {
                var entity = await _emailOutboxRepo.GetEmailOutboxEntity(long.Parse(getEntity.EmailId));
                return Result<EmailOutboxDetailDto?>.Ok(entity, "");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return Result<EmailOutboxDetailDto?>.Failure(500, ex.Message);
            }
        }

        /// <summary>
        /// 下载邮件附件
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        public async Task<Result<EmailAttachmentFileDto>> DownloadAttachment(DownloadEmailAttachment request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.AttachmentPath))
                {
                    return Result<EmailAttachmentFileDto>.Failure(400, _localization.ReturnMsg($"{_this}AttachmentPathRequired"));
                }
                if (!long.TryParse(request.EmailId, out var emailId))
                {
                    return Result<EmailAttachmentFileDto>.Failure(400, _localization.ReturnMsg($"{_this}AttachmentPathRequired"));
                }

                var attachments = await _emailOutboxRepo.GetEmailAttachments(emailId);
                var attachmentPaths = (attachments ?? string.Empty)
                    .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var requestPath = NormalizeObjectPath(request.AttachmentPath);
                var matched = attachmentPaths.Any(path => NormalizeObjectPath(path) == requestPath);
                if (!matched)
                {
                    return Result<EmailAttachmentFileDto>.Failure(404, _localization.ReturnMsg($"{_this}AttachmentNotFound"));
                }

                var bytes = await _minioService.DownloadBytesAsync(requestPath);
                var fileName = Path.GetFileName(requestPath);
                if (string.IsNullOrWhiteSpace(fileName))
                {
                    fileName = "attachment";
                }

                var file = new EmailAttachmentFileDto
                {
                    FileBytes = bytes,
                    FileName = fileName,
                };
                return Result<EmailAttachmentFileDto>.Ok(file, "");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                return Result<EmailAttachmentFileDto>.Failure(500, _localization.ReturnMsg($"{_this}AttachmentDownloadFailed"));
            }
        }

        /// <summary>
        /// 统一对象路径格式：去掉 minio:// 前缀和前导 /
        /// </summary>
        /// <param name="path"></param>
        /// <returns></returns>
        private static string NormalizeObjectPath(string path)
        {
            path = path.Trim();
            if (path.StartsWith("minio://", StringComparison.OrdinalIgnoreCase))
            {
                path = path["minio://".Length..];
            }
            return path.TrimStart('/');
        }
    }
}
