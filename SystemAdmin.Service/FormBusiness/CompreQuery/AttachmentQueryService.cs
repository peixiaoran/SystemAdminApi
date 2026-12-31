using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Repository.FormBusiness.CompreQuery;

namespace SystemAdmin.Service.FormBusiness.CompreQuery
{
    /// <summary>
    /// 附件查询服务类
    /// </summary>
    public class AttachmentQueryService
    {
        private readonly AttachmentQueryRepository _attachmentQueryRepo;

        public AttachmentQueryService(AttachmentQueryRepository attachmentQueryRepo)
        {
            _attachmentQueryRepo = attachmentQueryRepo;
        }

        /// <summary>
        /// 表单组别下拉
        /// </summary>
        public async Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
        {
            var drop = await _attachmentQueryRepo.GetFormGroupDrop();
            return Result<List<FormGroupDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 表单类别下拉
        /// </summary>
        public async Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop(string formGroupId)
        {
            var drop = await _attachmentQueryRepo.GetFormTypeDrop(long.Parse(formGroupId));
            return Result<List<FormTypeDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 查询附件分页
        /// </summary>
        public async Task<ResultPaged<AttachmentQueryDto>> GetAttachmentPage(GetAttachmentQueryPage getpage)
        {
            return await _attachmentQueryRepo.GetAttachmentPage(getpage);
        }
    }
}
