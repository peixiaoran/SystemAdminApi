using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Commands;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Queries;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;
using SystemAdmin.Repository.FormBusiness.Forms;
using SystemAdmin.Repository.FormBusiness.Workflow;
using SystemAdmin.Repository.SystemBasicMgmt.SystemBasicData;

namespace SystemAdmin.Service.SystemBasicMgmt.SystemBasicData
{
    /// <summary>
    /// 工作交接服务（代理和兼任关系交接）
    /// </summary>
    public class WorkHandoverService
    {
        private readonly CurrentUser _loginuser;
        private readonly SqlSugarScope _db;
        private readonly WorkHandoverRepository _workHandoverRepo;
        private readonly LocalizationService _localization;
        private readonly string _this = "SystemBasicMgmt.SystemBasicData.UserInfo";

        public WorkHandoverService(CurrentUser loginuser, SqlSugarScope db, WorkHandoverRepository workHandoverRepo, LocalizationService localization)
        {
            _loginuser = loginuser;
            _db = db;
            _workHandoverRepo = workHandoverRepo;
            _localization = localization;
        }

        /// <summary>
        /// 查询可交接人员分页
        /// </summary>
        /// <param name="query"></param>
        /// <returns></returns>
        public async Task<ResultPaged<UserInfoPageDto>> GetUserPage(GetWorkHandoverUserPage query)
        {
            if (!long.TryParse(query.SourceUserId, out long sourceUserId) || sourceUserId <= 0)
                return ResultPaged<UserInfoPageDto>.Failure(400, _localization.ReturnMsg($"{_this}WorkHandoverUserInvalid"));

            return await _workHandoverRepo.GetUserPage(query, sourceUserId);
        }

        /// <summary>
        /// 查询用户当前有效的代理和兼任关系
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        public async Task<Result<List<WorkHandoverItemDto>>> GetRelations(string userId)
        {
            if (!long.TryParse(userId, out long id) || id <= 0)
                return Result<List<WorkHandoverItemDto>>.Failure(400, _localization.ReturnMsg($"{_this}WorkHandoverUserInvalid"));

            var items = await _workHandoverRepo.GetRelations(id, DateTime.Now);
            return Result<List<WorkHandoverItemDto>>.Ok(items, "");
        }

        /// <summary>
        /// 执行工作交接
        /// </summary>
        /// <param name="upsert"></param>
        /// <returns></returns>
        public async Task<Result<int>> Execute(WorkHandoverUpsert upsert)
        {
            if (!long.TryParse(upsert.SourceUserId, out long sourceId) || sourceId <= 0 ||
                !long.TryParse(upsert.TargetUserId, out long targetId) || targetId <= 0 || sourceId == targetId)
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}WorkHandoverUserInvalid"));

            var selectedKeys = (upsert.SelectedKeys ?? new List<string>())
                               .Where(key => !string.IsNullOrWhiteSpace(key))
                               .Distinct()
                               .ToList();
            if (selectedKeys.Count == 0)
                return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}WorkHandoverNothingSelected"));

            return await _db.ExecuteInTranAsync(async () =>
            {
                await ReviewTaskLock.AcquireAsync(_db, _localization, exclusive: true);
                if (!await LeaveLock.LockUsersAsync(_db, sourceId, targetId))
                    return Result<int>.Failure(409, _localization.ReturnMsg("FormBusiness.Forms.LeaveBusy"));

                var users = await _db.Queryable<UserInfoEntity>()
                                     .With(SqlWith.UpdLock)
                                     .Where(user => user.UserId == sourceId || user.UserId == targetId)
                                     .ToListAsync();
                var sourceUser = users.FirstOrDefault(user => user.UserId == sourceId);
                var targetUser = users.FirstOrDefault(user => user.UserId == targetId);
                if (sourceUser == null)
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}WorkHandoverUserInvalid"));
                if (targetUser == null || targetUser.IsEmployed != 1 || targetUser.IsFreeze != 0)
                    return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}WorkHandoverUserUnavailable"));

                var now = DateTime.Now;
                var sourceAgents = await _db.Queryable<UserAgentEntity>()
                                            .With("WITH(UPDLOCK, HOLDLOCK)")
                                            .Where(agent => (agent.AgentUserId == sourceId || agent.SubstituteUserId == sourceId) &&
                                                agent.AgentUserId != agent.SubstituteUserId &&
                                                agent.StartTime < agent.EndTime && agent.EndTime > now)
                                            .ToListAsync();
                var sourcePartTimes = await _db.Queryable<UserPartTimeEntity>()
                                              .With("WITH(UPDLOCK, HOLDLOCK)")
                                              .Where(partTime => partTime.UserId == sourceId &&
                                                  partTime.StartTime < partTime.EndTime && partTime.EndTime > now)
                                              .ToListAsync();

                var agentMap = sourceAgents.GroupBy(WorkHandoverRepository.BuildAgentKey)
                                           .ToDictionary(group => group.Key, group => group.First());
                var partTimeMap = sourcePartTimes.GroupBy(WorkHandoverRepository.BuildPartTimeKey)
                                                 .ToDictionary(group => group.Key, group => group.First());

                var selectedAgentKeys = selectedKeys.Where(key => key.StartsWith("A|")).ToList();
                var selectedPartTimeKeys = selectedKeys.Where(key => key.StartsWith("P|")).ToList();
                if (selectedAgentKeys.Any(key => !agentMap.ContainsKey(key)) ||
                    selectedPartTimeKeys.Any(key => !partTimeMap.ContainsKey(key)))
                    return Result<int>.Failure(409, _localization.ReturnMsg($"{_this}WorkHandoverRelationChanged"));

                var selectedAgents = selectedAgentKeys.Select(key => agentMap[key]).ToList();
                var selectedPartTimes = selectedPartTimeKeys.Select(key => partTimeMap[key]).ToList();

                // 校验代理关系交接后的时间冲突（包含未失效及未来生效的关系）
                var allAgents = await _db.Queryable<UserAgentEntity>()
                                         .With(SqlWith.NoLock)
                                         .Where(agent => agent.StartTime < agent.EndTime && agent.EndTime > now)
                                         .ToListAsync();
                var removedAgentKeys = selectedAgents.Select(WorkHandoverRepository.BuildAgentKey).ToHashSet();
                allAgents = allAgents.Where(agent => !removedAgentKeys.Contains(WorkHandoverRepository.BuildAgentKey(agent))).ToList();

                var newAgents = new List<UserAgentEntity>();
                foreach (var agent in selectedAgents)
                {
                    long substituteId;
                    long agentUserId;
                    if (agent.AgentUserId == sourceId)
                    {
                        substituteId = agent.SubstituteUserId;
                        agentUserId = targetId;
                    }
                    else
                    {
                        substituteId = targetId;
                        agentUserId = agent.AgentUserId;
                    }
                    if (substituteId == agentUserId)
                        return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}WorkHandoverConflict"));

                    var startTime = agent.StartTime < now ? now : agent.StartTime;
                    if (startTime >= agent.EndTime) continue;

                    bool duplicate = allAgents.Any(item => item.SubstituteUserId == substituteId &&
                        item.AgentUserId == agentUserId &&
                        item.StartTime < agent.EndTime && startTime < item.EndTime);
                    if (duplicate) continue;

                    bool conflict = allAgents.Any(item =>
                        item.StartTime < agent.EndTime && startTime < item.EndTime &&
                        (item.SubstituteUserId == substituteId || item.AgentUserId == substituteId ||
                         item.SubstituteUserId == agentUserId));
                    if (conflict)
                        return Result<int>.Failure(400, _localization.ReturnMsg($"{_this}WorkHandoverConflict"));

                    var moved = new UserAgentEntity
                    {
                        SubstituteUserId = substituteId,
                        AgentUserId = agentUserId,
                        StartTime = startTime,
                        EndTime = agent.EndTime,
                        CreatedBy = agent.CreatedBy,
                        CreatedDate = agent.CreatedDate,
                        ModifiedBy = _loginuser.UserId,
                        ModifiedDate = now
                    };
                    newAgents.Add(moved);
                    allAgents.Add(moved);
                }

                var newPartTimes = new List<UserPartTimeEntity>();
                foreach (var partTime in selectedPartTimes)
                {
                    bool targetHasPosition = targetUser.DepartmentId == partTime.PartTimeDeptId &&
                        targetUser.PositionId == partTime.PartTimePositionId;
                    bool duplicate = targetHasPosition || await _db.Queryable<UserPartTimeEntity>()
                        .Where(item => item.UserId == targetId &&
                            item.PartTimeDeptId == partTime.PartTimeDeptId &&
                            item.PartTimePositionId == partTime.PartTimePositionId)
                        .AnyAsync();
                    if (duplicate) continue;

                    newPartTimes.Add(new UserPartTimeEntity
                    {
                        UserId = targetId,
                        PartTimeDeptId = partTime.PartTimeDeptId,
                        PartTimePositionId = partTime.PartTimePositionId,
                        StartTime = partTime.StartTime,
                        EndTime = partTime.EndTime,
                        CreatedBy = partTime.CreatedBy,
                        CreatedDate = partTime.CreatedDate,
                        ModifiedBy = _loginuser.UserId,
                        ModifiedDate = now
                    });
                }

                foreach (var agent in selectedAgents)
                {
                    await _db.Deleteable<UserAgentEntity>()
                             .Where(item => item.SubstituteUserId == agent.SubstituteUserId &&
                                 item.AgentUserId == agent.AgentUserId &&
                                 item.StartTime == agent.StartTime &&
                                 item.EndTime == agent.EndTime)
                             .ExecuteCommandAsync();
                }
                if (newAgents.Count > 0)
                    await _db.Insertable(newAgents).ExecuteCommandAsync();

                foreach (var partTime in selectedPartTimes)
                {
                    await _db.Deleteable<UserPartTimeEntity>()
                             .Where(item => item.UserId == partTime.UserId &&
                                 item.PartTimeDeptId == partTime.PartTimeDeptId &&
                                 item.PartTimePositionId == partTime.PartTimePositionId &&
                                 item.StartTime == partTime.StartTime &&
                                 item.EndTime == partTime.EndTime)
                             .ExecuteCommandAsync();
                }
                if (newPartTimes.Count > 0)
                    await _db.Insertable(newPartTimes).ExecuteCommandAsync();

                var affectedAgentUserIds = selectedAgents.Select(agent => agent.AgentUserId)
                                                         .Concat(newAgents.Select(agent => agent.AgentUserId))
                                                         .Append(sourceId)
                                                         .Append(targetId)
                                                         .Distinct()
                                                         .ToList();
                foreach (var agentUserId in affectedAgentUserIds)
                {
                    bool isAgent = await _db.Queryable<UserAgentEntity>()
                                            .Where(agent => agent.AgentUserId == agentUserId)
                                            .AnyAsync();
                    await _db.Updateable<UserInfoEntity>()
                             .SetColumns(user => user.IsAgent == (isAgent ? 1 : 0))
                             .Where(user => user.UserId == agentUserId)
                             .ExecuteCommandAsync();
                }

                if (selectedPartTimes.Count > 0)
                {
                    foreach (var userId in new[] { sourceId, targetId }.Distinct())
                    {
                        bool isPartTime = await _db.Queryable<UserPartTimeEntity>()
                                                   .Where(partTime => partTime.UserId == userId)
                                                   .AnyAsync();
                        await _db.Updateable<UserInfoEntity>()
                                 .SetColumns(user => user.IsPartTime == (isPartTime ? 1 : 0))
                                 .Where(user => user.UserId == userId)
                                 .ExecuteCommandAsync();
                    }
                }

                var count = selectedAgents.Count + selectedPartTimes.Count;
                return Result<int>.Ok(count, _localization.ReturnMsg($"{_this}WorkHandoverSuccess"));
            });
        }
    }
}
