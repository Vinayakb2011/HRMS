using HotelRental.Application.Abstractions;
using HotelRental.Application.Hotels;
using HotelRental.Application.Security;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Hotels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelRental.Api.Controllers;

[ApiController]
[Route("api/v1/hotels")]
[Authorize(Policy = Permissions.MasterDataView)]
public sealed class HotelsController(IHotelService hotels) : ControllerBase
{
    private const long MaxImageRequestBytes = 3 * 1024 * 1024;

    [HttpGet]
    public Task<PagedResult<HotelResponse>> Search([FromQuery] HotelQuery query, CancellationToken cancellationToken) =>
        hotels.SearchAsync(query, cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<HotelResponse> Get(Guid id, CancellationToken cancellationToken) => hotels.GetAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public async Task<ActionResult<HotelResponse>> Create(HotelRequest request, CancellationToken cancellationToken)
    {
        var hotel = await hotels.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = hotel.Id }, hotel);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public Task<HotelResponse> Update(Guid id, HotelRequest request, CancellationToken cancellationToken) =>
        hotels.UpdateAsync(id, request, cancellationToken);

    [HttpPost("{id:guid}/enable")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public Task<HotelResponse> Enable(Guid id, CancellationToken cancellationToken) => hotels.SetActiveAsync(id, true, cancellationToken);

    [HttpPost("{id:guid}/disable")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public Task<HotelResponse> Disable(Guid id, CancellationToken cancellationToken) => hotels.SetActiveAsync(id, false, cancellationToken);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await hotels.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPut("{id:guid}/logo")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    [RequestSizeLimit(MaxImageRequestBytes)]
    public Task<HotelResponse> UploadLogo(Guid id, IFormFile file, CancellationToken cancellationToken) =>
        Upload(id, HotelImageKind.Logo, file, cancellationToken);

    [HttpGet("{id:guid}/logo")]
    public Task<IActionResult> GetLogo(Guid id, CancellationToken cancellationToken) => Download(id, HotelImageKind.Logo, cancellationToken);

    [HttpPut("{id:guid}/signature")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    [RequestSizeLimit(MaxImageRequestBytes)]
    public Task<HotelResponse> UploadSignature(Guid id, IFormFile file, CancellationToken cancellationToken) =>
        Upload(id, HotelImageKind.Signature, file, cancellationToken);

    [HttpGet("{id:guid}/signature")]
    public Task<IActionResult> GetSignature(Guid id, CancellationToken cancellationToken) =>
        Download(id, HotelImageKind.Signature, cancellationToken);

    private async Task<HotelResponse> Upload(Guid id, HotelImageKind kind, IFormFile file, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        return await hotels.SetImageAsync(id, kind, stream, file.FileName, cancellationToken);
    }

    private async Task<IActionResult> Download(Guid id, HotelImageKind kind, CancellationToken cancellationToken)
    {
        var image = await hotels.OpenImageAsync(id, kind, cancellationToken);
        return File(image.Content, image.ContentType);
    }
}

[ApiController]
[Route("api/v1/hotels/{hotelId:guid}/bank-accounts")]
[Authorize(Policy = Permissions.MasterDataView)]
public sealed class HotelBankAccountsController(IBankAccountService accounts) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<BankAccountResponse>> List(Guid hotelId, CancellationToken cancellationToken) =>
        accounts.ListAsync(hotelId, cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<BankAccountResponse> Get(Guid hotelId, Guid id, CancellationToken cancellationToken) =>
        accounts.GetAsync(hotelId, id, cancellationToken);

    [HttpPost]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public async Task<ActionResult<BankAccountResponse>> Create(Guid hotelId, BankAccountRequest request, CancellationToken cancellationToken)
    {
        var account = await accounts.CreateAsync(hotelId, request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { hotelId, id = account.Id }, account);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public Task<BankAccountResponse> Update(Guid hotelId, Guid id, BankAccountRequest request, CancellationToken cancellationToken) =>
        accounts.UpdateAsync(hotelId, id, request, cancellationToken);

    [HttpPost("{id:guid}/enable")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public Task<BankAccountResponse> Enable(Guid hotelId, Guid id, CancellationToken cancellationToken) =>
        accounts.SetActiveAsync(hotelId, id, true, cancellationToken);

    [HttpPost("{id:guid}/disable")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public Task<BankAccountResponse> Disable(Guid hotelId, Guid id, CancellationToken cancellationToken) =>
        accounts.SetActiveAsync(hotelId, id, false, cancellationToken);

    [HttpPost("{id:guid}/set-default")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public Task<BankAccountResponse> SetDefault(Guid hotelId, Guid id, CancellationToken cancellationToken) =>
        accounts.SetDefaultAsync(hotelId, id, cancellationToken);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.MasterDataManage)]
    public async Task<IActionResult> Delete(Guid hotelId, Guid id, CancellationToken cancellationToken)
    {
        await accounts.DeleteAsync(hotelId, id, cancellationToken);
        return NoContent();
    }
}
