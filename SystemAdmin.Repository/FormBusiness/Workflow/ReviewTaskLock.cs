using SqlSugar;
using SystemAdmin.CommonSetup.Security;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 审批流转与交接的事务锁
    /// </summary>
    public static class ReviewTaskLock
    {
        /// <summary>
        /// 获取共享或排他锁，须在事务内且锁定单据行前调用
        /// </summary>
        public static async Task AcquireAsync(SqlSugarScope db, LocalizationService localization, bool exclusive = false)
        {
            int code = await db.Ado.GetIntAsync(
                "DECLARE @code INT; EXEC @code = sp_getapplock @Resource = @Resource, @LockMode = @Mode, @LockOwner = 'Transaction', @LockTimeout = 10000; SELECT @code;",
                new SugarParameter("@Resource", "Workflow:ReviewTaskHandover"),
                new SugarParameter("@Mode", exclusive ? "Exclusive" : "Shared"));
            if (code < 0)
                throw new InvalidOperationException(localization.ReturnMsg("FormBusiness.Workflow.ReviewTaskHandoverBusy"));
        }
    }
}
