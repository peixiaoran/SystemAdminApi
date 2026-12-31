using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Repository.FormBusiness.CompreQuery;

namespace SystemAdmin.Service.FormBusiness.CompreQuery
{
    /// <summary>
    /// 高级组合查询服务类
    /// </summary>
    public class AdvancedQueryService
    {
        private readonly AdvancedQueryRepository _advancedQueryRepo;

        public AdvancedQueryService(AdvancedQueryRepository advancedQueryRepo)
        {
            _advancedQueryRepo = advancedQueryRepo;
        }

        /// <summary>
        /// 表单组别下拉
        /// </summary>
        public async Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
        {
            var drop = await _advancedQueryRepo.GetFormGroupDrop();
            return Result<List<FormGroupDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 表单类别下拉
        /// </summary>
        public async Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop(string formGroupId)
        {
            var drop = await _advancedQueryRepo.GetFormTypeDrop(long.Parse(formGroupId));
            return Result<List<FormTypeDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 表单状态下拉
        /// </summary>
        public async Task<Result<List<FormStatusDropDto>>> GetFormStatusDrop()
        {
            var drop = await _advancedQueryRepo.GetFormStatusDrop();
            return Result<List<FormStatusDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 查询高级组合查询分页
        /// </summary>
        public async Task<ResultPaged<FormQueryDto>> GetAdvancedQueryPage(GetAdvancedQueryPage getpage)
        {
            return await _advancedQueryRepo.GetAdvancedQueryPage(getpage);
        }
    }
}
