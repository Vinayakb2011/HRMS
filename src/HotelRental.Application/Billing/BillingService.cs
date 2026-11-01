using System.Globalization;
using HotelRental.Application.Abstractions;
using HotelRental.Application.Auditing;
using HotelRental.Contracts.Billing;
using HotelRental.Domain.Auditing;
using HotelRental.Domain.Billing;
using HotelRental.Domain.Common;
using HotelRental.Domain.Electricity;
using HotelRental.Domain.Invoices;
using HotelRental.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelRental.Application.Billing;

public interface IBillingService
{
    Task<BillingPreviewResponse> PreviewAsync(BillingRunRequest request, CancellationToken cancellationToken);

    Task<ExecutionResponse> RunAsync(BillingRunRequest request, TriggerSource trigger, DateTimeOffset? scheduledFireTime,
        CancellationToken cancellationToken);

    /// <summary>Generates a single invoice for one agreement and billing unit (used by replace).</summary>
    Task<Guid?> GenerateSingleAsync(Guid agreementId, string unitKey, int year, int month, Guid? replacesInvoiceId,
        CancellationToken cancellationToken);
}

internal sealed class BillingService(
    IApplicationDbContext db,
    BillingPlanner planner,
    IInvoiceNumberAllocator numberAllocator,
    IDatabaseErrors databaseErrors,
    IAuditService auditService,
    ICurrentUser currentUser,
    IEnumerable<IInvoiceGeneratedHandler> generatedHandlers,
    TimeProvider timeProvider,
    ILogger<BillingService> logger) : IBillingService
{
    private static readonly TimeSpan StaleRunThreshold = TimeSpan.FromHours(2);

    public async Task<BillingPreviewResponse> PreviewAsync(BillingRunRequest request, CancellationToken cancellationToken)
    {
        var plan = await planner.PlanAsync(request.BillingYear, request.BillingMonth, request.HotelId, request.TenantId,
            request.RentalAgreementId, null, false, cancellationToken);
        var items = plan.Invoices.Select(ToPreviewItem).ToList();
        var ready = items.Where(i => i.Status == PlanStatus.Ready).ToList();
        return new BillingPreviewResponse
        {
            BillingYear = request.BillingYear,
            BillingMonth = request.BillingMonth,
            ReadyCount = ready.Count,
            AlreadyInvoicedCount = items.Count(i => i.Status == PlanStatus.AlreadyInvoiced),
            SkippedCount = items.Count(i => i.Status == PlanStatus.Skipped),
            HeldCount = items.Count(i => i.Status == PlanStatus.Held),
            ErrorCount = items.Count(i => i.Status == PlanStatus.Error),
            TotalTaxableAmount = ready.Sum(i => i.TaxableAmount),
            TotalTaxAmount = ready.Sum(i => i.TaxAmount),
            TotalAmount = ready.Sum(i => i.TotalAmount),
            Warnings = plan.Warnings,
            Items = items,
        };
    }

    public async Task<ExecutionResponse> RunAsync(BillingRunRequest request, TriggerSource trigger, DateTimeOffset? scheduledFireTime,
        CancellationToken cancellationToken)
    {
        BillingPeriod.For(request.BillingYear, request.BillingMonth);
        var execution = await StartExecutionAsync(request, trigger, scheduledFireTime, cancellationToken);
        var counters = new RunCounters();
        try
        {
            var plan = await planner.PlanAsync(request.BillingYear, request.BillingMonth, request.HotelId, request.TenantId,
                request.RentalAgreementId, null, false, cancellationToken);
            foreach (var planned in plan.Invoices)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var item = planned.Status == PlanStatus.Ready
                    ? await GenerateAsync(planned, request.BillingYear, request.BillingMonth, execution.Id, null, cancellationToken)
                    : ItemFor(planned, planned.Status switch
                    {
                        PlanStatus.AlreadyInvoiced => ExecutionItemStatus.AlreadyInvoiced,
                        PlanStatus.Held => ExecutionItemStatus.Held,
                        PlanStatus.Error => ExecutionItemStatus.Failed,
                        _ => ExecutionItemStatus.Skipped,
                    }, planned.Message);

                item.SchedulerExecutionId = execution.Id;
                item.CreatedAt = timeProvider.GetUtcNow();
                counters.Record(planned, item);
                db.SchedulerExecutionItems.Add(item);
                await db.SaveChangesAsync(cancellationToken);
                db.ChangeTracker.Clear();
            }

            if (plan.Warnings.Count > 0)
            {
                counters.Errors.InsertRange(0, plan.Warnings.Take(5));
            }

            await CompleteExecutionAsync(execution.Id, counters, null, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Billing run {ExecutionId} failed", execution.Id);
            db.ChangeTracker.Clear();
            await CompleteExecutionAsync(execution.Id, counters, exception.Message, CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
            db.ChangeTracker.Clear();
            await CompleteExecutionAsync(execution.Id, counters, "Cancelled before completion.", CancellationToken.None, ExecutionStatus.Cancelled);
            throw;
        }

        return await LoadExecutionAsync(execution.Id, cancellationToken);
    }

    public async Task<Guid?> GenerateSingleAsync(Guid agreementId, string unitKey, int year, int month, Guid? replacesInvoiceId,
        CancellationToken cancellationToken)
    {
        var plan = await planner.PlanAsync(year, month, null, null, agreementId, unitKey, ignoreExistingInvoices: replacesInvoiceId is not null,
            cancellationToken);
        var planned = plan.Invoices.FirstOrDefault(p => p.UnitKey == unitKey)
                      ?? throw new BusinessRuleException("The charge is no longer configured for this month; nothing was generated.");
        if (planned.Status != PlanStatus.Ready)
        {
            throw new BusinessRuleException(planned.Message ?? $"The invoice cannot be generated ({planned.Status}).");
        }

        var item = await GenerateAsync(planned, year, month, null, replacesInvoiceId, cancellationToken);
        return item.Status == ExecutionItemStatus.Succeeded
            ? item.InvoiceId
            : throw new BusinessRuleException(item.Message ?? "The invoice could not be generated.");
    }

    private async Task<SchedulerExecutionItem> GenerateAsync(PlannedInvoice planned, int year, int month, Guid? executionId,
        Guid? replacesInvoiceId, CancellationToken cancellationToken)
    {
        var agreement = planned.Agreement;
        Invoice invoice;
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            if (replacesInvoiceId is { } originalId)
            {
                // Saved first so the duplicate-prevention index never sees two live invoices for the same month.
                var original = await db.Invoices.FirstAsync(i => i.Id == originalId, cancellationToken);
                original.InvoiceStatus = InvoiceStatus.Replaced;
                await db.SaveChangesAsync(cancellationToken);
            }

            var hotel = await db.Hotels.AsNoTracking().FirstAsync(h => h.Id == agreement.HotelId, cancellationToken);
            var tenant = await db.Tenants.AsNoTracking().FirstAsync(t => t.Id == agreement.TenantId, cancellationToken);
            var (start, end) = BillingPeriod.For(year, month);
            var bank = await db.HotelBankAccounts.AsNoTracking()
                .FirstOrDefaultAsync(b => b.HotelId == hotel.Id && b.IsActive && b.IsDefaultForInvoice && b.EffectiveFrom <= start &&
                                          (b.EffectiveTo == null || b.EffectiveTo >= start), cancellationToken);

            var dueDay = agreement.PaymentDueDay ?? hotel.DefaultPaymentDueDay;
            var invoiceDate = start;
            var dueDate = new DateOnly(year, month, Math.Min(dueDay, DateTime.DaysInMonth(year, month)));
            var financialYear = BillingPeriod.FinancialYear(invoiceDate, hotel.FinancialYearStartMonth);
            var number = await numberAllocator.AllocateAsync(hotel.Id, planned.Category, financialYear, cancellationToken);
            var anyTax = planned.Lines.Any(l => l.TaxApplicable);

            invoice = new Invoice
            {
                HotelId = hotel.Id,
                TenantId = tenant.Id,
                RentalAgreementId = agreement.Id,
                InvoiceNumber = number,
                InvoiceCategory = planned.Category,
                ChargeTypeId = planned.ChargeTypeId,
                BillingUnitKey = planned.UnitKey,
                FinancialYear = financialYear,
                BillingYear = year,
                BillingMonth = month,
                BillingPeriodStart = start,
                BillingPeriodEnd = end,
                InvoiceDate = invoiceDate,
                DueDate = dueDate,
                Currency = hotel.DefaultCurrency,
                PlaceOfSupply = $"{tenant.State} ({tenant.StateCode})",
                TenantGstNumberSnapshot = tenant.GstNumber,
                TenantPanNumberSnapshot = tenant.PanNumber,
                HotelGstNumberSnapshot = hotel.GstNumber,
                HotelPanNumberSnapshot = hotel.PanNumber,
                TaxMode = TaxCalculator.ModeFor(anyTax, tenant.IsIgstApplicable),
                AmountInWords = string.Empty,
                SchedulerExecutionId = executionId,
                ReplacesInvoiceId = replacesInvoiceId,
                InvoiceStatus = InvoiceStatus.Generated,
                SnapshotJson = InvoiceSnapshots.Create(hotel, tenant, agreement, bank, dueDay).Serialize(),
                Lines = planned.Lines.Select(l => InvoiceLine.Create(l.Description, l.SacCode, l.Quantity, l.Unit, l.Rate, l.Amounts,
                    l.DisplayOrder, l.ChargeTypeId, l.ElectricityEntryId)).ToList(),
            };
            invoice.ApplyTotals();
            db.Invoices.Add(invoice);

            var entryIds = planned.Lines.Where(l => l.ElectricityEntryId is not null).Select(l => l.ElectricityEntryId!.Value).ToList();
            if (entryIds.Count > 0)
            {
                foreach (var entry in await db.ElectricityEntries.Where(e => entryIds.Contains(e.Id)).ToListAsync(cancellationToken))
                {
                    entry.EntryStatus = ElectricityEntryStatus.IncludedInInvoice;
                    entry.InvoiceId = invoice.Id;
                }
            }

            auditService.Add(new AuditEvent(nameof(Invoice), invoice.Id.ToString(), AuditActions.InvoiceGeneration,
                NewValues: new { invoice.InvoiceNumber, invoice.InvoiceCategory, invoice.BillingYear, invoice.BillingMonth, invoice.TotalAmount },
                SchedulerExecutionId: executionId));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception exception) when (databaseErrors.IsUniqueViolation(exception))
        {
            db.ChangeTracker.Clear();
            return ItemFor(planned, ExecutionItemStatus.AlreadyInvoiced, "Another run generated this invoice concurrently.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Invoice generation failed for agreement {AgreementId} ({UnitKey})", agreement.Id, planned.UnitKey);
            db.ChangeTracker.Clear();
            return ItemFor(planned, ExecutionItemStatus.Failed,
                exception is DomainException ? exception.Message : $"Unexpected error: {exception.Message}");
        }

        db.ChangeTracker.Clear();
        var notes = new List<string>();
        foreach (var handler in generatedHandlers.OrderBy(h => h.Order))
        {
            try
            {
                await handler.OnGeneratedAsync(invoice.Id, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Post-generation step {Handler} failed for invoice {InvoiceId}", handler.GetType().Name, invoice.Id);
                notes.Add($"{handler.GetType().Name.Replace("Handler", string.Empty)} failed: {exception.Message}");
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        }

        var item = ItemFor(planned, ExecutionItemStatus.Succeeded, notes.Count == 0 ? null : string.Join(" ", notes));
        item.InvoiceId = invoice.Id;
        item.InvoiceNumber = invoice.InvoiceNumber;
        return item;
    }

    private async Task<SchedulerExecution> StartExecutionAsync(BillingRunRequest request, TriggerSource trigger, DateTimeOffset? scheduledFireTime,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var lockKey = $"{JobNames.MonthlyInvoiceGeneration}:{request.BillingYear}-{request.BillingMonth:00}";
        var stale = await db.SchedulerExecutions
            .Where(e => e.LockKey == lockKey && e.Status == ExecutionStatus.Running && e.ActualStartTime < now - StaleRunThreshold)
            .ToListAsync(cancellationToken);
        foreach (var abandoned in stale)
        {
            abandoned.Status = ExecutionStatus.Failed;
            abandoned.CompletionTime = now;
            abandoned.ErrorSummary = "Abandoned: the process stopped before the run finished.";
            abandoned.LockKey = null;
        }

        var execution = new SchedulerExecution
        {
            JobName = JobNames.MonthlyInvoiceGeneration,
            ScheduledFireTime = scheduledFireTime,
            ActualStartTime = now,
            BillingYear = request.BillingYear,
            BillingMonth = request.BillingMonth,
            HotelId = request.HotelId,
            Status = ExecutionStatus.Running,
            TriggeredBy = trigger,
            TriggeredByUserId = currentUser.UserId,
            TriggeredByUserName = currentUser.UserName,
            LockKey = lockKey,
        };
        db.SchedulerExecutions.Add(execution);
        auditService.Add(new AuditEvent(nameof(SchedulerExecution), execution.Id.ToString(),
            trigger == TriggerSource.Manual ? AuditActions.ManualSchedulerExecution : AuditActions.SchedulerExecution,
            NewValues: new { request.BillingYear, request.BillingMonth, request.HotelId, request.TenantId, Trigger = trigger.ToString() },
            SchedulerExecutionId: execution.Id));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (databaseErrors.IsUniqueViolation(exception))
        {
            db.ChangeTracker.Clear();
            throw new ConflictException(
                $"A billing run for {new DateOnly(request.BillingYear, request.BillingMonth, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture)} is already in progress.");
        }

        db.ChangeTracker.Clear();
        return execution;
    }

    private async Task CompleteExecutionAsync(Guid executionId, RunCounters counters, string? fatalError, CancellationToken cancellationToken,
        ExecutionStatus? forcedStatus = null)
    {
        var execution = await db.SchedulerExecutions.FirstAsync(e => e.Id == executionId, cancellationToken);
        execution.CompletionTime = timeProvider.GetUtcNow();
        execution.TotalTenants = counters.Tenants.Count;
        execution.FailedTenants = counters.FailedTenants.Count;
        execution.SkippedTenants = counters.Tenants.Count(t => !counters.FailedTenants.Contains(t) && !counters.SucceededTenants.Contains(t));
        execution.SuccessfulTenants = counters.SucceededTenants.Count(t => !counters.FailedTenants.Contains(t));
        execution.TotalInvoices = counters.InvoicesGenerated;
        execution.TotalEmails = await db.EmailOutbox.CountAsync(o => o.InvoiceId != null &&
            db.Invoices.Any(i => i.Id == o.InvoiceId && i.SchedulerExecutionId == executionId), cancellationToken);
        execution.LockKey = null;
        if (fatalError is not null)
        {
            counters.Errors.Insert(0, fatalError);
        }

        execution.ErrorSummary = counters.Errors.Count == 0 ? null : string.Join(Environment.NewLine, counters.Errors.Take(20));
        execution.Status = forcedStatus ?? (fatalError is not null
            ? (counters.InvoicesGenerated > 0 ? ExecutionStatus.PartiallyCompleted : ExecutionStatus.Failed)
            : counters.Failures > 0 && counters.InvoicesGenerated == 0 && counters.Tenants.Count > 0
                ? ExecutionStatus.Failed
                : counters.Failures > 0 || counters.NeedsAction
                    ? ExecutionStatus.PartiallyCompleted
                    : ExecutionStatus.Completed);
        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }

    private async Task<ExecutionResponse> LoadExecutionAsync(Guid id, CancellationToken cancellationToken)
    {
        var execution = await db.SchedulerExecutions.AsNoTracking().FirstAsync(e => e.Id == id, cancellationToken);
        var items = await db.SchedulerExecutionItems.AsNoTracking().Where(i => i.SchedulerExecutionId == id)
            .OrderBy(i => i.CreatedAt).ToListAsync(cancellationToken);
        return ExecutionMapping.ToResponse(execution, items);
    }

    private static SchedulerExecutionItem ItemFor(PlannedInvoice planned, ExecutionItemStatus status, string? message) => new()
    {
        HotelId = planned.Agreement.HotelId,
        TenantId = planned.Agreement.TenantId,
        TenantName = planned.Agreement.Tenant?.DisplayName,
        RentalAgreementId = planned.Agreement.Id,
        AgreementNumber = planned.Agreement.AgreementNumber,
        ChargeDescription = planned.ChargeDescription,
        Status = status,
        Message = message,
        InvoiceNumber = planned.ExistingInvoiceNumber,
    };

    private static BillingPreviewItem ToPreviewItem(PlannedInvoice plan)
    {
        var taxable = plan.Lines.Sum(l => l.Amounts.TaxableAmount);
        var tax = plan.Lines.Sum(l => l.Amounts.TaxAmount);
        var total = plan.Status == PlanStatus.Ready ? Money.RoundToRupee(taxable + tax).RoundedTotal : 0;
        return new BillingPreviewItem
        {
            HotelId = plan.Agreement.HotelId,
            HotelName = plan.Agreement.Hotel?.DisplayName ?? string.Empty,
            TenantId = plan.Agreement.TenantId,
            TenantName = plan.Agreement.Tenant?.DisplayName ?? string.Empty,
            RentalAgreementId = plan.Agreement.Id,
            AgreementNumber = plan.Agreement.AgreementNumber,
            InvoiceCategory = plan.Category.ToString(),
            ChargeDescription = plan.ChargeDescription,
            Status = plan.Status,
            Message = plan.Message,
            ExistingInvoiceNumber = plan.ExistingInvoiceNumber,
            TaxMode = TaxCalculator.ModeFor(plan.Lines.Any(l => l.TaxApplicable), plan.Agreement.Tenant?.IsIgstApplicable == true).ToString(),
            TaxableAmount = taxable,
            TaxAmount = tax,
            TotalAmount = total,
            Lines = plan.Lines.Select(l => new BillingPreviewLine(l.Description, l.Quantity, l.Unit, l.Rate, l.Amounts.TaxableAmount,
                l.Amounts.CgstAmount, l.Amounts.SgstAmount, l.Amounts.IgstAmount, l.Amounts.TotalAmount)).ToList(),
        };
    }

    private sealed class RunCounters
    {
        public HashSet<Guid> Tenants { get; } = [];
        public HashSet<Guid> SucceededTenants { get; } = [];
        public HashSet<Guid> FailedTenants { get; } = [];
        public List<string> Errors { get; } = [];
        public int InvoicesGenerated { get; private set; }
        public int Failures { get; private set; }
        public bool NeedsAction { get; private set; }

        public void Record(PlannedInvoice planned, SchedulerExecutionItem item)
        {
            var tenantId = planned.Agreement.TenantId;
            Tenants.Add(tenantId);
            switch (item.Status)
            {
                case ExecutionItemStatus.Succeeded:
                    InvoicesGenerated++;
                    SucceededTenants.Add(tenantId);
                    break;
                case ExecutionItemStatus.AlreadyInvoiced:
                    SucceededTenants.Add(tenantId);
                    break;
                case ExecutionItemStatus.Failed:
                    Failures++;
                    FailedTenants.Add(tenantId);
                    Errors.Add($"{item.TenantName} ({item.AgreementNumber}) {item.ChargeDescription}: {item.Message}");
                    break;
            }

            if (planned.RequiresAction)
            {
                NeedsAction = true;
                Errors.Add($"{item.TenantName} ({item.AgreementNumber}) {item.ChargeDescription}: {item.Message}");
            }
        }
    }
}

internal static class ExecutionMapping
{
    public static ExecutionResponse ToResponse(SchedulerExecution execution, IReadOnlyList<SchedulerExecutionItem>? items) => new()
    {
        Id = execution.Id,
        JobName = execution.JobName,
        ScheduledFireTime = execution.ScheduledFireTime,
        ActualStartTime = execution.ActualStartTime,
        CompletionTime = execution.CompletionTime,
        BillingYear = execution.BillingYear,
        BillingMonth = execution.BillingMonth,
        HotelId = execution.HotelId,
        Status = execution.Status.ToString(),
        TotalTenants = execution.TotalTenants,
        SuccessfulTenants = execution.SuccessfulTenants,
        FailedTenants = execution.FailedTenants,
        SkippedTenants = execution.SkippedTenants,
        TotalInvoices = execution.TotalInvoices,
        TotalEmails = execution.TotalEmails,
        ErrorSummary = execution.ErrorSummary,
        TriggeredBy = execution.TriggeredBy.ToString(),
        TriggeredByUserId = execution.TriggeredByUserId,
        TriggeredByUserName = execution.TriggeredByUserName,
        Items = items?.Select(i => new ExecutionItemResponse(i.Id, i.HotelId, i.TenantId, i.TenantName, i.RentalAgreementId, i.AgreementNumber,
            i.ChargeDescription, i.Status.ToString(), i.InvoiceId, i.InvoiceNumber, i.Message, i.CreatedAt)).ToList(),
    };
}
