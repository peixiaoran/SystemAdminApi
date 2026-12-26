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

        private static readonly Dictionary<string, Func<SealApplicationEntity, bool>> LeadSealRules =
            new(StringComparer.OrdinalIgnoreCase)
            {
                [nameof(FinCapital)] = FinCapital,
                [nameof(FinLease)] = FinLease,
                [nameof(FinExport)] = FinExport,
                [nameof(FinReconcile)] = FinReconcile,
                [nameof(RetiredFinCapital)] = RetiredFinCapital,
                [nameof(RetiredFinLease)] = RetiredFinLease,
                [nameof(RetiredFinExport)] = RetiredFinExport,
                [nameof(RetiredFinReconcile)] = RetiredFinReconcile,
                [nameof(SealLeadSalesNDA)] = SealLeadSalesNDA,
                [nameof(SealLeadDualSite)] = SealLeadDualSite,
                [nameof(SealLeadMonthlyLease)] = SealLeadMonthlyLease,
                [nameof(SealLeadEquipDocs)] = SealLeadEquipDocs,
                [nameof(SealLeadProjectQuote)] = SealLeadProjectQuote,
                [nameof(SealLeadServices)] = SealLeadServices,
                [nameof(SealLeadSettlement)] = SealLeadSettlement,
                [nameof(SealLeadDelivery)] = SealLeadDelivery,
            };

        // 同一次选路共用表单快照，逐条判断时不重复查询。
        public Func<string, Task<bool>> ForForm(long formId)
        {
            var seal = new Lazy<Task<SealApplicationEntity?>>(() => GetSealApplication(formId));
            return async guidance =>
            {
                if (string.IsNullOrWhiteSpace(guidance)) return true;
                if (LeadSealRules.TryGetValue(guidance, out var matches))
                    return await seal.Value is { } application && matches(application);
                return await ResolveRegistered(guidance, formId);
            };
        }

        private static bool FinCapital(SealApplicationEntity s) =>
            s.IsContract == true && s.ContractTypeFixedAsset && (s.AmountInclTax ?? s.AmountExclTax) >= 100000m
            && s.ReqDocQuotation && (s.AcceptanceDefined == false || !s.ReqDocAcceptance);

        private static bool FinLease(SealApplicationEntity s) =>
            s.IsContract == true && s.ContractTypeLease && s.ContractPriceType == "Monthly"
            && (s.AmountInclTax ?? s.AmountExclTax) >= 30000m && (s.SealContract || s.SealOfficial);

        private static bool FinExport(SealApplicationEntity s) =>
            s.IsContract == false && s.NonContractCustoms && s.NonContractInvoice
            && (s.NonContractPacking || s.NonContractStatement) && s.SealOfficial;

        private static bool FinReconcile(SealApplicationEntity s) =>
            s.IsContract == false && s.NonContractInvoice && s.NonContractStatement
            && s.NonContractAcceptance && (s.SealStamp || s.SealOfficial);

        // 归档规则单独注册，便于按数据库导向直接定位。
        private static bool RetiredFinCapital(SealApplicationEntity s) =>
            s.IsContract == true && s.ContractTypeFixedAsset && (s.AmountInclTax ?? s.AmountExclTax) >= 100000m
            && s.ReqDocQuotation && (s.AcceptanceDefined == false || !s.ReqDocAcceptance);

        private static bool RetiredFinLease(SealApplicationEntity s) =>
            s.IsContract == true && s.ContractTypeLease && s.ContractPriceType == "Monthly"
            && (s.AmountInclTax ?? s.AmountExclTax) >= 30000m && (s.SealContract || s.SealOfficial);

        private static bool RetiredFinExport(SealApplicationEntity s) =>
            s.IsContract == false && s.NonContractCustoms && s.NonContractInvoice
            && (s.NonContractPacking || s.NonContractStatement) && s.SealOfficial;

        private static bool RetiredFinReconcile(SealApplicationEntity s) =>
            s.IsContract == false && s.NonContractInvoice && s.NonContractStatement
            && s.NonContractAcceptance && (s.SealStamp || s.SealOfficial);

        private static bool SealLeadSalesNDA(SealApplicationEntity s) =>
            s.IsContract == true && s.ContractTypeConfidential
                    && s.ContractTypeSales && (s.SealOfficial || s.SealContract);

        private static bool SealLeadDualSite(SealApplicationEntity s) =>
            s.IsContract == true && s.SealLocationLocal && s.SealLocationTaipei
                    && s.SealOfficial && (s.SealStamp || s.SealSigningBar);

        private static bool SealLeadMonthlyLease(SealApplicationEntity s) =>
            s.IsContract == true && s.ContractTypeLease
                    && s.ContractPriceType == "Monthly" && (s.AmountInclTax ?? s.AmountExclTax) >= 20000m;

        private static bool SealLeadEquipDocs(SealApplicationEntity s) =>
            s.IsContract == true && s.ContractTypeFixedAsset
                    && s.AcceptanceDefined == true && s.ReqDocSpec && !s.ReqDocAcceptance;

        private static bool SealLeadProjectQuote(SealApplicationEntity s) =>
            s.IsContract == true && s.ContractTypeContracting
                    && s.ContractPriceType == "Total" && s.ReqDocQuotation && (s.AmountInclTax ?? s.AmountExclTax) >= 30000m;

        private static bool SealLeadServices(SealApplicationEntity s) =>
            s.IsContract == true && s.ContractTypeMaintenance
                    && (s.ContractTypeSupplier || s.ContractTypeLabor) && s.SealContract;

        private static bool SealLeadSettlement(SealApplicationEntity s) =>
            s.IsContract == false && s.NonContractInvoice
                    && s.NonContractStatement && (s.SealOfficial || s.SealStamp);

        private static bool SealLeadDelivery(SealApplicationEntity s) =>
            s.IsContract == false && s.NonContractAcceptance
                    && s.NonContractPacking && (s.SealOfficial || s.SealSigningBar);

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
                [nameof(SealLeadContractRisk)] = SealLeadContractRisk,
                [nameof(SealLeadSpecialUse)] = SealLeadSpecialUse,
            };
        }

        public Task<bool> Resolve(string guidance, long formId) => ForForm(formId)(guidance);

        private async Task<bool> ResolveRegistered(string guidance, long formId)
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

        public async Task<bool> SealLeadContractRisk(long formId)
        {
            var seal = await GetSealApplication(formId);
            if (seal?.IsContract != true) return false;

            var amount = seal.AmountInclTax ?? seal.AmountExclTax;
            return amount >= 100000m
                || (amount >= 50000m && seal.ContractTypeFixedAsset && seal.AcceptanceDefined == false);
        }

        public async Task<bool> SealLeadSpecialUse(long formId)
        {
            var seal = await GetSealApplication(formId);
            if (seal == null) return false;

            return !string.IsNullOrWhiteSpace(seal.VoidOrderNo) || seal.SealOther
                || (seal.IsContract == false && seal.NonContractCustoms
                    && (seal.NonContractPacking || seal.NonContractInvoice) && seal.SealOfficial);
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
