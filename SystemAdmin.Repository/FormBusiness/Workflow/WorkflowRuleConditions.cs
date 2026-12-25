using SqlSugar;
using SystemAdmin.Model.FormBusiness.Forms.LeaveRequest.Entity;
using SystemAdmin.Model.FormBusiness.Forms.SealApplication.Entity;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 工作流规则条件
    /// </summary>
    public class WorkflowRuleConditions
    {
        private readonly SqlSugarScope _db;

        private readonly Dictionary<string, Func<long, Task<bool>>> _registry;

        public WorkflowRuleConditions(SqlSugarScope db)
        {
            _db = db;

            _registry = new Dictionary<string, Func<long, Task<bool>>>(StringComparer.OrdinalIgnoreCase)
            {
                [nameof(LessOver3)] = LessOver3,
                [nameof(MoreOver3)] = MoreOver3,
                // 用印申请单
                [nameof(SealLargeContract)] = SealLargeContract,
                [nameof(SealVoidOrOtherSeal)] = SealVoidOrOtherSeal,
                [nameof(SealContract)] = SealContract,
                [nameof(SealNonContract)] = SealNonContract,
            };
        }

        public async Task<bool> Resolve(string guidance, long formId)
        {
            if (string.IsNullOrWhiteSpace(guidance))
            {
                return true;
            }

            if (!_registry.TryGetValue(guidance, out var handler))
            {
                return false;
            }

            return await handler(formId);
        }

        #region 请假单

        public async Task<bool> LessOver3(long formId)
        {
            var leave = await _db.Queryable<LeaveRequestEntity>()
                                 .With(SqlWith.NoLock)
                                 .FirstAsync(x => x.FormId == formId);

            return leave != null && leave.LeaveHours <= 24;
        }

        public async Task<bool> MoreOver3(long formId)
        {
            var leave = await _db.Queryable<LeaveRequestEntity>()
                                 .With(SqlWith.NoLock)
                                 .FirstAsync(x => x.FormId == formId);

            return leave != null && leave.LeaveHours > 24;
        }

        #endregion

        #region 用印申请单

        /// <summary>
        /// 大额合约用印：合约且含税金额（缺省取未税）达到 100,000
        /// </summary>
        public async Task<bool> SealLargeContract(long formId)
        {
            var seal = await GetSealApplication(formId);
            if (seal == null || seal.IsContract != true)
            {
                return false;
            }

            return (seal.AmountInclTax ?? seal.AmountExclTax ?? 0) >= 100000m;
        }

        /// <summary>
        /// 作废或特殊印章用印：填写作废单号或印章类别勾选其他
        /// </summary>
        public async Task<bool> SealVoidOrOtherSeal(long formId)
        {
            var seal = await GetSealApplication(formId);
            if (seal == null)
            {
                return false;
            }

            return !string.IsNullOrWhiteSpace(seal.VoidOrderNo) || seal.SealOther;
        }

        /// <summary>
        /// 合约用印
        /// </summary>
        public async Task<bool> SealContract(long formId)
        {
            var seal = await GetSealApplication(formId);
            return seal != null && seal.IsContract == true;
        }

        /// <summary>
        /// 非合约用印
        /// </summary>
        public async Task<bool> SealNonContract(long formId)
        {
            var seal = await GetSealApplication(formId);
            return seal != null && seal.IsContract == false;
        }

        private async Task<SealApplicationEntity?> GetSealApplication(long formId)
        {
            return await _db.Queryable<SealApplicationEntity>()
                            .With(SqlWith.NoLock)
                            .FirstAsync(x => x.FormId == formId);
        }

        #endregion
    }
}