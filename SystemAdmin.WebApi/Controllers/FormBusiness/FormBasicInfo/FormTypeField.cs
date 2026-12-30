using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Commands;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Dto;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Queries;
using SystemAdmin.Service.FormBusiness.FormBasicInfo;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.FormBasicInfo
{
    /// <summary>
    /// 表单栏位接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/FormBusiness/FormBasicInfo/[controller]/[action]")]
    [ApiController]
    public class FormTypeField : ControllerBase
    {
        private readonly FormTypeFieldService _formTypeFieldService;
        public FormTypeField(FormTypeFieldService formTypeFieldService)
        {
            _formTypeFieldService = formTypeFieldService;
        }

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单栏位] 表单组别下拉")]
        public Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
            => _formTypeFieldService.GetFormGroupDrop();

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单栏位] 表单类别下拉")]
        public Task<Result<List<FormTypeDropDto>>> GetFormTypeDrop([FromForm] string formGroupId)
            => _formTypeFieldService.GetFormTypeDrop(formGroupId);

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单栏位] 新增表单栏位")]
        public Task<Result<int>> InsertFormTypeField([FromBody] FormTypeFieldUpsert upsert)
            => _formTypeFieldService.InsertFormTypeField(upsert);

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单栏位] 删除表单栏位")]
        public Task<Result<int>> DeleteFormTypeField([FromForm] string fieldId)
            => _formTypeFieldService.DeleteFormTypeField(fieldId);

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单栏位] 修改表单栏位")]
        public Task<Result<int>> UpdateFormTypeField([FromBody] FormTypeFieldUpsert upsert)
            => _formTypeFieldService.UpdateFormTypeField(upsert);

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单栏位] 查询表单栏位实体")]
        public Task<Result<FormTypeFieldDto>> GetFormTypeFieldEntity([FromForm] string fieldId)
            => _formTypeFieldService.GetFormTypeFieldEntity(fieldId);

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单栏位] 查询表单栏位分页")]
        public Task<ResultPaged<FormTypeFieldDto>> GetFormTypeFieldPage([FromBody] GetFormTypeFieldPage getPage)
            => _formTypeFieldService.GetFormTypeFieldPage(getPage);
    }
}
