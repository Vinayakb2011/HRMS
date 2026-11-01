using HotelRental.Application.Charges;
using HotelRental.Application.Security;
using HotelRental.Contracts.Charges;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelRental.Api.Controllers;

[ApiController]
[Route("api/v1/charge-types")]
[Authorize(Policy = Permissions.MasterDataView)]
public sealed class ChargeTypesController(IChargeTypeService chargeTypes) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ChargeTypeResponse>> List([FromQuery] bool? isActive, CancellationToken cancellationToken) =>
        chargeTypes.ListAsync(isActive, cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<ChargeTypeResponse> Get(Guid id, CancellationToken cancellationToken) => chargeTypes.GetAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Policy = Permissions.ConfigurationManage)]
    public async Task<ActionResult<ChargeTypeResponse>> Create(ChargeTypeRequest request, CancellationToken cancellationToken)
    {
        var type = await chargeTypes.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = type.Id }, type);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.ConfigurationManage)]
    public Task<ChargeTypeResponse> Update(Guid id, ChargeTypeRequest request, CancellationToken cancellationToken) =>
        chargeTypes.UpdateAsync(id, request, cancellationToken);

    [HttpPost("{id:guid}/enable")]
    [Authorize(Policy = Permissions.ConfigurationManage)]
    public Task<ChargeTypeResponse> Enable(Guid id, CancellationToken cancellationToken) => chargeTypes.SetActiveAsync(id, true, cancellationToken);

    [HttpPost("{id:guid}/disable")]
    [Authorize(Policy = Permissions.ConfigurationManage)]
    public Task<ChargeTypeResponse> Disable(Guid id, CancellationToken cancellationToken) => chargeTypes.SetActiveAsync(id, false, cancellationToken);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.ConfigurationManage)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await chargeTypes.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}

[ApiController]
[Route("api/v1/tenant-charge-configurations")]
[Authorize(Policy = Permissions.MasterDataView)]
public sealed class TenantChargeConfigurationsController(IChargeConfigurationService configurations) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ChargeConfigurationResponse>> List([FromQuery] Guid? rentalAgreementId, CancellationToken cancellationToken) =>
        configurations.ListAsync(rentalAgreementId, cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<ChargeConfigurationResponse> Get(Guid id, CancellationToken cancellationToken) => configurations.GetAsync(id, cancellationToken);

    [HttpGet("{id:guid}/preview")]
    public Task<ChargePreviewResponse> Preview(Guid id, CancellationToken cancellationToken) => configurations.PreviewAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public async Task<ActionResult<ChargeConfigurationResponse>> Create(ChargeConfigurationRequest request, CancellationToken cancellationToken)
    {
        var configuration = await configurations.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = configuration.Id }, configuration);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public Task<ChargeConfigurationResponse> Update(Guid id, ChargeConfigurationRequest request, CancellationToken cancellationToken) =>
        configurations.UpdateAsync(id, request, cancellationToken);

    [HttpPost("{id:guid}/enable")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public Task<ChargeConfigurationResponse> Enable(Guid id, CancellationToken cancellationToken) =>
        configurations.SetActiveAsync(id, true, cancellationToken);

    [HttpPost("{id:guid}/disable")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public Task<ChargeConfigurationResponse> Disable(Guid id, CancellationToken cancellationToken) =>
        configurations.SetActiveAsync(id, false, cancellationToken);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await configurations.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
