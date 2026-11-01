using FluentValidation;
using HotelRental.Application.Abstractions;
using HotelRental.Application.Common;
using HotelRental.Contracts.Billing;
using HotelRental.Contracts.Common;
using HotelRental.Domain.Common;
using HotelRental.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Billing;

public sealed class BillingRunRequestValidator : AbstractValidator<BillingRunRequest>
{
    public BillingRunRequestValidator()
    {
        RuleFor(x => x.BillingYear).InclusiveBetween(2000, 2100);
        RuleFor(x => x.BillingMonth).InclusiveBetween(1, 12);
    }
}

public sealed class ExecutionQuery : PageQuery
{
    public string? JobName { get; set; }
    public string? Status { get; set; }
    public int? BillingYear { get; set; }
    public int? BillingMonth { get; set; }
}

public interface IExecutionQueryService
{
    Task<PagedResult<ExecutionResponse>> SearchAsync(ExecutionQuery query, CancellationToken cancellationToken);
    Task<ExecutionResponse> GetAsync(Guid id, CancellationToken cancellationToken);
}

internal sealed class ExecutionQueryService(IApplicationDbContext db) : IExecutionQueryService
{
    public async Task<PagedResult<ExecutionResponse>> SearchAsync(ExecutionQuery query, CancellationToken cancellationToken)
    {
        var executions = db.SchedulerExecutions.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.JobName))
        {
            executions = executions.Where(e => e.JobName == query.JobName);
        }

        if (Enum.TryParse<ExecutionStatus>(query.Status, true, out var status))
        {
            executions = executions.Where(e => e.Status == status);
        }

        if (query.BillingYear is { } year)
        {
            executions = executions.Where(e => e.BillingYear == year);
        }

        if (query.BillingMonth is { } month)
        {
            executions = executions.Where(e => e.BillingMonth == month);
        }

        var page = await executions.OrderByDescending(e => e.ActualStartTime).ToPagedResultAsync(query, cancellationToken);
        return new PagedResult<ExecutionResponse>(page.Items.Select(e => ExecutionMapping.ToResponse(e, null)).ToList(),
            page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<ExecutionResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var execution = await db.SchedulerExecutions.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, cancellationToken)
                        ?? throw new NotFoundException(nameof(SchedulerExecution), id);
        var items = await db.SchedulerExecutionItems.AsNoTracking().Where(i => i.SchedulerExecutionId == id)
            .OrderBy(i => i.CreatedAt).ToListAsync(cancellationToken);
        return ExecutionMapping.ToResponse(execution, items);
    }
}
