using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Commands;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Dto;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Queries;
using SystemAdmin.Service.FormBusiness.FormBasicInfo;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.FormBasicInfo
{
    /// <summary>
    /// 表单类别接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/FormBusiness/FormBasicInfo/[controller]/[action]")]
    [ApiController]
    public class FormType : ControllerBase
    {
        private readonly FormTypeService _formTypeService;
        public FormType(FormTypeService formTypeService)
        {
            _formTypeService = formTypeService;
        }

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单类别] 表单组别下拉")]
        public Task<Result<List<FormGroupDropDto>>> GetFormGroupDrop()
            => _formTypeService.GetFormGroupDrop();

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单类别] 新增表单类别")]
        public Task<Result<int>> InsertFormTypeInfo([FromBody] FormTypeUpsert upsert)
            => _formTypeService.InsertFormTypeInfo(upsert);

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单类别] 删除表单类别")]
        public Task<Result<int>> DeleteFormTypeInfo([FromForm] string fromTypeId)
            => _formTypeService.DeleteFormTypeInfo(fromTypeId);

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单类别] 修改表单类别")]
        public Task<Result<int>> UpdateFormTypeInfo([FromBody] FormTypeUpsert upsert)
            => _formTypeService.UpdateFormTypeInfo(upsert);

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单类别] 查询表单类别实体")]
        public Task<Result<FormTypeDto>> GetFormTypeEntity([FromForm] string fromTypeId)
            => _formTypeService.GetFormTypeEntity(fromTypeId);

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单类别] 查询表单类别分页")]
        public Task<ResultPaged<FormTypeDto>> GetFormTypePage([FromBody] GetFormTypePage getPage)
            => _formTypeService.GetFormTypePage(getPage);
    }
}
