using Microsoft.Extensions.Logging;
using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Repository.FormBusiness.CompreQuery;

namespace SystemAdmin.Service.FormBusiness.CompreQuery
{
    public class GeneralQueryService
    {
        private readonly ILogger<GeneralQueryService> _logger;
        private readonly GeneralQueryRepository _generalQueryRepo;

        public GeneralQueryService(ILogger<GeneralQueryService> logger, GeneralQueryRepository generalQueryRepo)
        {
            _logger = logger;
            _generalQueryRepo = generalQueryRepo;
        }

        /// <summary>
        /// 表单组别下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
        {
            var drop = await _generalQueryRepo.GetFormGroupDrop();
            return Result<List<FormGroupDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 表单类别下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop(string formGroupId)
        {
            var drop = await _generalQueryRepo.GetFormTypeDrop(long.Parse(formGroupId));
            return Result<List<FormTypeDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 表单状态下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<FormStatusDropDto>>> GetFormStatusDrop()
        {
            var drop = await _generalQueryRepo.GetFormStatusDrop();
            return Result<List<FormStatusDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 综合查询表单分页
        /// </summary>
        /// <returns></returns>
        public async Task<ResultPaged<FormQueryDto>> GetGeneralQueryPage(GetGeneralQueryPage getpage)
        {
            return await _generalQueryRepo.GetGeneralQueryPage(getpage);
        }

        /// <summary>
        /// 查询待审批人用户
        /// </summary>
        /// <param name="formId"></param>
        /// <returns></returns>
        public async Task<Result<List<FormPendingUserDto>>> GetFormPendingUsers(string formId)
        {
            var list = await _generalQueryRepo.GetFormPendingUsers(long.Parse(formId));
            return Result<List<FormPendingUserDto>>.Ok(list);
        }
    }
}
