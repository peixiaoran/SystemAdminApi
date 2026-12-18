# SystemAdminApi 开发约定

使用简体中文交流和写注释。

## 项目结构

- .NET（net11.0）Web API + SqlSugar（SQL Server），`SqlSugarScope` 单例；Service / Repository 通过反射注册为 Scoped。
- 分层：`WebApi`（Controller）→ `Service`（事务、邮件、Excel）→ `Repository`（查询与业务逻辑）→ `Model`（Entity / Dto / Upsert / Queries）。
- 业务模块：`SystemBasicMgmt`（基础配置、权限）、`FormBusiness`（表单申请审批，审批引擎在 `Repository/FormBusiness/Workflow`）、`CustMat`（客户料号、每周 FO 预测）。
- `Result<T>` / `ResultPaged<T>` 来自仓库内的 `SystemAdmin.Tool` 项目（全局命名空间，`Code` 200 为成功）；`SystemAdmin.Tool.AspNetCore` 的 `ResultStatusFilter` 已在 `Program.cs` 通过 `AddResultStatusFilter()` 注册，控制器返回 `Result` 时 `Code` 自动映射为 HTTP 状态码（200 保持 200，400~599 原样，其余 500）。
- 编译验证：`dotnet build SystemAdmin.WebApi/SystemAdmin.WebApi.csproj`。仓库没有测试，编译通过不代表逻辑正确。

## 关键约定

- 枚举以**名称字符串**存库：`FormStatus.Voided.ToEnumString()` → `"Voided"`，比较时也用 `ToEnumString()`。
- 事务在 Service 层开启：`_db.BeginTranAsync` / `CommitTranAsync` / `RollbackTranAsync`，或 `_db.Ado.UseTranAsync`。
- 多语言：`_localization.ReturnMsg("{模块路径}.{Key}")`，按最后一个 `.` 拆分。每个模块有 `Messages.resx`、`Messages.zh-CN.resx`、`Messages.en-US.resx` 和 `Messages.Designer.cs` 四个文件，**新增 key 必须四处同步**。注意部分模块 key 自带前缀（如 FormOperate 的 `FormPending`）。
- 失败返回用 `Result<T>.Failure(code, msg)`，不要用 `Ok(400, ...)`（会以 200 返回）。

## 审批引擎（Workflow）要点

- 表单状态：待送审 PendingSubmit → 审批中 UnderReview → 已核准 Approved；可驳回 Rejected（驳回后**仍会继续流转**，不是终态）；已作废 Voided。只有 Approved / Voided 是终态。
- 待签（`PendingReview`）只挂在**当前步骤**上；驳回、撤回、作废、核准完成都要清理待签。
- 签核 / 驳回先一次性消费当前操作人的待签（`FormReviewAction.ClaimPendingReview`）：本步骤还有待签但都不属于本人时返回 400，保证同一份待签并发只成功一次；本步骤完全没有待签时按规则放行（兼容历史数据）。审批记录只写本次实际消费到待签的身份（会审中被代理人已先签，代理人再签只记自己那份），手动签核与 `AutoApprove` 自动签核同口径。
- 签核 / 驳回请求带页面打开时的 `StepId`：锁单后由 `FormPermissionChecker.CheckReviewStepHandled` 判定，防止旧页面误签下一步：页面步骤即当前步骤且本人（含代理）有待签才放行（带 `StepId` 的请求走不到 `ClaimPendingReview` 的"本步骤无待签按规则放行"，那条只服务自动签核）；已撤回提示"本单已撤回"（不带步骤名）；已流转到仍含本人的步骤时提示两个步骤名；本轮内本人或代理关系一方已签核 / 驳回过页面步骤（重复操作）统一提示"当前步骤已审批完成或您无权审批"（不带步骤名）；其余情况提示无权审批。
- 审批记录有效性按轮次推导：最后一次撤回之前的记录无效。
- 签核身份先按指派规则计算，查不到时（组织变动）以待签记录为准。
- 撤回 / 作废 / 删除 / 签核的权限校验使用 `FormPermissionChecker`，它会对单据行加 UPDLOCK，**必须在事务内调用**。
- 各动作允许的状态：作废为待送审、或已驳回到申请人（当前步骤为起始步骤）；撤回为审批中、或已驳回但未退回起始步骤（待送审不可撤回）；删除只有已作废可删。
- 撤回可由申请人本人或有效期内的代理人操作（`CheckOwner(form, withAgent: true)`）；作废、删除只限申请人本人。代理人撤回后待签仍要挂回申请人。
- `FormPermissionChecker.LockFormAsync` 只加锁不判定：必须在事务内调用，且是单据行的**第一把锁**，之后的状态判断与待签查询才有一致性。
- 驳回步骤只能是本单规则（`WorkflowRuleStep`，按 `FormInstance.RuleId`）内、规则排序 `SortOrder` 小于当前步骤的步骤，不按 `WorkflowStep.SortOrder` 判断；后端由 `FormReviewAction.CanRejectTo` 校验，前端下拉 `GetRejectStepDrop` 同口径（另外再排除含本人的步骤，或审除外）；会被跳过的步骤（`ShouldSkipStep`）前后端都排除。`RejectStepId` 在 Service 层解析一次后传入，解析失败按 400 告警返回，不能落到仓储层抛异常。

## 改动后自查清单

每次提交前逐项确认，并在回复中说明哪些项涉及、如何处理：

1. **并发与事务**
   - 是否存在"先查后改"？状态校验必须在事务内，并用 `.With(SqlWith.UpdLock)` 锁住要改的行。
   - 校验失败时是否回滚了事务？
   - 耗时操作（解析 Excel、调用外部服务）是否放在事务外，而写入前的关键状态在事务内复核？
2. **状态语义**
   - 涉及状态判断时，确认每个状态之后是否还会流转，不要按字面把状态当成终态。
   - 新增或放开某个状态的操作时，检查待签、审批记录、邮件通知是否都一致。
3. **重复实现**
   - 新增方法前，先全局搜索是否已有相同或相似实现（尤其是 Repository 之间、Workflow 引擎内），优先复用。
   - 修改某段逻辑时，搜索是否还有复制的副本需要同步修改。
4. **影响面**
   - 修改表结构或字段含义时，搜索所有使用方：查询、导出 Excel、PDF 打印、邮件、报表。
   - 删除或改名列时，说明部署顺序（先兼容再删列）。
5. **多语言**：新增或修改的提示语在三个 resx 和 Designer 中都已同步，且 key 前缀正确。
6. **返回值**：失败使用 `Failure` 并带正确的 HTTP 码；接口返回的提示语来自多语言资源。
7. **工程卫生**
   - 不要顺带改动无关文件（编码、BOM、空白、格式化），保持 diff 只包含本次需求。
   - 注释简短，说明"为什么"，不复述代码。
8. **验证**：执行编译命令并确认 0 错误；说明哪些逻辑无法靠编译验证、需要人工测试的场景。
