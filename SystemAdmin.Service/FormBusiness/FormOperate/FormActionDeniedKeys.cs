using SystemAdmin.Common.Enums.FormBusiness;

namespace SystemAdmin.Service.FormBusiness.FormOperate
{
    /// <summary>
    /// 作废 / 撤回被拒绝的原因 → 多语言 key 后缀（与 FormBusiness.FormOperate.FormPending 前缀拼接）
    /// </summary>
    internal static class FormActionDeniedKeys
    {
        /// <summary>撤回被拒绝</summary>
        internal static string Withdraw(FormActionDeniedReason reason) => reason switch
        {
            FormActionDeniedReason.NotFound => "WithdrawNotFound",
            FormActionDeniedReason.NotApplicant => "WithdrawNotOwner",
            FormActionDeniedReason.RejectedToStart => "WithdrawRejectedToStart",
            _ => "NotCanWithdraw",
        };

        /// <summary>作废被拒绝</summary>
        internal static string Voided(FormActionDeniedReason reason) => reason switch
        {
            FormActionDeniedReason.NotFound => "VoidedNotFound",
            FormActionDeniedReason.NotApplicant => "VoidedNotOwner",
            _ => "NotCanVoided",
        };

        /// <summary>撤回并作废被拒绝</summary>
        internal static string WithdrawAndVoid(FormActionDeniedReason reason) => reason switch
        {
            FormActionDeniedReason.NotFound => "WithdrawAndVoidNotFound",
            FormActionDeniedReason.NotApplicant => "WithdrawAndVoidNotOwner",
            _ => "NotCanWithdrawAndVoid",
        };

        /// <summary>删除已作废单据被拒绝</summary>
        internal static string DeleteVoided(FormActionDeniedReason reason) => reason switch
        {
            FormActionDeniedReason.NotFound => "VoidedDeleteNotFound",
            FormActionDeniedReason.NotApplicant => "VoidedDeleteNotOwner",
            _ => "VoidedDeleteNotVoided",
        };
    }
}
