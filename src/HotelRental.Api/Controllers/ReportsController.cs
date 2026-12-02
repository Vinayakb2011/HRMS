using HotelRental.Application.Reports;
using HotelRental.Application.Security;
using HotelRental.Contracts.Dashboard;
using HotelRental.Contracts.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelRental.Api.Controllers;

[ApiController]
[Route("api/v1/reports")]
[Authorize(Policy = Permissions.ReportsView)]
public sealed class ReportsController(IReportService reports, IAuthorizationService authorization) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<ReportDefinitionResponse>> List()
    {
        var visible = new List<ReportDefinitionResponse>();
        foreach (var report in reports.Reports)
        {
            if (await CanRunAsync(report))
            {
                visible.Add(new ReportDefinitionResponse(report.Code, report.Title, report.Description, report.Category, report.Filters, report.StatusOptions));
            }
        }

        return visible;
    }

    [HttpGet("{code}")]
    public async Task<ActionResult<ReportResult>> Run(string code, [FromQuery] ReportQuery query, CancellationToken cancellationToken)
    {
        var report = reports.Find(code);
        return await CanRunAsync(report) ? await reports.RunAsync(report, query, cancellationToken) : Forbid();
    }

    [HttpGet("{code}/export")]
    public async Task<IActionResult> Export(string code, [FromQuery] string format, [FromQuery] ReportQuery query, CancellationToken cancellationToken)
    {
        var report = reports.Find(code);
        if (!await CanRunAsync(report))
        {
            return Forbid();
        }

        var file = await reports.ExportAsync(report, query, format, cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }

    private async Task<bool> CanRunAsync(IReport report) =>
        report.ExtraPermission is not { } permission || (await authorization.AuthorizeAsync(User, permission)).Succeeded;
}

[ApiController]
[Route("api/v1/dashboard")]
[Authorize(Policy = Permissions.DashboardView)]
public sealed class DashboardController(IDashboardService dashboard) : ControllerBase
{
    [HttpGet]
    public Task<DashboardResponse> Get([FromQuery] int? year, [FromQuery] int? month, CancellationToken cancellationToken) =>
        dashboard.GetAsync(year, month, cancellationToken);
}
