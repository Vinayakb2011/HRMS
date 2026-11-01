using HotelRental.Application.Electricity;
using HotelRental.Application.Security;
using HotelRental.Application.Settings;
using HotelRental.Contracts.Electricity;
using HotelRental.Contracts.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelRental.Api.Controllers;

[ApiController]
[Route("api/v1/electricity-entries")]
[Authorize(Policy = Permissions.MasterDataView)]
public sealed class ElectricityEntriesController(IElectricityService electricity) : ControllerBase
{
    [HttpGet("workspace")]
    public Task<ElectricityWorkspaceResponse> Workspace([FromQuery] Guid hotelId, [FromQuery] int year, [FromQuery] int month,
        CancellationToken cancellationToken) =>
        electricity.GetWorkspaceAsync(hotelId, year, month, cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<ElectricityEntryResponse> Get(Guid id, CancellationToken cancellationToken) => electricity.GetAsync(id, cancellationToken);

    [HttpPut]
    [Authorize(Policy = Permissions.ElectricityEnter)]
    public Task<ElectricityEntryResponse> Save(ElectricityEntryRequest request, CancellationToken cancellationToken) =>
        electricity.SaveAsync(request, cancellationToken);

    [HttpPut("bulk")]
    [Authorize(Policy = Permissions.ElectricityEnter)]
    public Task<IReadOnlyList<ElectricityEntryResponse>> SaveBulk(BulkElectricityEntryRequest request, CancellationToken cancellationToken) =>
        electricity.SaveBulkAsync(request, cancellationToken);

    [HttpPost("approve")]
    [Authorize(Policy = Permissions.ElectricityApprove)]
    public Task<IReadOnlyList<ElectricityEntryResponse>> Approve(ApproveElectricityRequest request, CancellationToken cancellationToken) =>
        electricity.ApproveAsync(request, cancellationToken);

    [HttpPost("skip")]
    [Authorize(Policy = Permissions.ElectricityEnter)]
    public Task<ElectricityEntryResponse> Skip(ElectricitySkipRequest request, CancellationToken cancellationToken) =>
        electricity.SkipAsync(request, cancellationToken);

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Policy = Permissions.ElectricityEnter)]
    public Task<ElectricityEntryResponse> Cancel(Guid id, CancellationToken cancellationToken) => electricity.CancelAsync(id, cancellationToken);

    [HttpPut("{id:guid}/document")]
    [Authorize(Policy = Permissions.ElectricityEnter)]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<ElectricityEntryResponse> UploadDocument(Guid id, IFormFile file, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        return await electricity.SetDocumentAsync(id, stream, file.FileName, cancellationToken);
    }

    [HttpGet("{id:guid}/document")]
    public async Task<IActionResult> GetDocument(Guid id, CancellationToken cancellationToken)
    {
        var document = await electricity.OpenDocumentAsync(id, cancellationToken);
        return File(document.Content, document.ContentType, document.FileName);
    }
}

[ApiController]
[Route("api/v1/settings")]
[Authorize(Policy = Permissions.ConfigurationManage)]
public sealed class SettingsController(ISettingsService settings) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<SettingResponse>> List(CancellationToken cancellationToken) => settings.ListAsync(cancellationToken);

    [HttpPut("{key}")]
    public Task<SettingResponse> Update(string key, UpdateSettingRequest request, CancellationToken cancellationToken) =>
        settings.UpdateAsync(key, request, cancellationToken);
}
