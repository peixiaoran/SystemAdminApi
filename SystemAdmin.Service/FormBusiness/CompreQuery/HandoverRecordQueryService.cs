using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Repository.FormBusiness.CompreQuery;

namespace SystemAdmin.Service.FormBusiness.CompreQuery
{
    /// <summary>
    /// 审批交接记录查询服务类
    /// </summary>
    public class HandoverRecordQueryService
    {
        private readonly HandoverRecordQueryRepository _handoverRecordQueryRepo;

        public HandoverRecordQueryService(HandoverRecordQueryRepository handoverRecordQueryRepo)
        {
            _handoverRecordQueryRepo = handoverRecordQueryRepo;
        }

        /// <summary>
        /// 查询交接记录分页
        /// </summary>
        public async Task<ResultPaged<HandoverRecordQueryDto>> GetHandoverRecordPage(GetHandoverRecordQuery getpage)
        {
            return await _handoverRecordQueryRepo.GetHandoverRecordPage(getpage);
        }
    }
}
