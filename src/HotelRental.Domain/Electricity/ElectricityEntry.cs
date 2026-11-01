using HotelRental.Domain.Billing;
using HotelRental.Domain.Common;

namespace HotelRental.Domain.Electricity;

public enum ElectricityEntryStatus
{
    Pending,
    Entered,
    Approved,
    IncludedInInvoice,
    Skipped,
    Cancelled,
}

public sealed class ElectricityEntry : AuditableEntity
{
    public Guid HotelId { get; set; }
    public Guid TenantId { get; set; }
    public Guid RentalAgreementId { get; set; }
    public Guid ChargeTypeId { get; set; }
    public int BillingYear { get; set; }
    public int BillingMonth { get; set; }
    public decimal? PreviousMeterReading { get; set; }
    public decimal? CurrentMeterReading { get; set; }
    public decimal? UnitsConsumed { get; set; }
    public decimal? RatePerUnit { get; set; }
    public decimal? FixedCharge { get; set; }
    public decimal ManualTaxableAmount { get; set; }
    public string? SourceBillNumber { get; set; }
    public DateOnly? SourceBillDate { get; set; }
    public string? SourceDocumentPath { get; set; }
    public ElectricityEntryStatus EntryStatus { get; set; } = ElectricityEntryStatus.Pending;
    public string? Remarks { get; set; }
    public string? SkipReason { get; set; }
    public DateTimeOffset? EnteredAt { get; set; }
    public string? EnteredBy { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public string? ApprovedBy { get; set; }
    public Guid? InvoiceId { get; set; }

    public bool IsLocked => EntryStatus is ElectricityEntryStatus.IncludedInInvoice or ElectricityEntryStatus.Cancelled;

    /// <summary>
    /// Sets the taxable amount from meter readings when a rate is supplied, otherwise from the manual amount.
    /// The system never invents an amount: one of the two must be provided.
    /// </summary>
    public void ApplyAmounts(decimal? previousReading, decimal? currentReading, decimal? unitsConsumed, decimal? ratePerUnit,
        decimal? fixedCharge, decimal? manualTaxableAmount)
    {
        PreviousMeterReading = previousReading;
        CurrentMeterReading = currentReading;
        RatePerUnit = ratePerUnit;
        FixedCharge = fixedCharge;

        if (previousReading is { } previous && currentReading is { } current)
        {
            if (current < previous)
            {
                throw new BusinessRuleException("The current meter reading cannot be lower than the previous reading.");
            }

            unitsConsumed = current - previous;
        }

        UnitsConsumed = unitsConsumed;
        if (ratePerUnit is { } rate)
        {
            if (unitsConsumed is not { } units)
            {
                throw new BusinessRuleException("Enter units consumed or both meter readings to calculate the amount from the rate.");
            }

            ManualTaxableAmount = Money.Round(units * rate + (fixedCharge ?? 0m));
            return;
        }

        ManualTaxableAmount = manualTaxableAmount is { } manual
            ? Money.Round(manual)
            : throw new BusinessRuleException("Enter either a taxable amount or the units and rate per unit.");
    }
}
