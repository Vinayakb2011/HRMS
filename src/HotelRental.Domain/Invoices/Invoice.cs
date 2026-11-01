using System.Text.Json;
using HotelRental.Domain.Billing;
using HotelRental.Domain.Common;

namespace HotelRental.Domain.Invoices;

public enum InvoiceStatus
{
    Draft,
    Generated,
    Approved,
    QueuedForEmail,
    Sent,
    PartiallyPaid,
    Paid,
    Overdue,
    EmailFailed,
    Cancelled,
    Replaced,
}

public enum PaymentMode
{
    BankTransfer,
    Upi,
    Cheque,
    Cash,
    TdsDeduction,
    Other,
}

public sealed class Invoice : AuditableEntity
{
    public const string ConsolidatedUnitKey = "CONSOLIDATED";

    public Guid HotelId { get; set; }
    public Guid TenantId { get; set; }
    public Guid? RentalAgreementId { get; set; }
    public required string InvoiceNumber { get; set; }
    public InvoiceCategory InvoiceCategory { get; set; }
    public Guid? ChargeTypeId { get; set; }

    /// <summary>Business key part used by the duplicate-prevention index (charge type code or CONSOLIDATED).</summary>
    public required string BillingUnitKey { get; set; }

    public required string FinancialYear { get; set; }
    public int BillingYear { get; set; }
    public int BillingMonth { get; set; }
    public DateOnly BillingPeriodStart { get; set; }
    public DateOnly BillingPeriodEnd { get; set; }
    public DateOnly InvoiceDate { get; set; }
    public DateOnly DueDate { get; set; }
    public string Currency { get; set; } = "INR";
    public required string PlaceOfSupply { get; set; }
    public string? TenantGstNumberSnapshot { get; set; }
    public string? TenantPanNumberSnapshot { get; set; }
    public required string HotelGstNumberSnapshot { get; set; }
    public required string HotelPanNumberSnapshot { get; set; }
    public TaxMode TaxMode { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal CgstAmount { get; set; }
    public decimal SgstAmount { get; set; }
    public decimal IgstAmount { get; set; }
    public decimal RoundingAdjustment { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal CreditsApplied { get; set; }
    public decimal BalanceAmount { get; set; }
    public required string AmountInWords { get; set; }
    public InvoiceStatus InvoiceStatus { get; set; } = InvoiceStatus.Generated;
    public string? PdfFilePath { get; set; }
    public string? PdfChecksum { get; set; }
    public DateTimeOffset? PdfGeneratedAt { get; set; }
    public Guid? SchedulerExecutionId { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancelledBy { get; set; }
    public string? CancellationReason { get; set; }
    public Guid? ReplacesInvoiceId { get; set; }
    public Guid? ReplacedByInvoiceId { get; set; }

    /// <summary>For credit and debit notes: the invoice being adjusted.</summary>
    public Guid? OriginalInvoiceId { get; set; }

    /// <summary>Immutable copy of hotel, tenant, agreement, bank, tax and payment-term data at issue time.</summary>
    [SensitiveData]
    public required string SnapshotJson { get; set; }

    public List<InvoiceLine> Lines { get; set; } = [];

    public bool IsNote => InvoiceCategory is InvoiceCategory.CreditNote or InvoiceCategory.DebitNote;

    public bool IsVoid => InvoiceStatus is InvoiceStatus.Cancelled or InvoiceStatus.Replaced;

    public InvoiceSnapshot Snapshot => InvoiceSnapshot.Deserialize(SnapshotJson);

    public void ApplyTotals()
    {
        TaxableAmount = Lines.Sum(l => l.TaxableAmount);
        CgstAmount = Lines.Sum(l => l.CgstAmount);
        SgstAmount = Lines.Sum(l => l.SgstAmount);
        IgstAmount = Lines.Sum(l => l.IgstAmount);
        var (total, adjustment) = Money.RoundToRupee(TaxableAmount + CgstAmount + SgstAmount + IgstAmount);
        TotalAmount = total;
        RoundingAdjustment = adjustment;
        AmountInWords = IndianCurrency.ToWords(total);
        RecalculateBalance();
    }

    public void RecalculateBalance()
    {
        BalanceAmount = IsNote && InvoiceCategory == InvoiceCategory.CreditNote ? 0 : Math.Max(0, TotalAmount - AmountPaid - CreditsApplied);
        if (IsVoid || InvoiceCategory == InvoiceCategory.CreditNote)
        {
            return;
        }

        if (BalanceAmount == 0 && TotalAmount > 0)
        {
            InvoiceStatus = InvoiceStatus.Paid;
        }
        else if (AmountPaid + CreditsApplied > 0 && InvoiceStatus is not (InvoiceStatus.Overdue))
        {
            InvoiceStatus = InvoiceStatus.PartiallyPaid;
        }
    }
}

public sealed class InvoiceLine : Entity
{
    public Guid InvoiceId { get; set; }
    public Guid? ChargeTypeId { get; set; }
    public required string Description { get; set; }
    public string? SacCode { get; set; }
    public decimal Quantity { get; set; }
    public required string Unit { get; set; }
    public decimal Rate { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal CgstRate { get; set; }
    public decimal CgstAmount { get; set; }
    public decimal SgstRate { get; set; }
    public decimal SgstAmount { get; set; }
    public decimal IgstRate { get; set; }
    public decimal IgstAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public int DisplayOrder { get; set; }
    public Guid? ElectricityEntryId { get; set; }

    public static InvoiceLine Create(string description, string? sacCode, decimal quantity, string unit, decimal rate,
        LineAmounts amounts, int displayOrder, Guid? chargeTypeId = null, Guid? electricityEntryId = null) => new()
    {
        Description = description,
        SacCode = sacCode,
        Quantity = quantity,
        Unit = unit,
        Rate = rate,
        TaxableAmount = amounts.TaxableAmount,
        CgstRate = amounts.CgstRate,
        CgstAmount = amounts.CgstAmount,
        SgstRate = amounts.SgstRate,
        SgstAmount = amounts.SgstAmount,
        IgstRate = amounts.IgstRate,
        IgstAmount = amounts.IgstAmount,
        TotalAmount = amounts.TotalAmount,
        DisplayOrder = displayOrder,
        ChargeTypeId = chargeTypeId,
        ElectricityEntryId = electricityEntryId,
    };
}

public sealed class InvoicePayment : AuditableEntity
{
    public Guid InvoiceId { get; set; }
    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public PaymentMode PaymentMode { get; set; }
    public string? Reference { get; set; }
    public string? Remarks { get; set; }
}

public sealed class InvoiceSequence : AuditableEntity
{
    public Guid HotelId { get; set; }
    public InvoiceCategory InvoiceCategory { get; set; }
    public required string Prefix { get; set; }
    public required string FinancialYear { get; set; }
    public long NextNumber { get; set; } = 1;
    public int PaddingLength { get; set; } = 6;
    public string Separator { get; set; } = "/";
    public bool IsActive { get; set; } = true;

    public static string Format(string prefix, string separator, string financialYear, long number, int padding) =>
        $"{prefix}{separator}{financialYear}{separator}{number.ToString().PadLeft(padding, '0')}";

    public static string DefaultPrefix(InvoiceCategory category) => category switch
    {
        InvoiceCategory.MonthlyRental => "RENT",
        InvoiceCategory.MaintenanceCharges => "MAINT",
        InvoiceCategory.WaterCharges => "WATER",
        InvoiceCategory.TowerRental => "TOWER",
        InvoiceCategory.ElectricityCharges => "ELEC",
        InvoiceCategory.Consolidated => "INV",
        InvoiceCategory.CreditNote => "CN",
        InvoiceCategory.DebitNote => "DN",
        _ => "OTH",
    };
}

public sealed record AddressSnapshot(
    string Line1, string? Line2, string? Landmark, string City, string? District, string State, string StateCode, string Country, string PostalCode);

public sealed record HotelSnapshot(
    Guid Id, string Code, string LegalName, string DisplayName, AddressSnapshot Address, string Phone, string? AlternatePhone,
    string Email, string? Website, string GstNumber, string PanNumber, string? CinNumber, string? LogoPath, string AuthorizedSignatoryName,
    string? SignatureImagePath, bool IsUpiEnabled, string? InvoiceTerms, string? PaymentInstructions, string TimeZone);

public sealed record TenantSnapshot(
    Guid Id, string Code, string TenantType, string LegalName, string DisplayName, string? ContactPersonName, AddressSnapshot Address,
    string Phone, string Email, string? CcEmailAddresses, string? GstNumber, string? PanNumber, string TaxRegistrationStatus, bool IsIgstApplicable);

public sealed record AgreementSnapshot(
    Guid Id, string AgreementNumber, string RentalLocationName, string ShopOrUnitNumber, string? Floor, decimal AreaInSquareFeet, int? PaymentDueDay);

public sealed record BankSnapshot(
    string AccountDisplayName, string AccountHolderName, string BankName, string? BranchName, string AccountNumber, string IfscCode,
    string AccountType, string? UpiId, string? PaymentPayeeName, bool IncludeBankDetailsOnInvoice, bool IncludeUpiQrCodeOnInvoice);

public sealed record InvoiceSnapshot(
    HotelSnapshot Hotel, TenantSnapshot Tenant, AgreementSnapshot? Agreement, BankSnapshot? Bank, int PaymentDueDay, string? PaymentTerms)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public string Serialize() => JsonSerializer.Serialize(this, Options);

    public static InvoiceSnapshot Deserialize(string json) =>
        JsonSerializer.Deserialize<InvoiceSnapshot>(json, Options) ?? throw new InvalidOperationException("Invoice snapshot is missing.");
}
