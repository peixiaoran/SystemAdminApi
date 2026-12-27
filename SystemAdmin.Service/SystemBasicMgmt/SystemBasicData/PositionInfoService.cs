using Microsoft.Extensions.Logging;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Repository.SystemBasicMgmt.SystemBasicData;

namespace SystemAdmin.Service.SystemBasicMgmt.SystemBasicData
{
    /// <summary>
    /// 职级资料服务类
    /// </summary>
    public class PositionInfoService
    {
        private readonly ILogger<PositionInfoService> _logger;
        private readonly PositionInfoRepository _userPositionRepo;

        public PositionInfoService(ILogger<PositionInfoService> logger, PositionInfoRepository userPositionRepo)
        {
            _logger = logger;
            _userPositionRepo = userPositionRepo;
        }

        /// <summary>
        /// 查询职级实体
        /// </summary>
        public async Task<Result<PositionInfoDto>> GetPositionInfoEntity(string positionId)
        {
            var entity = await _userPositionRepo.GetPositionInfoEntity(long.Parse(positionId));
            return Result<PositionInfoDto>.Ok(entity, "");
        }

        /// <summary>
        /// 查询职级列表
        /// </summary>
        public async Task<Result<List<PositionInfoDto>>> GetPositionInfoList()
        {
            var list = await _userPositionRepo.GetPositionInfoList();
            return Result<List<PositionInfoDto>>.Ok(list, "");
        }
    }
}
