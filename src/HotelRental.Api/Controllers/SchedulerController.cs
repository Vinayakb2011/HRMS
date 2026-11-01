using HotelRental.Application.Scheduling;
using HotelRental.Application.Security;
using HotelRental.Contracts.Scheduler;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelRental.Api.Controllers;

[ApiController]
[Route("api/v1/scheduler")]
[Authorize(Policy = Permissions.SchedulerView)]
public sealed class SchedulerController(ISchedulerService scheduler) : ControllerBase
{
    [HttpGet("configuration")]
    public Task<IReadOnlyList<SchedulerConfigurationResponse>> Configuration(CancellationToken cancellationToken) =>
        scheduler.ListAsync(cancellationToken);

    [HttpPut("configuration/{jobName}")]
    [Authorize(Policy = Permissions.SchedulerManage)]
    public Task<SchedulerConfigurationResponse> Update(string jobName, SchedulerConfigurationRequest request, CancellationToken cancellationToken) =>
        scheduler.UpdateAsync(jobName, request, cancellationToken);

    [HttpPost("jobs/{jobName}/run")]
    [Authorize(Policy = Permissions.SchedulerManage)]
    public Task<SchedulerConfigurationResponse> RunNow(string jobName, CancellationToken cancellationToken) =>
        scheduler.TriggerAsync(jobName, cancellationToken);

    [HttpGet("status")]
    public Task<SchedulerStatusResponse> Status(CancellationToken cancellationToken) => scheduler.GetStatusAsync(cancellationToken);
}
