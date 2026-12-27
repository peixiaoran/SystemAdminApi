using SqlSugar;
using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Model.FormBusiness.FormOperate.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewAction.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 签核参与人范围：登录用户本人及其当前有效期内的被代理人
    /// </summary>
    internal static class ReviewAudience
    {
        /// <summary>
        /// 待签归属人本人操作只记本人身份；代理人仅取得自己代理的身份
        /// </summary>
        internal static List<UserAppointment> FromPending(IEnumerable<PendingReviewEntity> pending,
            List<UserAgentEntity> agents, long? reviewUserId)
        {
            return pending.SelectMany(task =>
            {
                if (task.ReviewUserId == reviewUserId)
                    return new List<UserAppointment> { new() { ReviewUserId = task.ReviewUserId, AppointmentType = task.AppointmentType.ToActualAppointment() } };
                var delegates = agents.Where(agent => agent.SubstituteUserId == task.ReviewUserId &&
                    (!reviewUserId.HasValue || agent.AgentUserId == reviewUserId)).ToList();
                if (delegates.Count == 0)
                    return reviewUserId.HasValue ? new List<UserAppointment>() :
                        new List<UserAppointment> { new() { ReviewUserId = task.ReviewUserId, AppointmentType = task.AppointmentType } };
                return delegates.Select(agent => new UserAppointment
                {
                    ReviewUserId = task.ReviewUserId, AgentUserId = agent.AgentUserId,
                    AppointmentType = task.AppointmentType.ToAgentAppointment()
                }).ToList();
            }).DistinctBy(user => (user.ReviewUserId, user.AgentUserId, user.AppointmentType)).ToList();
        }

        /// <summary>
        /// 可消费待签的身份：本人加有效期内的被代理人
        /// </summary>
        internal static async Task<List<long>> ValidReviewUserIdsAsync(SqlSugarScope db, long loginUserId)
        {
            // 旧页面、旧会话不能让离职或冻结用户继续以本人/代理身份消费待签。
            bool available = await db.Queryable<UserInfoEntity>()
                .Where(user => user.UserId == loginUserId && user.IsEmployed == 1 && user.IsFreeze == 0).AnyAsync();
            if (!available) return new();
            var userIds = await db.Queryable<UserAgentEntity>()
                                  .With(SqlWith.NoLock)
                                  .Where(agent => agent.AgentUserId == loginUserId &&
                                                  agent.StartTime <= DateTime.Now &&
                                                  agent.EndTime > DateTime.Now)
                                  .Select(agent => agent.SubstituteUserId)
                                  .ToListAsync();

            userIds.Add(loginUserId);

            return userIds;
        }
    }
}
