using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 审批记录轮次：以最后一次撤回为分界，之前的记录属于上一轮、视为作废
    /// </summary>
    internal static class ReviewRound
    {
        /// <summary>
        /// 本轮起点：最后一次撤回的审批时间；从未撤回返回 null（全部记录都属于本轮）
        /// </summary>
        internal static DateTime? Start(IEnumerable<(string reviewResult, DateTime reviewDateTime)> records)
        {
            string withdraw = ReviewResult.Withdraw.ToEnumString();
            DateTime? start = null;

            foreach (var (reviewResult, reviewDateTime) in records)
            {
                if (reviewResult == withdraw && (start == null || reviewDateTime > start.Value))
                {
                    start = reviewDateTime;
                }
            }

            return start;
        }

        /// <summary>
        /// 是否属于本轮；撤回记录本身属于新一轮，保留在时间线上展示
        /// </summary>
        internal static bool IsEffective(DateTime reviewDateTime, DateTime? roundStart)
        {
            return roundStart == null || reviewDateTime >= roundStart.Value;
        }
    }
}
