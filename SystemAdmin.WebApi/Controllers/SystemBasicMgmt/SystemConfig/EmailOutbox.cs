using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemConfig.Queries;
using SystemAdmin.Service.SystemBasicMgmt.SystemConfig;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.SystemBasicMgmt.SystemConfig
{
    /// <summary>
    /// 邮件发件箱接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/SystemBasicMgmt/SystemConfig/[controller]/[action]")]
    [ApiController]
    public class EmailOutbox : ControllerBase
    {
        private readonly EmailOutboxService _emailOutboxService;

        public EmailOutbox(EmailOutboxService emailOutboxService)
        {
            _emailOutboxService = emailOutboxService;
        }

        [HttpPost]
        [Tags("系统基础管理-系统设定模块")]
        [EndpointSummary("[邮件发送记录] 查询邮件发送记录分页")]
        public async Task<ResultPaged<EmailOutboxDto>> GetEmailOutboxPage([FromBody] GetEmailOutboxPage getPage)
        {
            return await _emailOutboxService.GetEmailOutboxPage(getPage);
        }

        [HttpPost]
        [Tags("系统基础管理-系统设定模块")]
        [EndpointSummary("[邮件发送记录] 查询邮件发送记录详情")]
        public async Task<Result<EmailOutboxDetailDto?>> GetEmailOutboxEntity([FromBody] GetEmailOutboxEntity getEntity)
        {
            return await _emailOutboxService.GetEmailOutboxEntity(getEntity);
        }

        [HttpPost]
        [Tags("系统基础管理-系统设定模块")]
        [EndpointSummary("[邮件发送记录] 邮件发送状态下拉")]
        public async Task<Result<List<EmailOutboxStatusDropDto>>> GetStatusDrop()
        {
            return await _emailOutboxService.GetStatusDrop();
        }

        [HttpPost]
        [Tags("系统基础管理-系统设定模块")]
        [EndpointSummary("[邮件发送记录] 下载邮件附件")]
        public async Task<IActionResult> DownloadAttachment([FromBody] DownloadEmailAttachment request)
        {
            var result = await _emailOutboxService.DownloadAttachment(request);
            if (result.Code != 200)
            {
                return StatusCode(result.Code, result);
            }
            return File(result.Data!.FileBytes, "application/octet-stream", result.Data.FileName);
        }
    }
}
