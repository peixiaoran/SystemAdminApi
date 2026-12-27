using SqlSugar;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    /// <summary>
    /// 组织架构职能部门解析类
    /// </summary>
    internal static class OrgFunctionResolver
    {
        internal static async Task<Dictionary<long, List<long>>> Resolve(
            SqlSugarScope db, long applicantDepartmentId, List<WorkflowStepOrgFunctionEntity> configs)
        {
            if (configs.Count == 0) return new();

            var departments = await db.Queryable<DepartmentInfoEntity>()
                .Select(d => new DepartmentInfoEntity
                {
                    DepartmentId = d.DepartmentId,
                    ParentId = d.ParentId,
                    DepartmentLevelId = d.DepartmentLevelId,
                    Site = d.Site,
                    SortOrder = d.SortOrder
                }).ToListAsync();
            var functionCodes = configs.Select(config => config.DepartmentFunctions).Distinct().ToList();
            var departmentFunctions = await db.Queryable<DepartmentFunctionEntity>()
                .Where(link => functionCodes.Contains(link.FunctionCode)).ToListAsync();
            var levels = await db.Queryable<DepartmentLevelEntity>()
                .Select(level => new DepartmentLevelEntity
                {
                    DepartmentLevelId = level.DepartmentLevelId,
                    SortOrder = level.SortOrder
                }).ToListAsync();
            return Resolve(applicantDepartmentId, departments, departmentFunctions, levels, configs);
        }

        internal static Dictionary<long, List<long>> Resolve(
            long applicantDepartmentId, List<DepartmentInfoEntity> departments,
            List<DepartmentFunctionEntity> departmentFunctions,
            List<DepartmentLevelEntity> levels,
            List<WorkflowStepOrgFunctionEntity> configs)
        {
            if (configs.Count == 0) return new();

            var byId = departments.ToDictionary(d => d.DepartmentId);
            if (!byId.TryGetValue(applicantDepartmentId, out var applicant)) return new();

            var peerDistances = new Dictionary<long, int>();
            var visited = new HashSet<long>();
            var currentId = applicantDepartmentId;
            while (byId.TryGetValue(currentId, out var current) && visited.Add(currentId))
            {
                currentId = current.ParentId.GetValueOrDefault();
                peerDistances.TryAdd(currentId, visited.Count);
            }

            var result = new Dictionary<long, List<long>>();
            var levelSort = levels.ToDictionary(level => level.DepartmentLevelId, level => level.SortOrder);
            var children = departments.ToLookup(department => department.ParentId.GetValueOrDefault());
            var functionDepartments = departmentFunctions.ToLookup(link => link.FunctionCode,
                link => link.DepartmentId, StringComparer.OrdinalIgnoreCase);
            foreach (var group in configs.GroupBy(c => (c.DepartmentLevelId, c.DepartmentFunctions)))
            {
                if (!levelSort.TryGetValue(group.Key.DepartmentLevelId, out var targetSort))
                {
                    foreach (var config in group) result[config.StepId] = new();
                    continue;
                }
                var matchingDepartmentIds = functionDepartments[group.Key.DepartmentFunctions].ToHashSet();
                var scopes = departments
                    .Where(d => d.DepartmentId == applicantDepartmentId || peerDistances.ContainsKey(d.ParentId.GetValueOrDefault()))
                    .ToDictionary(d => d.DepartmentId, d => (Up: d.DepartmentId == applicantDepartmentId
                        ? 0 : peerDistances[d.ParentId.GetValueOrDefault()], Down: 0));

                // 自身及兄弟职能部门可向下查找，各层须匹配同一职能。
                foreach (var root in departments.Where(d => scopes.ContainsKey(d.DepartmentId)
                    && (d.DepartmentId == applicantDepartmentId || !visited.Contains(d.DepartmentId))
                    && matchingDepartmentIds.Contains(d.DepartmentId)).ToList())
                {
                    var branchVisited = new HashSet<long> { root.DepartmentId };
                    var pending = new Queue<(long Id, int Depth)>();
                    pending.Enqueue((root.DepartmentId, 0));
                    int up = scopes[root.DepartmentId].Up;
                    while (pending.TryDequeue(out var node))
                    {
                        foreach (var child in children[node.Id])
                        {
                            if (visited.Contains(child.DepartmentId) || !matchingDepartmentIds.Contains(child.DepartmentId)
                                || !branchVisited.Add(child.DepartmentId)) continue;
                            var distance = (Up: up, Down: node.Depth + 1);
                            if (!scopes.TryGetValue(child.DepartmentId, out var existing) || distance.CompareTo(existing) < 0)
                                scopes[child.DepartmentId] = distance;
                            pending.Enqueue((child.DepartmentId, distance.Down));
                        }
                    }
                }
                var candidates = departments
                    .Where(d => scopes.ContainsKey(d.DepartmentId)
                        && levelSort.TryGetValue(d.DepartmentLevelId, out var sort)
                        && (d.DepartmentLevelId == group.Key.DepartmentLevelId || sort < targetSort)
                        && matchingDepartmentIds.Contains(d.DepartmentId))
                    // 先查配置级别，再逐级提高部门级别。
                    .OrderBy(d => d.DepartmentLevelId == group.Key.DepartmentLevelId ? 0 : 1)
                    .ThenByDescending(d => levelSort[d.DepartmentLevelId])
                    .ThenBy(d => scopes[d.DepartmentId])
                    .ThenByDescending(d => d.Site == applicant.Site)
                    .ThenBy(d => d.SortOrder)
                    .ThenBy(d => d.DepartmentId)
                    .Select(d => d.DepartmentId)
                    .ToList();
                foreach (var config in group)
                    result[config.StepId] = candidates;
            }
            return result;
        }
    }
}
