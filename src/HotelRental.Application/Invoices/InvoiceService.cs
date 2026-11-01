using FluentValidation;
using HotelRental.Application.Abstractions;
using HotelRental.Application.Auditing;
using HotelRental.Application.Billing;
using HotelRental.Application.Common;
using HotelRental.Application.Hotels;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Invoices;
using HotelRental.Domain.Auditing;
using HotelRental.Domain.Billing;
using HotelRental.Domain.Common;
using HotelRental.Domain.Electricity;
using HotelRental.Domain.Invoices;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Invoices;

public sealed class CancelInvoiceRequestValidator : AbstractValidator<CancelInvoiceRequest>
{
    public CancelInvoiceRequestValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
}

public sealed class RecordPaymentRequestValidator : AbstractValidator<RecordPaymentRequest>
{
    public RecordPaymentRequestValidator()
    {
        RuleFor(x => x.PaymentDate).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.PaymentMode).IsEnumName(typeof(PaymentMode), caseSensitive: false);
        RuleFor(x => x.Reference).MaximumLength(100);
        RuleFor(x => x.Remarks).MaximumLength(500);
    }
}

public sealed class CreateNoteRequestValidator : AbstractValidator<CreateNoteRequest>
{
    public CreateNoteRequestValidator()
    {
        RuleFor(x => x.Category).Must(c => c is nameof(InvoiceCategory.CreditNote) or nameof(InvoiceCategory.DebitNote))
            .WithMessage("Category must be CreditNote or DebitNote.");
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Lines).NotEmpty().Must(lines => lines.Count <= 20);
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.Description).NotEmpty().MaximumLength(300);
            line.RuleFor(l => l.TaxableAmount).GreaterThan(0).PrecisionScale(18, 2, true);
            line.RuleFor(l => l.GstRate).InclusiveBetween(0, 100).PrecisionScale(7, 4, true);
        });
    }
}

public sealed class InvoiceSequenceRequestValidator : AbstractValidator<InvoiceSequenceRequest>
{
    public InvoiceSequenceRequestValidator()
    {
        RuleFor(x => x.HotelId).NotEmpty();
        RuleFor(x => x.InvoiceCategory).IsEnumName(typeof(InvoiceCategory), caseSensitive: false);
        RuleFor(x => x.FinancialYear).NotEmpty().Matches(@"^\d{4}(-\d{2})?$");
        RuleFor(x => x.Prefix).NotEmpty().MaximumLength(20).Matches("^[A-Za-z0-9-]+$");
        RuleFor(x => x.NextNumber).InclusiveBetween(1, 999_999_999_999);
        RuleFor(x => x.PaddingLength).InclusiveBetween(1, 12);
        RuleFor(x => x.Separator).NotEmpty().MaximumLength(3).Matches("^[/-]+$").WithMessage("Use '/' or '-' as the separator.");
    }
}

public interface IInvoiceService
{
    Task<PagedResult<InvoiceSummaryResponse>> SearchAsync(InvoiceQuery query, CancellationToken cancellationToken);
    Task<InvoiceDetailResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<InvoiceDetailResponse> ApproveAsync(Guid id, CancellationToken cancellationToken);
    Task<InvoiceDetailResponse> CancelAsync(Guid id, CancelInvoiceRequest request, CancellationToken cancellationToken);
    Task<InvoiceDetailResponse> ReplaceAsync(Guid id, CancelInvoiceRequest request, CancellationToken cancellationToken);
    Task<InvoiceDetailResponse> RecordPaymentAsync(Guid id, RecordPaymentRequest request, CancellationToken cancellationToken);
    Task<InvoiceDetailResponse> CreateNoteAsync(Guid id, CreateNoteRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<InvoiceSequenceResponse>> ListSequencesAsync(Guid? hotelId, CancellationToken cancellationToken);
    Task<InvoiceSequenceResponse> SaveSequenceAsync(InvoiceSequenceRequest request, CancellationToken cancellationToken);
}

internal sealed class InvoiceService(
    IApplicationDbContext db,
    IBillingService billing,
    IInvoiceNumberAllocator numberAllocator,
    IAuditService auditService,
    ICurrentUser currentUser,
    IEnumerable<IInvoiceGeneratedHandler> generatedHandlers,
    IEnumerable<IInvoiceApprovedHandler> approvedHandlers,
    TimeProvider timeProvider) : IInvoiceService
{
    public Task<PagedResult<InvoiceSummaryResponse>> SearchAsync(InvoiceQuery query, CancellationToken cancellationToken)
    {
        var invoices = db.Invoices.AsNoTracking();
        if (query.HotelId is { } hotelId)
        {
            invoices = invoices.Where(i => i.HotelId == hotelId);
        }

        if (query.TenantId is { } tenantId)
        {
            invoices = invoices.Where(i => i.TenantId == tenantId);
        }

        if (query.RentalAgreementId is { } agreementId)
        {
            invoices = invoices.Where(i => i.RentalAgreementId == agreementId);
        }

        if (Enum.TryParse<InvoiceCategory>(query.InvoiceCategory, true, out var category))
        {
            invoices = invoices.Where(i => i.InvoiceCategory == category);
        }

        if (Enum.TryParse<InvoiceStatus>(query.InvoiceStatus, true, out var status))
        {
            invoices = invoices.Where(i => i.InvoiceStatus == status);
        }

        if (query.BillingYear is { } year)
        {
            invoices = invoices.Where(i => i.BillingYear == year);
        }

        if (query.BillingMonth is { } month)
        {
            invoices = invoices.Where(i => i.BillingMonth == month);
        }

        if (query.FromDate is { } from)
        {
            invoices = invoices.Where(i => i.InvoiceDate >= from);
        }

        if (query.ToDate is { } to)
        {
            invoices = invoices.Where(i => i.InvoiceDate <= to);
        }

        if (query.SchedulerExecutionId is { } executionId)
        {
            invoices = invoices.Where(i => i.SchedulerExecutionId == executionId);
        }

        if (query.OutstandingOnly == true)
        {
            invoices = invoices.Where(i => i.BalanceAmount > 0 && i.InvoiceStatus != InvoiceStatus.Cancelled && i.InvoiceStatus != InvoiceStatus.Replaced);
        }

        var projected = Summaries(invoices);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            projected = projected.Where(i => i.InvoiceNumber.ToLower().Contains(term) || i.TenantName.ToLower().Contains(term) ||
                                             (i.AgreementNumber != null && i.AgreementNumber.ToLower().Contains(term)));
        }

        IQueryable<InvoiceSummaryResponse> ordered = query.SortBy?.ToLowerInvariant() switch
        {
            "invoicenumber" => projected.OrderByKey(i => i.InvoiceNumber, query.Descending),
            "tenant" => projected.OrderByKey(i => i.TenantName, query.Descending),
            "total" => projected.OrderByKey(i => i.TotalAmount, query.Descending),
            "duedate" => projected.OrderByKey(i => i.DueDate, query.Descending),
            "balance" => projected.OrderByKey(i => i.BalanceAmount, query.Descending),
            _ => projected.OrderByKey(i => i.InvoiceDate, !query.Descending || string.IsNullOrEmpty(query.SortDirection))
                .ThenByDescending(i => i.InvoiceNumber),
        };

        return ordered.ToPagedResultAsync(query, cancellationToken);
    }

    public async Task<InvoiceDetailResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var invoice = await db.Invoices.AsNoTracking().Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == id, cancellationToken)
                      ?? throw new NotFoundException(nameof(Invoice), id);
        var summary = await Summaries(db.Invoices.AsNoTracking().Where(i => i.Id == id)).FirstAsync(cancellationToken);
        var payments = await db.InvoicePayments.AsNoTracking().Where(p => p.InvoiceId == id).OrderBy(p => p.PaymentDate)
            .Select(p => new InvoicePaymentResponse(p.Id, p.PaymentDate, p.Amount, p.PaymentMode.ToString(), p.Reference, p.Remarks, p.CreatedAt, p.CreatedBy))
            .ToListAsync(cancellationToken);
        var notes = await Summaries(db.Invoices.AsNoTracking().Where(i => i.OriginalInvoiceId == id)).ToListAsync(cancellationToken);

        return new InvoiceDetailResponse
        {
            Summary = summary,
            FinancialYear = invoice.FinancialYear,
            BillingPeriodStart = invoice.BillingPeriodStart,
            BillingPeriodEnd = invoice.BillingPeriodEnd,
            PlaceOfSupply = invoice.PlaceOfSupply,
            HotelGstNumber = invoice.HotelGstNumberSnapshot,
            HotelPanNumber = invoice.HotelPanNumberSnapshot,
            TenantGstNumber = invoice.TenantGstNumberSnapshot,
            TenantPanNumber = invoice.TenantPanNumberSnapshot,
            CgstAmount = invoice.CgstAmount,
            SgstAmount = invoice.SgstAmount,
            IgstAmount = invoice.IgstAmount,
            RoundingAdjustment = invoice.RoundingAdjustment,
            CreditsApplied = invoice.CreditsApplied,
            AmountInWords = invoice.AmountInWords,
            ApprovedBy = invoice.ApprovedBy,
            ApprovedAt = invoice.ApprovedAt,
            CancelledAt = invoice.CancelledAt,
            CancelledBy = invoice.CancelledBy,
            CancellationReason = invoice.CancellationReason,
            ReplacesInvoiceId = invoice.ReplacesInvoiceId,
            ReplacedByInvoiceId = invoice.ReplacedByInvoiceId,
            OriginalInvoiceId = invoice.OriginalInvoiceId,
            PdfChecksum = invoice.PdfChecksum,
            SnapshotJson = invoice.SnapshotJson,
            Lines = invoice.Lines.OrderBy(l => l.DisplayOrder).Select(l => new InvoiceLineResponse(l.Id, l.ChargeTypeId, l.Description, l.SacCode,
                l.Quantity, l.Unit, l.Rate, l.TaxableAmount, l.CgstRate, l.CgstAmount, l.SgstRate, l.SgstAmount, l.IgstRate, l.IgstAmount,
                l.TotalAmount, l.DisplayOrder)).ToList(),
            Payments = payments,
            RelatedNotes = notes,
        };
    }

    public async Task<InvoiceDetailResponse> ApproveAsync(Guid id, CancellationToken cancellationToken)
    {
        var invoice = await FindAsync(id, cancellationToken);
        if (invoice.InvoiceStatus is not (InvoiceStatus.Draft or InvoiceStatus.Generated))
        {
            throw new BusinessRuleException($"Only generated invoices can be approved; this invoice is {invoice.InvoiceStatus}.");
        }

        invoice.InvoiceStatus = InvoiceStatus.Approved;
        invoice.ApprovedAt = timeProvider.GetUtcNow();
        invoice.ApprovedBy = currentUser.UserName;
        auditService.Add(new AuditEvent(nameof(Invoice), id.ToString(), AuditActions.InvoiceApproval, NewValues: new { invoice.InvoiceNumber }));
        await db.SaveChangesAsync(cancellationToken);
        foreach (var handler in approvedHandlers)
        {
            await handler.OnApprovedAsync(id, cancellationToken);
        }

        return await GetAsync(id, cancellationToken);
    }

    public async Task<InvoiceDetailResponse> CancelAsync(Guid id, CancelInvoiceRequest request, CancellationToken cancellationToken)
    {
        var invoice = await FindAsync(id, cancellationToken);
        EnsureCanVoid(invoice);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        Void(invoice, InvoiceStatus.Cancelled, request.Reason);
        await ReleaseElectricityEntriesAsync(id, cancellationToken);
        await CancelQueuedEmailsAsync(id, cancellationToken);
        await ReverseNoteCreditAsync(invoice, cancellationToken);
        auditService.Add(new AuditEvent(nameof(Invoice), id.ToString(), AuditActions.InvoiceCancellation, Reason: request.Reason,
            NewValues: new { invoice.InvoiceNumber }));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<InvoiceDetailResponse> ReplaceAsync(Guid id, CancelInvoiceRequest request, CancellationToken cancellationToken)
    {
        var invoice = await FindAsync(id, cancellationToken);
        EnsureCanVoid(invoice);
        if (invoice.IsNote || invoice.RentalAgreementId is not { } agreementId)
        {
            throw new BusinessRuleException("Only agreement charge invoices can be regenerated. Use a credit or debit note instead.");
        }

        await ReleaseElectricityEntriesAsync(id, cancellationToken);
        await CancelQueuedEmailsAsync(id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();

        var newId = await billing.GenerateSingleAsync(agreementId, invoice.BillingUnitKey, invoice.BillingYear, invoice.BillingMonth, id, cancellationToken)
                    ?? throw new BusinessRuleException("The replacement invoice could not be generated.");

        var original = await FindAsync(id, cancellationToken);
        original.ReplacedByInvoiceId = newId;
        original.CancelledAt = timeProvider.GetUtcNow();
        original.CancelledBy = currentUser.UserName;
        original.CancellationReason = request.Reason.Trim();
        auditService.Add(new AuditEvent(nameof(Invoice), id.ToString(), AuditActions.InvoiceReplacement, Reason: request.Reason,
            NewValues: new { original.InvoiceNumber, ReplacedBy = newId }));
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(newId, cancellationToken);
    }

    public async Task<InvoiceDetailResponse> RecordPaymentAsync(Guid id, RecordPaymentRequest request, CancellationToken cancellationToken)
    {
        var invoice = await FindAsync(id, cancellationToken);
        if (invoice.IsVoid || invoice.InvoiceCategory == InvoiceCategory.CreditNote)
        {
            throw new BusinessRuleException("Payments cannot be recorded against cancelled or replaced invoices or credit notes.");
        }

        if (request.Amount > invoice.BalanceAmount)
        {
            throw new BusinessRuleException($"The payment exceeds the outstanding balance of {IndianCurrency.Format(invoice.BalanceAmount)}.");
        }

        db.InvoicePayments.Add(new InvoicePayment
        {
            InvoiceId = id,
            PaymentDate = request.PaymentDate,
            Amount = request.Amount,
            PaymentMode = Enum.Parse<PaymentMode>(request.PaymentMode, true),
            Reference = HotelMapping.Clean(request.Reference),
            Remarks = HotelMapping.Clean(request.Remarks),
        });
        invoice.AmountPaid += request.Amount;
        invoice.RecalculateBalance();
        auditService.Add(new AuditEvent(nameof(Invoice), id.ToString(), AuditActions.PaymentRecorded,
            NewValues: new { request.Amount, request.PaymentDate, request.PaymentMode, request.Reference }));
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<InvoiceDetailResponse> CreateNoteAsync(Guid id, CreateNoteRequest request, CancellationToken cancellationToken)
    {
        var original = await FindAsync(id, cancellationToken);
        if (original.IsVoid || original.IsNote)
        {
            throw new BusinessRuleException("Notes can only be issued against a live invoice.");
        }

        var category = Enum.Parse<InvoiceCategory>(request.Category);
        var snapshot = original.Snapshot;
        var today = HotelClock.Today(snapshot.Hotel.TimeZone, timeProvider);
        var hotel = await db.Hotels.AsNoTracking().FirstAsync(h => h.Id == original.HotelId, cancellationToken);
        var igst = original.TaxMode == TaxMode.InterState;

        var lines = request.Lines.Select((line, index) =>
        {
            var taxApplicable = original.TaxMode != TaxMode.NotApplicable && line.GstRate > 0;
            var rates = new TaxRates(line.GstRate / 2, line.GstRate / 2, line.GstRate);
            var amounts = TaxCalculator.Calculate(line.TaxableAmount, taxApplicable, igst, rates);
            return InvoiceLine.Create(line.Description.Trim(), null, 1, "Nos", amounts.TaxableAmount, amounts, index + 1);
        }).ToList();

        var creditable = original.TotalAmount - original.CreditsApplied;
        var noteTotal = Money.RoundToRupee(lines.Sum(l => l.TotalAmount)).RoundedTotal;
        if (category == InvoiceCategory.CreditNote && noteTotal > creditable)
        {
            throw new BusinessRuleException($"The credit note exceeds the amount still creditable on this invoice ({IndianCurrency.Format(creditable)}).");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var financialYear = BillingPeriod.FinancialYear(today, hotel.FinancialYearStartMonth);
        var number = await numberAllocator.AllocateAsync(original.HotelId, category, financialYear, cancellationToken);
        var note = new Invoice
        {
            HotelId = original.HotelId,
            TenantId = original.TenantId,
            RentalAgreementId = original.RentalAgreementId,
            InvoiceNumber = number,
            InvoiceCategory = category,
            BillingUnitKey = "NOTE",
            FinancialYear = financialYear,
            BillingYear = original.BillingYear,
            BillingMonth = original.BillingMonth,
            BillingPeriodStart = original.BillingPeriodStart,
            BillingPeriodEnd = original.BillingPeriodEnd,
            InvoiceDate = today,
            DueDate = category == InvoiceCategory.CreditNote ? today : today.AddDays(original.DueDate.DayNumber - original.InvoiceDate.DayNumber),
            Currency = original.Currency,
            PlaceOfSupply = original.PlaceOfSupply,
            TenantGstNumberSnapshot = original.TenantGstNumberSnapshot,
            TenantPanNumberSnapshot = original.TenantPanNumberSnapshot,
            HotelGstNumberSnapshot = original.HotelGstNumberSnapshot,
            HotelPanNumberSnapshot = original.HotelPanNumberSnapshot,
            TaxMode = original.TaxMode,
            AmountInWords = string.Empty,
            OriginalInvoiceId = original.Id,
            CancellationReason = null,
            SnapshotJson = original.SnapshotJson,
            InvoiceStatus = InvoiceStatus.Generated,
            Lines = lines,
        };
        note.ApplyTotals();
        db.Invoices.Add(note);

        if (category == InvoiceCategory.CreditNote)
        {
            original.CreditsApplied += note.TotalAmount;
            original.RecalculateBalance();
        }

        auditService.Add(new AuditEvent(nameof(Invoice), note.Id.ToString(), AuditActions.InvoiceGeneration, Reason: request.Reason,
            NewValues: new { note.InvoiceNumber, note.InvoiceCategory, OriginalInvoice = original.InvoiceNumber, note.TotalAmount }));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();

        foreach (var handler in generatedHandlers.OrderBy(h => h.Order))
        {
            await handler.OnGeneratedAsync(note.Id, cancellationToken);
            db.ChangeTracker.Clear();
        }

        return await GetAsync(note.Id, cancellationToken);
    }

    public async Task<IReadOnlyList<InvoiceSequenceResponse>> ListSequencesAsync(Guid? hotelId, CancellationToken cancellationToken)
    {
        var sequences = await (from s in db.InvoiceSequences.AsNoTracking()
                               join h in db.Hotels.AsNoTracking() on s.HotelId equals h.Id
                               where hotelId == null || s.HotelId == hotelId
                               orderby h.DisplayName, s.FinancialYear descending, s.InvoiceCategory
                               select new { Sequence = s, HotelName = h.DisplayName })
            .ToListAsync(cancellationToken);
        return sequences.Select(x => ToResponse(x.Sequence, x.HotelName)).ToList();
    }

    public async Task<InvoiceSequenceResponse> SaveSequenceAsync(InvoiceSequenceRequest request, CancellationToken cancellationToken)
    {
        var hotel = await db.Hotels.AsNoTracking().FirstOrDefaultAsync(h => h.Id == request.HotelId, cancellationToken)
                    ?? throw new NotFoundException("Hotel", request.HotelId);
        var category = Enum.Parse<InvoiceCategory>(request.InvoiceCategory, true);
        var sequence = await db.InvoiceSequences.FirstOrDefaultAsync(
            s => s.HotelId == request.HotelId && s.InvoiceCategory == category && s.FinancialYear == request.FinancialYear, cancellationToken);
        if (sequence is null)
        {
            sequence = new InvoiceSequence
            {
                HotelId = request.HotelId,
                InvoiceCategory = category,
                FinancialYear = request.FinancialYear,
                Prefix = request.Prefix.Trim().ToUpperInvariant(),
            };
            db.InvoiceSequences.Add(sequence);
        }
        else
        {
            db.Entry(sequence).Property(s => s.RowVersion).OriginalValue = request.RowVersion;
            var formatChanged = sequence.Prefix != request.Prefix.Trim().ToUpperInvariant() || sequence.PaddingLength != request.PaddingLength ||
                                sequence.Separator != request.Separator;
            if (request.NextNumber < sequence.NextNumber)
            {
                throw new BusinessRuleException($"The next number cannot go back below {sequence.NextNumber}; invoice numbers are never reused.");
            }

            if (formatChanged && sequence.NextNumber > 1)
            {
                throw new BusinessRuleException("The number format cannot change after invoices have been numbered in this financial year.");
            }
        }

        sequence.Prefix = request.Prefix.Trim().ToUpperInvariant();
        sequence.NextNumber = request.NextNumber;
        sequence.PaddingLength = request.PaddingLength;
        sequence.Separator = request.Separator;
        auditService.Add(new AuditEvent(nameof(InvoiceSequence), sequence.Id.ToString(), AuditActions.ConfigurationChange,
            NewValues: new { sequence.Prefix, sequence.NextNumber, sequence.PaddingLength, sequence.Separator, request.FinancialYear, Category = category }));
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(sequence, hotel.DisplayName);
    }

    private static InvoiceSequenceResponse ToResponse(InvoiceSequence s, string hotelName) =>
        new(s.Id, s.HotelId, hotelName, s.InvoiceCategory.ToString(), s.Prefix, s.FinancialYear, s.NextNumber, s.PaddingLength, s.Separator, s.IsActive,
            InvoiceSequence.Format(s.Prefix, s.Separator, s.FinancialYear, s.NextNumber, s.PaddingLength), s.RowVersion);

    private void EnsureCanVoid(Invoice invoice)
    {
        if (invoice.IsVoid)
        {
            throw new BusinessRuleException($"The invoice is already {invoice.InvoiceStatus}.");
        }

        if (invoice.AmountPaid > 0)
        {
            throw new BusinessRuleException("Invoices with recorded payments cannot be cancelled. Issue a credit note instead.");
        }

        if (!invoice.IsNote && invoice.CreditsApplied > 0)
        {
            throw new BusinessRuleException("Cancel the credit notes issued against this invoice first.");
        }
    }

    private void Void(Invoice invoice, InvoiceStatus status, string reason)
    {
        invoice.InvoiceStatus = status;
        invoice.CancelledAt = timeProvider.GetUtcNow();
        invoice.CancelledBy = currentUser.UserName;
        invoice.CancellationReason = reason.Trim();
        invoice.BalanceAmount = 0;
    }

    private Task CancelQueuedEmailsAsync(Guid invoiceId, CancellationToken cancellationToken) =>
        db.EmailOutbox
            .Where(o => o.InvoiceId == invoiceId &&
                        (o.Status == Domain.Email.EmailOutboxStatus.Pending || o.Status == Domain.Email.EmailOutboxStatus.Failed))
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, Domain.Email.EmailOutboxStatus.Cancelled)
                .SetProperty(o => o.SanitizedLastError, "Cancelled because the invoice was cancelled or replaced."), cancellationToken);

    private async Task ReleaseElectricityEntriesAsync(Guid invoiceId, CancellationToken cancellationToken)
    {
        foreach (var entry in await db.ElectricityEntries.Where(e => e.InvoiceId == invoiceId).ToListAsync(cancellationToken))
        {
            entry.EntryStatus = ElectricityEntryStatus.Approved;
            entry.InvoiceId = null;
        }
    }

    private async Task ReverseNoteCreditAsync(Invoice note, CancellationToken cancellationToken)
    {
        if (note.InvoiceCategory != InvoiceCategory.CreditNote || note.OriginalInvoiceId is not { } originalId)
        {
            return;
        }

        var original = await db.Invoices.FirstAsync(i => i.Id == originalId, cancellationToken);
        original.CreditsApplied -= note.TotalAmount;
        if (original.InvoiceStatus is InvoiceStatus.Paid or InvoiceStatus.PartiallyPaid && original.AmountPaid + original.CreditsApplied == 0)
        {
            original.InvoiceStatus = original.SentAt is null ? InvoiceStatus.Generated : InvoiceStatus.Sent;
        }

        original.RecalculateBalance();
        if (original.InvoiceStatus == InvoiceStatus.Paid && original.BalanceAmount > 0)
        {
            original.InvoiceStatus = original.AmountPaid + original.CreditsApplied > 0 ? InvoiceStatus.PartiallyPaid : InvoiceStatus.Sent;
        }
    }

    private async Task<Invoice> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Invoices.FirstOrDefaultAsync(i => i.Id == id, cancellationToken) ?? throw new NotFoundException(nameof(Invoice), id);

    private IQueryable<InvoiceSummaryResponse> Summaries(IQueryable<Invoice> invoices) =>
        from i in invoices
        join h in db.Hotels.IgnoreQueryFilters() on i.HotelId equals h.Id
        join t in db.Tenants.IgnoreQueryFilters() on i.TenantId equals t.Id
        join a in db.RentalAgreements.IgnoreQueryFilters() on i.RentalAgreementId equals a.Id into agreements
        from a in agreements.DefaultIfEmpty()
        select new InvoiceSummaryResponse
        {
            Id = i.Id,
            InvoiceNumber = i.InvoiceNumber,
            InvoiceCategory = i.InvoiceCategory.ToString(),
            HotelId = i.HotelId,
            HotelName = h.DisplayName,
            TenantId = i.TenantId,
            TenantName = t.DisplayName,
            RentalAgreementId = i.RentalAgreementId,
            AgreementNumber = a == null ? null : a.AgreementNumber,
            BillingYear = i.BillingYear,
            BillingMonth = i.BillingMonth,
            InvoiceDate = i.InvoiceDate,
            DueDate = i.DueDate,
            TaxMode = i.TaxMode.ToString(),
            TaxableAmount = i.TaxableAmount,
            TaxAmount = i.CgstAmount + i.SgstAmount + i.IgstAmount,
            TotalAmount = i.TotalAmount,
            AmountPaid = i.AmountPaid,
            BalanceAmount = i.BalanceAmount,
            InvoiceStatus = i.InvoiceStatus.ToString(),
            HasPdf = i.PdfFilePath != null,
            SentAt = i.SentAt,
            SchedulerExecutionId = i.SchedulerExecutionId,
            CreatedAt = i.CreatedAt,
        };
}

/// <summary>Runs after an invoice is approved (e.g. queue the email when approval is required).</summary>
public interface IInvoiceApprovedHandler
{
    Task OnApprovedAsync(Guid invoiceId, CancellationToken cancellationToken);
}
