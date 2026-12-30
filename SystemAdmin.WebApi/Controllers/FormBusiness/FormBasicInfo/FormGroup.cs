using Microsoft.AspNetCore.Mvc;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Commands;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Dto;
using SystemAdmin.Model.FormBusiness.FormBasicInfo.Queries;
using SystemAdmin.Service.FormBusiness.FormBasicInfo;
using SystemAdmin.WebApi.Attributes;

namespace SystemAdmin.WebApi.Controllers.FormBusiness.FormBasicInfo
{
    /// <summary>
    /// 表单组别接口
    /// </summary>
    [JwtAuthorize]
    [RoutingAuthorize]
    [Route("api/FormBusiness/FormBasicInfo/[controller]/[action]")]
    [ApiController]
    public class FormGroup : ControllerBase
    {
        private readonly FormGroupService _formGroupService;
        public FormGroup(FormGroupService formGroupService)
        {
            _formGroupService = formGroupService;
        }

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单组别] 新增表单组别")]
        public Task<Result<int>> InsertFormGroupInfo([FromBody] FormGroupUpsert upsert)
            => _formGroupService.InsertFormGroupInfo(upsert);

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单组别] 删除表单组别")]
        public Task<Result<int>> DeleteFormGroupInfo([FromForm] string formGroupId)
            => _formGroupService.DeleteFormGroupInfo(formGroupId);

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单组别] 修改表单组别")]
        public Task<Result<int>> UpdateFormGroupInfo([FromBody] FormGroupUpsert upsert)
            => _formGroupService.UpdateFormGroupInfo(upsert);

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单组别] 查询表单组别实体")]
        public Task<Result<FormGroupDto>> GetFormGroupEntity([FromForm] string formGroupId)
            => _formGroupService.GetFormGroupEntity(formGroupId);

        [HttpPost]
        [Tags("表单业务管理-表单基础信息")]
        [EndpointSummary("[表单组别] 查询表单组别分页")]
        public Task<ResultPaged<FormGroupDto>> GetFormGroupPage([FromBody] GetFormGroupPage getPage)
            => _formGroupService.GetFormGroupPage(getPage);
    }
}
