using SystemAdmin.Model.FormBusiness.CompreQuery.Dto;
using SystemAdmin.Model.FormBusiness.CompreQuery.Queries;
using SystemAdmin.Repository.FormBusiness.CompreQuery;

namespace SystemAdmin.Service.FormBusiness.CompreQuery
{
    /// <summary>
    /// 综合统计报表服务类
    /// </summary>
    public class StatisticsReportService
    {
        private readonly StatisticsReportRepository _statisticsReportRepo;

        public StatisticsReportService(StatisticsReportRepository statisticsReportRepo)
        {
            _statisticsReportRepo = statisticsReportRepo;
        }

        /// <summary>
        /// 表单组别下拉
        /// </summary>
        public async Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
        {
            var drop = await _statisticsReportRepo.GetFormGroupDrop();
            return Result<List<FormGroupDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 表单类别下拉
        /// </summary>
        public async Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop(string formGroupId)
        {
            var drop = await _statisticsReportRepo.GetFormTypeDrop(long.Parse(formGroupId));
            return Result<List<FormTypeDropDto>>.Ok(drop);
        }

        /// <summary>
        /// 查询综合统计报表
        /// </summary>
        public async Task<Result<StatisticsReportDto>> GetStatisticsReport(GetStatisticsReportQuery getquery)
        {
            var report = await _statisticsReportRepo.GetStatisticsReport(getquery);
            return Result<StatisticsReportDto>.Ok(report);
        }
    }
}
