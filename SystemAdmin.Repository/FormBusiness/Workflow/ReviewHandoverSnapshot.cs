using SystemAdmin.Common.Enums.FormBusiness;
using SystemAdmin.Common.Utilities;
using SystemAdmin.Model.FormBusiness.FormOperate.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Model.FormBusiness.Workflow.FormReviewFlow.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 审批人员快照
    /// </summary>
    internal static class ReviewHandoverSnapshot
    {
        /// <summary>
        /// 按实际待审和审批记录回填流程人员
        /// </summary>
        internal static HashSet<(long StepId, long UserId)> Apply(long? currentStepId, Dictionary<long, int> stepOrder,
            List<StepReview> steps, List<FormReviewHandoverEntity> handovers, List<PendingReviewEntity> pending,
            List<FormReviewRecordEntity> records, Dictionary<long, UserInfoEntity> users, List<UserAgentEntity> agents,
            Dictionary<string, string> appointmentNames, bool chinese, DateTime? roundStart)
        {
            var pendingOwners = new HashSet<(long StepId, long UserId)>();
            string approve = ReviewResult.Approve.ToEnumString();
            var handoversByStep = handovers.ToLookup(log => log.StepId);
            var pendingByStep = pending.Where(task => task.StepId == currentStepId).ToLookup(task => task.StepId);
            var approvalsByStep = records.Where(record => record.ReviewResult == approve).ToLookup(record => record.StepId);
            var agentsByUser = agents
                .Where(agent => users.TryGetValue(agent.AgentUserId, out var user) && user.IsEmployed == 1 && user.IsFreeze == 0)
                .ToLookup(agent => agent.SubstituteUserId);
            var rejects = records.Where(record => record.ReviewResult == ReviewResult.Reject.ToEnumString())
                .OrderByDescending(record => record.ReviewDateTime).ToList();

            foreach (var step in steps)
            {
                stepOrder.TryGetValue(step.StepId, out int order);
                var lastReject = rejects.FirstOrDefault(record => !record.RejectStepId.HasValue ||
                    stepOrder.GetValueOrDefault(record.RejectStepId.Value) <= order);
                DateTime? validAfter = lastReject?.ReviewDateTime;
                bool hasEffectiveHandover = handoversByStep[step.StepId].Any(log =>
                    ReviewRound.IsEffective(log.HandoverDate, roundStart) &&
                    (!validAfter.HasValue || log.HandoverDate > validAfter.Value));

                var stepPending = pendingByStep[step.StepId]
                    .DistinctBy(task => (task.ReviewUserId, task.AppointmentType)).ToList();
                var pendingUserIds = stepPending.Select(task => task.ReviewUserId).ToHashSet();
                var stepApprovals = approvalsByStep[step.StepId]
                    .Where(record => !validAfter.HasValue || record.ReviewDateTime > validAfter.Value)
                    .GroupBy(record => record.OriginalUserId).Select(group => group.MaxBy(record => record.ReviewDateTime)!).ToList();

                // 无实际任务或记录时，保留流程配置。
                if (!hasEffectiveHandover && stepPending.Count == 0 && stepApprovals.Count == 0)
                {
                    continue;
                }

                var snapshot = new List<UserReview>();
                // 当前待审优先于同一人的已签记录。
                foreach (var record in stepApprovals.Where(record => !pendingUserIds.Contains(record.OriginalUserId)))
                {
                    long? agentId = record.OperationUserId != record.OriginalUserId ? record.OperationUserId : null;
                    snapshot.Add(Create(record.OriginalUserId, agentId, record.AppointmentType));
                }
                foreach (var task in stepPending)
                {
                    pendingOwners.Add((step.StepId, task.ReviewUserId));
                    var taskAgents = agentsByUser[task.ReviewUserId]
                        .Select(agent => agent.AgentUserId).Distinct().ToList();
                    if (taskAgents.Count == 0)
                    {
                        snapshot.Add(Create(task.ReviewUserId, null, task.AppointmentType));
                    }
                    else
                    {
                        snapshot.AddRange(taskAgents.Select(agentId => Create(task.ReviewUserId, agentId, task.AppointmentType.ToAgentAppointment())));
                    }
                }

                step.StepReviewUser = snapshot;
                if (snapshot.Count > 0)
                {
                    step.Skip = 0;
                }
            }
            return pendingOwners;

            UserReview Create(long userId, long? agentId, string type)
            {
                string baseType = type.ToActualAppointment();
                return new UserReview
                {
                    ReviewUserId = userId,
                    ReviewUserName = Name(userId),
                    AgentUserId = agentId,
                    AgentUserName = agentId.HasValue ? Name(agentId.Value) : null,
                    AppointmentType = type,
                    AppointmentTypeName = appointmentNames.GetValueOrDefault(type, type),
                    BaseAppointmentType = baseType,
                    BaseAppointmentTypeName = appointmentNames.GetValueOrDefault(baseType, baseType)
                };
            }
            string Name(long userId) => users.TryGetValue(userId, out var user)
                ? (chinese ? user.UserNameCn : user.UserNameEn) : userId.ToString();
        }
    }
}
