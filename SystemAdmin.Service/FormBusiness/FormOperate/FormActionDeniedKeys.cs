using SystemAdmin.Common.Enums.FormBusiness;

namespace SystemAdmin.Service.FormBusiness.FormOperate
{
    /// <summary>
    /// 作废与撤回操作的拒绝原因多语言键
    /// </summary>
    internal static class FormActionDeniedKeys
    {
        /// <summary>
        /// 撤回被拒绝
        /// </summary>
        internal static string Withdraw(FormActionDeniedReason reason) => reason switch
        {
            FormActionDeniedReason.NotFound => "WithdrawNotFound",
            FormActionDeniedReason.NotApplicant => "WithdrawNotOwner",
            FormActionDeniedReason.RejectedToStart => "WithdrawRejectedToStart",
            _ => "NotCanWithdraw",
        };

        /// <summary>
        /// 作废被拒绝
        /// </summary>
        internal static string Voided(FormActionDeniedReason reason) => reason switch
        {
            FormActionDeniedReason.NotFound => "VoidedNotFound",
            FormActionDeniedReason.NotApplicant => "VoidedNotOwner",
            _ => "NotCanVoided",
        };

        /// <summary>
        /// 撤回并作废被拒绝
        /// </summary>
        internal static string WithdrawAndVoid(FormActionDeniedReason reason) => reason switch
        {
            FormActionDeniedReason.NotFound => "WithdrawAndVoidNotFound",
            FormActionDeniedReason.NotApplicant => "WithdrawAndVoidNotOwner",
            _ => "NotCanWithdrawAndVoid",
        };

        /// <summary>
        /// 删除已作废单据被拒绝
        /// </summary>
        internal static string DeleteVoided(FormActionDeniedReason reason) => reason switch
        {
            FormActionDeniedReason.NotFound => "VoidedDeleteNotFound",
            FormActionDeniedReason.NotApplicant => "VoidedDeleteNotOwner",
            _ => "VoidedDeleteNotVoided",
        };
    }
}
