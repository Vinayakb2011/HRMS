namespace HotelRental.Contracts.Electricity;

public sealed record ElectricityEntryRequest
{
    public Guid RentalAgreementId { get; init; }
    public Guid ChargeTypeId { get; init; }
    public int BillingYear { get; init; }
    public int BillingMonth { get; init; }
    public decimal? PreviousMeterReading { get; init; }
    public decimal? CurrentMeterReading { get; init; }
    public decimal? UnitsConsumed { get; init; }
    public decimal? RatePerUnit { get; init; }
    public decimal? FixedCharge { get; init; }
    public decimal? ManualTaxableAmount { get; init; }
    public string? SourceBillNumber { get; init; }
    public DateOnly? SourceBillDate { get; init; }
    public string? Remarks { get; init; }
}

public sealed record BulkElectricityEntryRequest(IReadOnlyList<ElectricityEntryRequest> Entries);

public sealed record ElectricitySkipRequest
{
    public Guid RentalAgreementId { get; init; }
    public Guid ChargeTypeId { get; init; }
    public int BillingYear { get; init; }
    public int BillingMonth { get; init; }
    public string Reason { get; init; } = string.Empty;
}

public sealed record ApproveElectricityRequest(IReadOnlyList<Guid> EntryIds);

public sealed record ElectricityEntryResponse
{
    public Guid Id { get; init; }
    public Guid HotelId { get; init; }
    public Guid TenantId { get; init; }
    public string TenantName { get; init; } = string.Empty;
    public Guid RentalAgreementId { get; init; }
    public string AgreementNumber { get; init; } = string.Empty;
    public string ShopOrUnitNumber { get; init; } = string.Empty;
    public Guid ChargeTypeId { get; init; }
    public string ChargeTypeName { get; init; } = string.Empty;
    public int BillingYear { get; init; }
    public int BillingMonth { get; init; }
    public decimal? PreviousMeterReading { get; init; }
    public decimal? CurrentMeterReading { get; init; }
    public decimal? UnitsConsumed { get; init; }
    public decimal? RatePerUnit { get; init; }
    public decimal? FixedCharge { get; init; }
    public decimal ManualTaxableAmount { get; init; }
    public string? SourceBillNumber { get; init; }
    public DateOnly? SourceBillDate { get; init; }
    public bool HasSourceDocument { get; init; }
    public string EntryStatus { get; init; } = string.Empty;
    public string? Remarks { get; init; }
    public string? SkipReason { get; init; }
    public DateTimeOffset? EnteredAt { get; init; }
    public string? EnteredBy { get; init; }
    public DateTimeOffset? ApprovedAt { get; init; }
    public string? ApprovedBy { get; init; }
    public Guid? InvoiceId { get; init; }
}

public sealed record ElectricityWorkspaceRow
{
    public Guid HotelId { get; init; }
    public Guid TenantId { get; init; }
    public string TenantName { get; init; } = string.Empty;
    public Guid RentalAgreementId { get; init; }
    public string AgreementNumber { get; init; } = string.Empty;
    public string ShopOrUnitNumber { get; init; } = string.Empty;
    public Guid ChargeTypeId { get; init; }
    public string ChargeTypeName { get; init; } = string.Empty;

    /// <summary>"Pending" when no entry exists yet.</summary>
    public string Status { get; init; } = "Pending";

    public string? ConfigurationIssue { get; init; }
    public decimal? LastMonthReading { get; init; }
    public ElectricityEntryResponse? Entry { get; init; }
}

public sealed record ElectricitySummary(int Required, int Completed, int Pending, int Entered, int Approved, int Skipped, int Invalid);

public sealed record ElectricityWorkspaceResponse(int BillingYear, int BillingMonth, ElectricitySummary Summary, IReadOnlyList<ElectricityWorkspaceRow> Rows);
