using Microsoft.Extensions.Logging;
using SystemAdmin.Model.FormBusiness.FormOperate.Dto;
using SystemAdmin.Model.FormBusiness.FormOperate.Queries;
using SystemAdmin.Repository.FormBusiness.FormOperate;

namespace SystemAdmin.Service.FormBusiness.FormOperate
{
    public class ApplyFormService
    {
        private readonly ILogger<ApplyFormService> _logger;
        private readonly ApplyFormRepository applyFormRepo;

        public ApplyFormService(ILogger<ApplyFormService> logger, ApplyFormRepository applyFormRepo)
        {
            _logger = logger;
            this.applyFormRepo = applyFormRepo;
        }

        /// <summary>
        /// 表单组别下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
        {
            var drop = await applyFormRepo.GetFormGroupDrop();
            return Result<List<FormGroupDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 查询申请表单分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<ApplyFormInfoDto>> GetApplyFormPage(getPage getPage)
        {
            return await applyFormRepo.GetApplyFormPage(getPage);
        }
    }
}
