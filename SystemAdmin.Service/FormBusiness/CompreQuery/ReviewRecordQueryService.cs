using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Repository.FormBusiness.CompreQuery;

namespace SystemAdmin.Service.FormBusiness.CompreQuery
{
    /// <summary>
    /// 审批记录查询服务类
    /// </summary>
    public class ReviewRecordQueryService
    {
        private readonly ReviewRecordQueryRepository _reviewRecordQueryRepo;

        public ReviewRecordQueryService(ReviewRecordQueryRepository reviewRecordQueryRepo)
        {
            _reviewRecordQueryRepo = reviewRecordQueryRepo;
        }

        /// <summary>
        /// 表单组别下拉
        /// </summary>
        public async Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
        {
            var drop = await _reviewRecordQueryRepo.GetFormGroupDrop();
            return Result<List<FormGroupDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 表单类别下拉
        /// </summary>
        public async Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop(string formGroupId)
        {
            var drop = await _reviewRecordQueryRepo.GetFormTypeDrop(long.Parse(formGroupId));
            return Result<List<FormTypeDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 审批结果下拉
        /// </summary>
        public async Task<Result<List<DictionaryDropDto>>> GetReviewResultDrop()
        {
            var drop = await _reviewRecordQueryRepo.GetReviewResultDrop();
            return Result<List<DictionaryDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 审批类型下拉
        /// </summary>
        public async Task<Result<List<DictionaryDropDto>>> GetReviewTypeDrop()
        {
            var drop = await _reviewRecordQueryRepo.GetReviewTypeDrop();
            return Result<List<DictionaryDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 查询审批记录分页
        /// </summary>
        public async Task<ResultPaged<ReviewRecordQueryDto>> GetReviewRecordPage(GetReviewRecordPage getpage)
        {
            return await _reviewRecordQueryRepo.GetReviewRecordPage(getpage);
        }
    }
}
