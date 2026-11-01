using HotelRental.Application.Security;
using HotelRental.Application.Tenants;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Tenants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelRental.Api.Controllers;

[ApiController]
[Route("api/v1/tenants")]
[Authorize(Policy = Permissions.MasterDataView)]
public sealed class TenantsController(ITenantService tenants) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<TenantResponse>> Search([FromQuery] TenantQuery query, CancellationToken cancellationToken) =>
        tenants.SearchAsync(query, cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<TenantResponse> Get(Guid id, CancellationToken cancellationToken) => tenants.GetAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public async Task<ActionResult<TenantResponse>> Create(TenantRequest request, CancellationToken cancellationToken)
    {
        var tenant = await tenants.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = tenant.Id }, tenant);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public Task<TenantResponse> Update(Guid id, TenantRequest request, CancellationToken cancellationToken) =>
        tenants.UpdateAsync(id, request, cancellationToken);

    [HttpPost("{id:guid}/enable")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public Task<TenantResponse> Enable(Guid id, CancellationToken cancellationToken) => tenants.SetActiveAsync(id, true, cancellationToken);

    [HttpPost("{id:guid}/disable")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public Task<TenantResponse> Disable(Guid id, CancellationToken cancellationToken) => tenants.SetActiveAsync(id, false, cancellationToken);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await tenants.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}

[ApiController]
[Route("api/v1/rental-agreements")]
[Authorize(Policy = Permissions.MasterDataView)]
public sealed class RentalAgreementsController(IRentalAgreementService agreements) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<RentalAgreementResponse>> Search([FromQuery] RentalAgreementQuery query, CancellationToken cancellationToken) =>
        agreements.SearchAsync(query, cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<RentalAgreementResponse> Get(Guid id, CancellationToken cancellationToken) => agreements.GetAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public async Task<ActionResult<RentalAgreementResponse>> Create(RentalAgreementRequest request, CancellationToken cancellationToken)
    {
        var agreement = await agreements.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = agreement.Id }, agreement);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public Task<RentalAgreementResponse> Update(Guid id, RentalAgreementRequest request, CancellationToken cancellationToken) =>
        agreements.UpdateAsync(id, request, cancellationToken);

    [HttpPost("{id:guid}/enable")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public Task<RentalAgreementResponse> Enable(Guid id, CancellationToken cancellationToken) =>
        agreements.SetActiveAsync(id, true, cancellationToken);

    [HttpPost("{id:guid}/disable")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public Task<RentalAgreementResponse> Disable(Guid id, CancellationToken cancellationToken) =>
        agreements.SetActiveAsync(id, false, cancellationToken);

    [HttpPost("{id:guid}/terminate")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public Task<RentalAgreementResponse> Terminate(Guid id, TerminateAgreementRequest request, CancellationToken cancellationToken) =>
        agreements.TerminateAsync(id, request, cancellationToken);

    [HttpPost("{id:guid}/renew")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public async Task<ActionResult<RentalAgreementResponse>> Renew(Guid id, RenewAgreementRequest request, CancellationToken cancellationToken)
    {
        var renewal = await agreements.RenewAsync(id, request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = renewal.Id }, renewal);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await agreements.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPut("{id:guid}/document")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<RentalAgreementResponse> UploadDocument(Guid id, IFormFile file, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        return await agreements.SetDocumentAsync(id, stream, file.FileName, cancellationToken);
    }

    [HttpGet("{id:guid}/document")]
    public async Task<IActionResult> GetDocument(Guid id, CancellationToken cancellationToken)
    {
        var document = await agreements.OpenDocumentAsync(id, cancellationToken);
        return File(document.Content, document.ContentType, document.FileName);
    }
}

[ApiController]
[Route("api/v1/opening-balances")]
[Authorize(Policy = Permissions.MasterDataView)]
public sealed class OpeningBalancesController(IOpeningBalanceService balances) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<OpeningBalanceResponse>> List([FromQuery] Guid? hotelId, [FromQuery] Guid? tenantId, CancellationToken cancellationToken) =>
        balances.ListAsync(hotelId, tenantId, cancellationToken);

    [HttpPost]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public async Task<ActionResult<OpeningBalanceResponse>> Create(OpeningBalanceRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await balances.CreateAsync(request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await balances.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
