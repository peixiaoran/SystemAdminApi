using Microsoft.Extensions.Logging;
using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.CustMat.SalesMgmt.Commands;
using SystemAdmin.Model.CustMat.SalesMgmt.Dto;
using SystemAdmin.Model.CustMat.SalesMgmt.Entity;
using SystemAdmin.Model.CustMat.SalesMgmt.Queries;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Queries;
using SystemAdmin.Repository.CustMat.SalesMgmt;

namespace SystemAdmin.Service.CustMat.SalesMgmt
{
    public class SalesUserService
    {
        private readonly CurrentUser _loginuser;
        private readonly ILogger<SalesUserService> _logger;
        private readonly SqlSugarScope _db;
        private readonly SalesUserRepository _salesUserRepository;
        private readonly LocalizationService _localization;
        private readonly string _this = "CustMat.Sales.SalesUser";

        public SalesUserService(CurrentUser loginuser, ILogger<SalesUserService> logger, SqlSugarScope db, SalesUserRepository salesUserRepository, LocalizationService localization)
        {
            _loginuser = loginuser;
            _logger = logger;
            _db = db;
            _salesUserRepository = salesUserRepository;
            _localization = localization;
        }

        /// <summary>
        /// 新增业务人员
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> InsertSalesUser(SalesUserUpsert upsert)
        {
            var salesUserId = long.Parse(upsert.SalesUserId);
            var exists = await _salesUserRepository.ExistsSalesUser(salesUserId);
            if (exists)
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}Duplicate"));

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                var entity = new SalesUserEntity()
                {
                    SalesUserId = salesUserId,
                    SalesDeptId = long.Parse(upsert.SalesDeptId),
                    SalesType = upsert.SalesType,
                    CreatedBy = _loginuser.UserId,
                    CreatedDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                };
                var count = await _salesUserRepository.InsertSalesUser(entity);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}InsertSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}InsertFailed"));
        }

        /// <summary>
        /// 删除业务人员
        /// </summary>
        /// <param name="salesUserId"></param>
        /// <returns></returns>
        public async Task<Result<int>> DeleteSalesUser(string salesUserId)
        {
            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                var count = await _salesUserRepository.DeleteSalesUser(long.Parse(salesUserId));
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}DeleteSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}DeleteFailed"));
        }

        /// <summary>
        /// 修改业务人员
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> UpdateSalesUser(SalesUserUpsert upsert)
        {
            var salesUserId = long.Parse(upsert.SalesUserId);
            var originalSalesUserId = string.IsNullOrEmpty(upsert.OriginalSalesUserId) ? salesUserId : long.Parse(upsert.OriginalSalesUserId);

            // 人员变更时，需校验新选择的人员是否已被配置为业务人员，避免重复配置
            if (salesUserId != originalSalesUserId)
            {
                var exists = await _salesUserRepository.ExistsSalesUser(salesUserId);
                if (exists)
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}Duplicate"));
            }

            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                var entity = new SalesUserEntity()
                {
                    SalesUserId = salesUserId,
                    SalesDeptId = long.Parse(upsert.SalesDeptId),
                    SalesType = upsert.SalesType,
                    ModifiedBy = _loginuser.UserId,
                    ModifiedDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                };
                var count = await _salesUserRepository.UpdateSalesUser(entity, originalSalesUserId);
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_this}UpdateSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_this}UpdateFailed"));
        }

        /// <summary>
        /// 查询业务人员实体
        /// </summary>
        /// <param name="salesUserId"></param>
        /// <returns></returns>
        public async Task<Result<SalesUserDto>> GetSalesUserEntity(string salesUserId)
        {
            var entity = await _salesUserRepository.GetSalesUserEntity(long.Parse(salesUserId));
            return Result<SalesUserDto>.Ok(entity, "");
        }

        /// <summary>
        /// 查询业务人员分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<SalesUserDto>> GetSalesUserPage(GetSalesUserPage getPage)
        {
            return await _salesUserRepository.GetSalesUserPage(getPage);
        }

        /// <summary>
        /// 业务类型下拉
        /// </summary>
        /// <returns></returns>
        public async Task<Result<List<SalesTypeDropDto>>> GetSalesTypeDrop()
        {
            var drop = await _salesUserRepository.GetSalesTypeDrop();
            return Result<List<SalesTypeDropDto>>.Ok(drop, "");
        }

        /// <summary>
        /// 业务人员部门下拉分页
        /// </summary>
        /// <returns></returns>
        public async Task<ResultPaged<DepartmentDropDto>> GetSalesUserDepartmentPage()
        {
            return await _salesUserRepository.GetSalesUserDepartmentPage();
        }

        /// <summary>
        /// 查询用户分页
        /// </summary>
        /// <param name="getPage"></param>
        /// <returns></returns>
        public async Task<ResultPaged<SalesUserPageDto>> GetUserPage(GetUserInfoPage getPage)
        {
            return await _salesUserRepository.GetUserPage(getPage);
        }
    }
}
