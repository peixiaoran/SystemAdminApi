using SqlSugar;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 签核参与人范围：登录用户本人及其当前有效期内的被代理人
    /// </summary>
    internal static class ReviewAudience
    {
        /// <summary>
        /// 可消费待签的身份：本人加有效期内的被代理人
        /// </summary>
        internal static async Task<List<long>> ValidReviewUserIdsAsync(SqlSugarScope db, long loginUserId)
        {
            var userIds = await db.Queryable<UserAgentEntity>()
                                  .With(SqlWith.NoLock)
                                  .Where(agent => agent.AgentUserId == loginUserId &&
                                                  agent.StartTime <= DateTime.Now &&
                                                  agent.EndTime >= DateTime.Now)
                                  .Select(agent => agent.SubstituteUserId)
                                  .ToListAsync();

            userIds.Add(loginUserId);

            return userIds;
        }
    }
}
