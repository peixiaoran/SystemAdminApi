using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.FormBusiness.Forms.ContractReview.Commands;
using SystemAdmin.Model.FormBusiness.Forms.ContractReview.Dto;
using SystemAdmin.Model.FormBusiness.Forms.ContractReview.Entity;
using SystemAdmin.Model.FormBusiness.Forms.PublicForm.Entity;
using SystemAdmin.Repository.FormBusiness.Forms;
using SystemAdmin.Repository.FormBusiness.Workflow;

namespace SystemAdmin.Service.FormBusiness.Forms
{
    /// <summary>
    /// 合同评审表业务逻辑
    /// </summary>
    public class ContractReviewService(SqlSugarScope db, CurrentUser user, ContractReviewRepository repository,
        FormManager manager, FormPermissionChecker checker, LocalizationService localization)
    {
        // 每个部门占固定的加审顺序，空位不影响其他部门。
        private static readonly List<ContractReviewGroup> Groups =
        [
            new("legal", 1, 3),
            new("planning", 4, 3),
            new("product", 7, 3),
            new("purchasing", 10, 3),
            new("tooling", 13, 3),
            new("manufacturing", 16, 3),
            new("quality", 19, 3),
            new("management", 22, 3),
            new("sales", 25, 6)
        ];

        private string Msg(string key) => localization.ReturnMsg($"FormBusiness.Forms.{key}");

        public async Task<Result<ContractReviewDto>> InitContractReview(string formTypeId)
        {
            if (!long.TryParse(formTypeId, out var typeId) || !await repository.IsContractType(typeId))
                return Result<ContractReviewDto>.Failure(Msg("SaveFailed"));

            var id = await db.ExecuteInTranAsync(async () =>
            {
                var formId = long.Parse(await manager.InitFormInstance(typeId));
                await repository.InitContractReview(new ContractReviewEntity
                {
                    FormId = formId,
                    CreatedBy = user.UserId,
                    CreatedDate = DateTime.Now
                });
                await manager.MatchWorkflowRule(formId);
                return formId;
            });
            return await LoadDetail(id, "Review");
        }

        public async Task<Result<ContractReviewDto>> GetContractReview(string formId, string type)
        {
            if (!long.TryParse(formId, out var id))
                return Result<ContractReviewDto>.Failure(Msg("FormUnavailable"));
            if (!await checker.CanView(id, type))
                return checker.AccessDenied<ContractReviewDto>(type);

            return await LoadDetail(id, type);
        }

        private async Task<Result<ContractReviewDto>> LoadDetail(long id, string type)
        {
            var dto = await repository.GetContractReview(id);
            if (dto == null) return Result<ContractReviewDto>.Failure(Msg("FormUnavailable"));

            dto.Sites = await repository.GetSites();
            dto.ReviewGroups = Groups;
            dto.IsAddReviewStep = await repository.IsAddReviewStep(dto.CurrentStepId);
            dto.AddReview = await manager.GetAddReviewList(id);
            dto.Attachment = await manager.GetAttachmentList(id);
            dto.ReviewRecord = await manager.GetReviewRecordList(id);
            if (dto.CurrentStepId.HasValue)
                dto.StepFieldPermission = await manager.GetStepFieldPermissionList(id, user.UserId, type);
            return Result<ContractReviewDto>.Ok(dto);
        }

        private async Task<HashSet<string>> EditableFields(long id)
        {
            var permissions = await manager.GetStepFieldPermissionList(id, user.UserId, "Review");
            return permissions.Where(p => p.IsVisible == 1 && p.IsDisabled == 0)
                              .Select(p => p.FieldKey).ToHashSet();
        }

        /// <summary>
        /// 当前待签人的附件维护权限
        /// </summary>
        public async Task<bool> CanEditAttachments(long id)
        {
            return (await EditableFields(id)).Contains("Upload");
        }

        /// <summary>
        /// 暂存允许未填完
        /// </summary>
        public async Task<Result<int>> SaveContractReview(ContractReviewSave save)
        {
            if (!long.TryParse(save.FormId, out var id))
                return Result<int>.Failure(Msg("SaveFailed"));

            return await db.ExecuteInTranAsync(async () =>
            {
                var form = await checker.LockFormAsync(id);
                if (form == null) return Result<int>.Failure(Msg("FormUnavailable"));
                if (!await checker.CanReview(id))
                    return checker.AccessDenied<int>("Review");

                if (form.CurrentStepId?.ToString() != save.CurrentStepId)
                    return Result<int>.Failure(Msg("ReviewStepHandled"), ResultStatus.Conflict);

                var editable = form.CurrentStepId.HasValue ? await EditableFields(id) : null;
                bool CanEdit(string key) => editable == null || editable.Contains(key);
                if (!CanEdit("Save")) return checker.AccessDenied<int>("Review");

                var entity = await repository.GetEntity(id);
                if (entity == null) return Result<int>.Failure(Msg("SaveFailed"));

                if (CanEdit("ProductionSite"))
                {
                    var site = save.ProductionSite?.Trim();
                    if (!string.IsNullOrEmpty(site) && !(await repository.GetSites()).Any(s => s.Code == site))
                        return Result<int>.Failure(Msg("ContractSiteInvalid"));
                    entity.ProductionSite = site;
                }
                if (CanEdit("ContractName")) entity.ContractName = save.ContractName?.Trim();
                if (CanEdit("OrderNo")) entity.OrderNo = save.OrderNo?.Trim();
                if (CanEdit("CustomerName")) entity.CustomerName = save.CustomerName?.Trim();
                if (CanEdit("ProjectName")) entity.ProjectName = save.ProjectName?.Trim();
                if (CanEdit("Specification")) entity.Specification = save.Specification?.Trim();
                if (CanEdit("DeliveryQuantity")) entity.DeliveryQuantity = save.DeliveryQuantity;
                if (CanEdit("DeliveryDate")) entity.DeliveryDate = save.DeliveryDate;
                if (CanEdit("Requirements")) entity.Requirements = save.Requirements?.Trim();
                entity.ModifiedBy = user.UserId;
                entity.ModifiedDate = DateTime.Now;

                if (save.AddReview != null && CanEdit("AddReview"))
                {
                    var reviewers = await ResolveReviewers(id, form.ApplicantUserId, save.AddReview);
                    await manager.UpdateAddReview(id, reviewers);
                }

                var count = await repository.SaveContractReview(entity);
                if (count == 0) throw new BusinessException(Msg("SaveFailed"));
                await manager.SaveFormInstance(id);
                if (form.CurrentStepId == null) await repository.BindDraftStartStep(id);
                return Result<int>.Ok(count, Msg("SaveSuccess"));
            });
        }

        /// <summary>
        /// 保存加审人员
        /// </summary>
        public async Task<Result<int>> SaveContractReviewers(ContractReviewSave save, string? removeUserId = null, int removeOrder = 0)
        {
            if (!long.TryParse(save.FormId, out var id) || save.AddReview == null)
                return Result<int>.Failure(Msg("SaveFailed"));

            return await db.ExecuteInTranAsync(async () =>
            {
                var form = await checker.LockFormAsync(id);
                if (form == null) return Result<int>.Failure(Msg("FormUnavailable"));
                if (!await checker.CanReview(id))
                    return checker.AccessDenied<int>("Review");
                if (form.CurrentStepId.HasValue && !(await EditableFields(id)).Contains("AddReview"))
                    return checker.AccessDenied<int>("Review");
                if (await repository.GetEntity(id) == null)
                    return Result<int>.Failure(Msg("SaveFailed"));

                var requested = save.AddReview;
                if (removeUserId != null)
                {
                    var existing = await manager.GetAddReviewList(id);
                    if (!existing.Any(row => row.UserId.ToString() == removeUserId && row.SortOrder == removeOrder))
                        return Result<int>.Failure(Msg("ContractReviewersInvalid"));
                    requested = existing.Where(row => row.UserId.ToString() != removeUserId || row.SortOrder != removeOrder)
                        .Select(row => new ContractReviewer(row.UserId.ToString(), row.SortOrder)).ToList();
                }
                var reviewers = await ResolveReviewers(id, form.ApplicantUserId, requested);
                await manager.UpdateAddReview(id, reviewers);
                return Result<int>.Ok(1, Msg("SaveSuccess"));
            });
        }

        private static bool ValidOrders(IEnumerable<int> orders, bool requireAll)
        {
            var slots = orders.ToList();
            bool Contains(ContractReviewGroup g, int n) => n >= g.FirstOrder && n < g.FirstOrder + g.Capacity;
            return slots.Distinct().Count() == slots.Count
                && slots.All(n => Groups.Any(g => Contains(g, n)))
                && (!requireAll || Groups.All(g => slots.Any(n => Contains(g, n))));
        }

        private async Task<List<FormAddReviewEntity>> ResolveReviewers(long id, long applicantId, List<ContractReviewer> list)
        {
            if (list.Count == 0) return [];
            if (!ValidOrders(list.Select(x => x.SortOrder), false))
                throw new BusinessException(Msg("ContractReviewersInvalid"));

            var orders = new Dictionary<long, int>();
            foreach (var item in list)
            {
                if (!long.TryParse(item.UserId, out var userId) || userId == applicantId || !orders.TryAdd(userId, item.SortOrder))
                    throw new BusinessException(Msg("ContractReviewersInvalid"));
            }
            var rows = await repository.GetReviewers(orders.Keys.ToList());
            if (rows.Count != list.Count) throw new BusinessException(Msg("ContractReviewersInvalid"));
            foreach (var row in rows)
            {
                row.FormId = id;
                row.SortOrder = orders[row.UserId];
                row.CreatedBy = user.UserId;
                row.CreatedDate = DateTime.Now;
            }
            return rows;
        }

        /// <summary>
        /// 核准及驳回前按实际步骤校验
        /// </summary>
        public async Task<Result<bool>> ValidateReview(long id, long applicantId, long? stepId, string? comment, bool isReject)
        {
            var editable = await EditableFields(id);
            if (!editable.Contains(isReject ? "Reject" : "Submit")
                || (!string.IsNullOrWhiteSpace(comment) && !editable.Contains("Comments")))
                return checker.AccessDenied<bool>("Review");

            var entity = await repository.GetEntity(id);
            if (entity == null || string.IsNullOrWhiteSpace(entity.ContractName)
                || string.IsNullOrWhiteSpace(entity.OrderNo) || string.IsNullOrWhiteSpace(entity.CustomerName)
                || string.IsNullOrWhiteSpace(entity.ProjectName) || string.IsNullOrWhiteSpace(entity.Requirements))
                return Result<bool>.Failure(Msg("ContractFieldsRequired"));

            if (!(await repository.GetSites()).Any(s => s.Code == entity.ProductionSite))
                return Result<bool>.Failure(Msg("ContractSiteInvalid"));

            var rows = await manager.GetAddReviewList(id);
            if (!ValidOrders(rows.Select(x => x.SortOrder), true) || rows.Any(x => x.UserId == applicantId)
                || rows.Select(x => x.UserId).Distinct().Count() != rows.Count)
                return Result<bool>.Failure(Msg("ContractReviewersInvalid"));

            if (isReject && string.IsNullOrWhiteSpace(comment) && !await repository.IsAddReviewStep(stepId))
                return Result<bool>.Failure(Msg("ContractCommentRequired"));
            return Result<bool>.Ok(true);
        }
    }
}
