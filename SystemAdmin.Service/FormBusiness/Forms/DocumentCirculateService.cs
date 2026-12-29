using HtmlAgilityPack;
using SqlSugar;
using SystemAdmin.CommonSetup.Security;
using SystemAdmin.CommonSetup.Sql;
using SystemAdmin.Model.FormBusiness.Forms.DocumentCirculate.Commands;
using SystemAdmin.Model.FormBusiness.Forms.DocumentCirculate.Dto;
using SystemAdmin.Model.FormBusiness.Forms.DocumentCirculate.Entity;
using SystemAdmin.Repository.FormBusiness.Forms;
using SystemAdmin.Repository.FormBusiness.Workflow;

namespace SystemAdmin.Service.FormBusiness.Forms
{
    /// <summary>
    /// 传签单服务类
    /// </summary>
    public class DocumentCirculateService
    {
        private readonly CurrentUser _loginuser;
        private readonly SqlSugarScope _db;
        private readonly FormPermissionChecker _formChecker;
        private readonly DocumentCirculateRepository _documentCirculate;
        private readonly FormManager _formmanger;
        private readonly LocalizationService _localization;
        private readonly string _form = "FormBusiness.Forms.";

        public DocumentCirculateService(CurrentUser loginuser, SqlSugarScope db, FormPermissionChecker formchecker, DocumentCirculateRepository documentCirculate, FormManager formmanger, LocalizationService localization)
        {
            _loginuser = loginuser;
            _db = db;
            _formChecker = formchecker;
            _documentCirculate = documentCirculate;
            _formmanger = formmanger;
            _localization = localization;
        }

        /// <summary>
        /// 初始化传签单
        /// </summary>
        public async Task<Result<DocumentCirculateDto>> InitDocumentCirculate(string formTypeId)
        {
            var formId = await _db.ExecuteInTranAsync(async () =>
            {
                var newFormId = await _formmanger.InitFormInstance(long.Parse(formTypeId));

                var documentCirculate = new DocumentCirculateEntity()
                {
                    FormId = long.Parse(newFormId),
                    IssueDept = null,
                    CirculationPurpose = null,
                    ContentSummary = null,
                    CreatedBy = _loginuser.UserId,
                    CreatedDate = DateTime.Now
                };

                await _documentCirculate.InitDocumentCirculate(documentCirculate);
                await _formmanger.MatchWorkflowRule(long.Parse(newFormId));
                return newFormId;
            });

            var documentCirculateDto = await _documentCirculate.GetDocumentCirculate(long.Parse(formId));
            documentCirculateDto.Attachment = await _formmanger.GetAttachmentList(long.Parse(formId));
            documentCirculateDto.AddReview = await _formmanger.GetAddReviewList(long.Parse(formId));
            documentCirculateDto.ReviewRecord = await _formmanger.GetReviewRecordList(long.Parse(formId));
            documentCirculateDto.StepFieldPermission = await _formmanger.GetStepFieldPermissionList(long.Parse(formId), _loginuser.UserId, "Review");
            return Result<DocumentCirculateDto>.Ok(documentCirculateDto);
        }

        /// <summary>
        /// 查询传签单明细
        /// </summary>
        public async Task<Result<DocumentCirculateDto>> GetDocumentCirculate(string formId, string type)
        {
            var isCan = await _formChecker.CanView(long.Parse(formId), type);
            if (!isCan)
            {
                return Result<DocumentCirculateDto>.Failure(400, _localization.ReturnMsg($"{_form}NotCanView"));
            }

            var form = await _documentCirculate.GetDocumentCirculate(long.Parse(formId));
            form.ContentSummary = SanitizeContent(form.ContentSummary);
            form.Attachment = await _formmanger.GetAttachmentList(long.Parse(formId));
            form.AddReview = await _formmanger.GetAddReviewList(long.Parse(formId));
            form.ReviewRecord = await _formmanger.GetReviewRecordList(long.Parse(formId));
            form.StepFieldPermission = await _formmanger.GetStepFieldPermissionList(form.FormId, _loginuser.UserId, type);
            return Result<DocumentCirculateDto>.Ok(form);
        }

        private static string? SanitizeContent(string? html)
        {
            if (string.IsNullOrEmpty(html)) return html;
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "p", "br", "strong", "b", "em", "i", "s", "u", "mark", "span", "div",
                "ul", "ol", "li", "blockquote", "h1", "h2", "h3", "h4", "h5", "h6",
                "table", "tbody", "thead", "tfoot", "tr", "th", "td", "colgroup", "col", "hr"
            };
            var document = new HtmlDocument();
            document.LoadHtml(html);
            foreach (var node in document.DocumentNode.Descendants().ToList())
            {
                if (node.NodeType == HtmlNodeType.Comment) { node.Remove(); continue; }
                if (node.NodeType != HtmlNodeType.Element) continue;
                if (!allowed.Contains(node.Name)) { node.Remove(); continue; }
                foreach (var attribute in node.Attributes.ToList()) node.Attributes.Remove(attribute);
            }
            return document.DocumentNode.InnerHtml;
        }

        /// <summary>
        /// 保存传签单
        /// </summary>
        public async Task<Result<int>> SaveDocumentCirculate(DocumentCirculateSave save)
        {
            var entity = new DocumentCirculateEntity()
            {
                FormId = long.Parse(save.FormId),
                IssueDept = save.IssueDept,
                CirculationPurpose = save.CirculationPurpose,
                ContentSummary = SanitizeContent(save.ContentSummary),
                ModifiedBy = _loginuser.UserId,
                ModifiedDate = DateTime.Now
            };
            var txResult = await _db.ExecuteInTranAsync(async () =>
            {
                var count = await _documentCirculate.SaveDocumentCirculate(entity);
                await _formmanger.SaveFormInstance(long.Parse(save.FormId));
                return new { count };
            });
            var count = txResult.count;

            return count >= 1
                    ? Result<int>.Ok(count, _localization.ReturnMsg($"{_form}SaveSuccess"))
                    : Result<int>.Failure(400, _localization.ReturnMsg($"{_form}SaveFailed"));
        }
    }
}
