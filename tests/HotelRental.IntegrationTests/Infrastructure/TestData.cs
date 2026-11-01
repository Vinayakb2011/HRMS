using HotelRental.Contracts.Hotels;
using HotelRental.Contracts.Tenants;

namespace HotelRental.IntegrationTests.Infrastructure;

public static class TestData
{
    public static readonly byte[] PngBytes =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D, 0x49, 0x48, 0x44, 0x52, 0, 0, 0, 1, 0, 0, 0, 1];

    public static HotelRequest Hotel(string? code = null) => new()
    {
        HotelCode = code ?? $"H{Guid.NewGuid():N}"[..12],
        LegalName = "Grand Palace Hotels Private Limited",
        DisplayName = "Grand Palace",
        AddressLine1 = "12 MG Road",
        City = "Pune",
        District = "Pune",
        State = "Maharashtra",
        StateCode = "27",
        PostalCode = "411001",
        PhoneNumber = "+91 20 1234 5678",
        EmailAddress = "accounts@grandpalace.example",
        GstNumber = "27AAPFU0939F1ZV",
        PanNumber = "AAPFU0939F",
        AuthorizedSignatoryName = "R. Sharma",
        InvoiceTerms = "Payment due within 10 days.",
    };

    public static BankAccountRequest BankAccount(bool isDefault = false, string name = "Main account") => new()
    {
        AccountDisplayName = name,
        AccountHolderName = "Grand Palace Hotels Private Limited",
        BankName = "State Bank of India",
        BranchName = "MG Road",
        AccountNumber = "123456789012",
        IfscCode = "SBIN0001234",
        AccountType = "Current",
        UpiId = "grandpalace@sbi",
        PaymentPayeeName = "Grand Palace",
        IsDefaultForInvoice = isDefault,
        IncludeUpiQrCodeOnInvoice = true,
        EffectiveFrom = new DateOnly(2026, 4, 1),
    };

    public static TenantRequest Tenant(string stateCode = "27", bool igst = false) => new()
    {
        TenantCode = $"T{Guid.NewGuid():N}"[..12],
        TenantType = "Company",
        LegalName = "Sunrise Retail Private Limited",
        DisplayName = "Sunrise Retail",
        ContactPersonName = "Anita Desai",
        BillingAddressLine1 = "Shop 4, Grand Palace Arcade",
        City = stateCode == "27" ? "Pune" : "Bengaluru",
        State = stateCode == "27" ? "Maharashtra" : "Karnataka",
        StateCode = stateCode,
        PostalCode = stateCode == "27" ? "411001" : "560001",
        PrimaryPhone = "+91 98765 43210",
        PrimaryEmail = "billing@sunrise.example",
        CcEmailAddresses = "accounts@sunrise.example; owner@sunrise.example",
        GstNumber = stateCode == "27" ? "27AAPFU0939F1ZV" : "29AAGCB7383J1Z4",
        PanNumber = stateCode == "27" ? "AAPFU0939F" : "AAGCB7383J",
        TaxRegistrationStatus = "Registered",
        IsIgstApplicable = igst,
    };

    public static RentalAgreementRequest Agreement(Guid hotelId, Guid tenantId, string unit = "G-04") => new()
    {
        HotelId = hotelId,
        TenantId = tenantId,
        AgreementNumber = $"AG-{Guid.NewGuid():N}"[..14],
        RentalLocationName = "Ground floor arcade",
        ShopOrUnitNumber = unit,
        Floor = "Ground",
        UsageDescription = "Retail store",
        AreaInSquareFeet = 450,
        AgreementStartDate = new DateOnly(2024, 4, 1),
        AgreementEndDate = new DateOnly(2027, 3, 31),
        BillingStartDate = new DateOnly(2026, 11, 1),
        LockInPeriodMonths = 12,
        NoticePeriodMonths = 3,
        SecurityDepositAmount = 300000,
        MonthlyRentAmount = 75000,
        PaymentDueDay = 10,
    };
}
