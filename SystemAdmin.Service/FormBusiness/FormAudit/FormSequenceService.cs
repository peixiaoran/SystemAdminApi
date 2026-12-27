using Microsoft.Extensions.Logging;
using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.FormBusiness.FormAudit.Dto;
using SystemAdmin.Model.FormBusiness.FormAudit.Queries;
using SystemAdmin.Repository.FormBusiness.FormAudit;
using SystemAdmin.Service.FormBusiness.FormBasicInfo;

namespace SystemAdmin.Service.FormBusiness.FormAudit
{
    /// <summary>
    /// 表单编号序列服务类
    /// </summary>
    public class FormSequenceService
    {
        private readonly ILogger<FormTypeService> _logger;
        private readonly FormSequenceRepository _formSequenceRepo;

        public FormSequenceService(CurrentUser loginuser, ILogger<FormTypeService> logger, SqlSugarScope db, FormSequenceRepository formSequenceRepo, LocalizationService localization)
        {
            _logger = logger;
            _formSequenceRepo = formSequenceRepo;
        }

        /// <summary>
        /// 查询表单计数信息分页
        /// </summary>
        public async Task<ResultPaged<FormSequenceDto>> GetFormCountingPage(GetFormSequencePage getPage)
        {
            return await _formSequenceRepo.GetFormCountingPage(getPage);
        }
    }
}
