using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Dto;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Queries;
using SystemAdmin.Model.SystemBasicMgmt.UserSettings.Entity;

namespace SystemAdmin.Repository.SystemBasicMgmt.SystemBasicData
{
    /// <summary>
    /// 工作交接仓储
    /// </summary>
    public class WorkHandoverRepository
    {
        private readonly SqlSugarScope _db;
        private readonly Language _lang;

        public WorkHandoverRepository(SqlSugarScope db, Language lang)
        {
            _db = db;
            _lang = lang;
        }

        /// <summary>
        /// 生成代理关系标识
        /// </summary>
        public static string BuildAgentKey(UserAgentEntity agent)
            => $"A|{agent.SubstituteUserId}|{agent.AgentUserId}|{agent.StartTime.Ticks}|{agent.EndTime.Ticks}";

        /// <summary>
        /// 生成兼任关系标识
        /// </summary>
        public static string BuildPartTimeKey(UserPartTimeEntity partTime)
            => $"P|{partTime.UserId}|{partTime.PartTimeDeptId}|{partTime.PartTimePositionId}|{partTime.StartTime.Ticks}|{partTime.EndTime.Ticks}";

        /// <summary>
        /// 分页查询可交接人员
        /// </summary>
        /// <param name="query"></param>
        /// <param name="excludeUserId"></param>
        /// <returns></returns>
        public async Task<ResultPaged<UserInfoPageDto>> GetUserPage(GetWorkHandoverUserPage query, long excludeUserId)
        {
            RefAsync<int> totalCount = 0;
            var queryable = _db.Queryable<UserInfoEntity>()
                               .With(SqlWith.NoLock)
                               .LeftJoin<DepartmentInfoEntity>((user, dept) => user.DepartmentId == dept.DepartmentId)
                               .LeftJoin<PositionInfoEntity>((user, dept, position) => user.PositionId == position.PositionId)
                               .Where(user => user.UserId != excludeUserId && user.IsEmployed == 1 && user.IsFreeze == 0)
                               .WhereIF(!string.IsNullOrWhiteSpace(query.UserNo), user => user.UserNo.Contains(query.UserNo))
                               .WhereIF(!string.IsNullOrWhiteSpace(query.UserName), user => user.UserNameCn.Contains(query.UserName) || user.UserNameEn.Contains(query.UserName))
                               .OrderBy(user => user.UserNo)
                               .OrderBy(user => user.UserId);

            var page = await queryable.Select((user, dept, position) => new UserInfoPageDto
            {
                UserId = user.UserId,
                UserNo = user.UserNo,
                UserNameCn = user.UserNameCn,
                UserNameEn = user.UserNameEn,
                DepartmentName = _lang.Locale == "zh-CN" ? dept.DepartmentNameCn : dept.DepartmentNameEn,
                PositionName = _lang.Locale == "zh-CN" ? position.PositionNameCn : position.PositionNameEn,
                IsEmployed = user.IsEmployed,
                IsFreeze = user.IsFreeze
            }).ToPageListAsync(query.PageIndex, query.PageSize, totalCount);

            return ResultPaged<UserInfoPageDto>.Ok(page, totalCount, "");
        }

        /// <summary>
        /// 查询用户当前有效的代理和兼任关系
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="now"></param>
        /// <returns></returns>
        public async Task<List<WorkHandoverItemDto>> GetRelations(long userId, DateTime now)
        {
            var items = new List<WorkHandoverItemDto>();

            var agents = await _db.Queryable<UserAgentEntity>()
                                  .With(SqlWith.NoLock)
                                  .Where(agent => (agent.AgentUserId == userId || agent.SubstituteUserId == userId) &&
                                      agent.AgentUserId != agent.SubstituteUserId &&
                                      agent.StartTime < agent.EndTime && agent.EndTime > now)
                                  .OrderBy(agent => agent.StartTime)
                                  .ToListAsync();

            var otherUserIds = agents.Select(agent => agent.AgentUserId == userId ? agent.SubstituteUserId : agent.AgentUserId)
                                     .Where(id => id != userId)
                                     .Distinct()
                                     .ToList();
            var otherUsers = otherUserIds.Count == 0
                ? new List<UserInfoEntity>()
                : await _db.Queryable<UserInfoEntity>()
                           .With(SqlWith.NoLock)
                           .Where(user => otherUserIds.Contains(user.UserId))
                           .ToListAsync();
            var otherUserMap = otherUsers.ToDictionary(user => user.UserId);

            foreach (var agent in agents)
            {
                bool proactive = agent.AgentUserId == userId;
                long otherUserId = proactive ? agent.SubstituteUserId : agent.AgentUserId;
                if (!otherUserMap.TryGetValue(otherUserId, out var otherUser)) continue;

                items.Add(new WorkHandoverItemDto
                {
                    Key = BuildAgentKey(agent),
                    RelationType = "Agent",
                    Direction = proactive ? "Proactive" : "Passive",
                    OtherUserNo = otherUser.UserNo,
                    OtherUserName = _lang.Locale == "zh-CN" ? otherUser.UserNameCn : otherUser.UserNameEn,
                    StartTime = agent.StartTime,
                    EndTime = agent.EndTime
                });
            }

            var partTimes = await _db.Queryable<UserPartTimeEntity>()
                                     .With(SqlWith.NoLock)
                                     .Where(partTime => partTime.UserId == userId &&
                                         partTime.StartTime < partTime.EndTime && partTime.EndTime > now)
                                     .OrderBy(partTime => partTime.StartTime)
                                     .ToListAsync();
            if (partTimes.Count > 0)
            {
                var deptIds = partTimes.Select(partTime => partTime.PartTimeDeptId).Distinct().ToList();
                var positionIds = partTimes.Select(partTime => partTime.PartTimePositionId).Distinct().ToList();
                var deptMap = (await _db.Queryable<DepartmentInfoEntity>()
                                        .With(SqlWith.NoLock)
                                        .Where(dept => deptIds.Contains(dept.DepartmentId))
                                        .ToListAsync())
                                        .ToDictionary(dept => dept.DepartmentId);
                var positionMap = (await _db.Queryable<PositionInfoEntity>()
                                            .With(SqlWith.NoLock)
                                            .Where(position => positionIds.Contains(position.PositionId))
                                            .ToListAsync())
                                            .ToDictionary(position => position.PositionId);

                foreach (var partTime in partTimes)
                {
                    deptMap.TryGetValue(partTime.PartTimeDeptId, out var dept);
                    positionMap.TryGetValue(partTime.PartTimePositionId, out var position);
                    items.Add(new WorkHandoverItemDto
                    {
                        Key = BuildPartTimeKey(partTime),
                        RelationType = "PartTime",
                        DepartmentName = dept == null ? string.Empty : (_lang.Locale == "zh-CN" ? dept.DepartmentNameCn : dept.DepartmentNameEn),
                        PositionName = position == null ? string.Empty : (_lang.Locale == "zh-CN" ? position.PositionNameCn : position.PositionNameEn),
                        StartTime = partTime.StartTime,
                        EndTime = partTime.EndTime
                    });
                }
            }

            return items.OrderBy(item => item.StartTime).ToList();
        }
    }
}
