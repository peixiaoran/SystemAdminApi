using SqlSugar;
using SystemAdmin.Model.FormBusiness.FormWorkflow.Entity;
using SystemAdmin.Model.SystemBasicMgmt.SystemBasicData.Entity;

namespace SystemAdmin.Repository.FormBusiness.Workflow
{
    internal static class OrgFunctionResolver
    {
        // 同一次流程预览只加载一次组织树。按最近共同上级划分搜索范围，再按下行距离和厂区排序。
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
                    DepartmentFunctions = d.DepartmentFunctions,
                    Site = d.Site,
                    SortOrder = d.SortOrder
                }).ToListAsync();
            var byId = departments.ToDictionary(d => d.DepartmentId);
            if (!byId.TryGetValue(applicantDepartmentId, out var applicant)) return new();

            var ancestors = new Dictionary<long, int>();
            var currentId = applicantDepartmentId;
            while (byId.TryGetValue(currentId, out var current) && ancestors.TryAdd(currentId, ancestors.Count))
            {
                currentId = current.ParentId.GetValueOrDefault();
            }

            var result = new Dictionary<long, List<long>>();
            foreach (var group in configs.GroupBy(c => (c.DepartmentLevelId, c.DepartmentFunctions)))
            {
                var candidates = departments
                    .Where(d => d.DepartmentLevelId == group.Key.DepartmentLevelId
                        && string.Equals(d.DepartmentFunctions, group.Key.DepartmentFunctions, StringComparison.OrdinalIgnoreCase))
                    .Select(d => (Department: d, Distance: DistanceToBranch(d.DepartmentId)))
                    .Where(item => item.Distance.HasValue)
                    .OrderBy(item => item.Distance)
                    .ThenByDescending(item => item.Department.Site == applicant.Site)
                    .ThenBy(item => item.Department.SortOrder)
                    .ThenBy(item => item.Department.DepartmentId)
                    .Select(item => item.Department.DepartmentId)
                    .ToList();
                foreach (var config in group)
                    result[config.StepId] = candidates;
            }
            return result;

            (int Up, int Down)? DistanceToBranch(long departmentId)
            {
                var visited = new HashSet<long>();
                while (byId.TryGetValue(departmentId, out var department) && visited.Add(departmentId))
                {
                    if (ancestors.TryGetValue(departmentId, out int up))
                        return (up, visited.Count - 1);
                    departmentId = department.ParentId.GetValueOrDefault();
                }
                return null;
            }
        }
    }
}
