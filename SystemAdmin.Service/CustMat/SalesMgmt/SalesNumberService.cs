using Microsoft.Extensions.Logging;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.CustMat.SalesMgmt.Dto;
using SystemAdmin.Model.CustMat.SalesMgmt.Queries;
using SystemAdmin.Repository.CustMat.SalesMgmt;

namespace SystemAdmin.Service.CustMat.SalesMgmt
{
    /// <summary>
    /// 业务负责料号服务类
    /// </summary>
    public class SalesNumberService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<SalesNumberService> _logger;
        private readonly SalesNumberRepository _salesNumberRepository;

        public SalesNumberService(CurrentUser loginuser, ILogger<SalesNumberService> logger, SalesNumberRepository salesNumberRepository)
        {
            _loginuser = loginuser;
            _logger = logger;
            _salesNumberRepository = salesNumberRepository;
        }

        /// <summary>
        /// 查询业务负责料号分页
        /// </summary>
        public async Task<ResultPaged<SalesNumberDto>> GetSalesNumberPage(GetSalesNumberPage getPage)
        {
            return await _salesNumberRepository.GetSalesNumberPage(getPage, _loginuser.UserId);
        }

        /// <summary>
        /// 根据公司料号查询详情
        /// </summary>
        public async Task<Result<CompanyNumberDetailDto>> GetPartNumberDetail(string partNumber)
        {
            var entity = await _salesNumberRepository.GetPartNumberDetail(partNumber);
            return Result<CompanyNumberDetailDto>.Ok(entity, "");
        }
    }
}
