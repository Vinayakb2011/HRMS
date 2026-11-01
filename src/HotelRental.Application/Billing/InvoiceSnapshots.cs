using HotelRental.Domain.Hotels;
using HotelRental.Domain.Invoices;
using HotelRental.Domain.Tenants;

namespace HotelRental.Application.Billing;

internal static class InvoiceSnapshots
{
    public static InvoiceSnapshot Create(Hotel hotel, Tenant tenant, RentalAgreement? agreement, HotelBankAccount? bank, int paymentDueDay) =>
        new(
            new HotelSnapshot(
                hotel.Id, hotel.HotelCode, hotel.LegalName, hotel.DisplayName,
                new AddressSnapshot(hotel.AddressLine1, hotel.AddressLine2, hotel.Landmark, hotel.City, hotel.District, hotel.State,
                    hotel.StateCode, hotel.Country, hotel.PostalCode),
                hotel.PhoneNumber, hotel.AlternatePhoneNumber, hotel.EmailAddress, hotel.Website, hotel.GstNumber, hotel.PanNumber,
                hotel.CinNumber, hotel.LogoPath, hotel.AuthorizedSignatoryName, hotel.SignatureImagePath, hotel.IsUpiEnabled,
                hotel.InvoiceTerms, hotel.PaymentInstructions, hotel.DefaultTimeZone),
            new TenantSnapshot(
                tenant.Id, tenant.TenantCode, tenant.TenantType.ToString(), tenant.LegalName, tenant.DisplayName, tenant.ContactPersonName,
                new AddressSnapshot(tenant.BillingAddressLine1, tenant.BillingAddressLine2, null, tenant.City, null, tenant.State,
                    tenant.StateCode, tenant.Country, tenant.PostalCode),
                tenant.PrimaryPhone, tenant.PrimaryEmail, tenant.CcEmailAddresses, tenant.GstNumber, tenant.PanNumber,
                tenant.TaxRegistrationStatus.ToString(), tenant.IsIgstApplicable),
            agreement is null
                ? null
                : new AgreementSnapshot(agreement.Id, agreement.AgreementNumber, agreement.RentalLocationName, agreement.ShopOrUnitNumber,
                    agreement.Floor, agreement.AreaInSquareFeet, agreement.PaymentDueDay),
            bank is null
                ? null
                : new BankSnapshot(bank.AccountDisplayName, bank.AccountHolderName, bank.BankName, bank.BranchName, bank.AccountNumber,
                    bank.IfscCode, bank.AccountType.ToString(), bank.UpiId, bank.PaymentPayeeName, bank.IncludeBankDetailsOnInvoice,
                    bank.IncludeUpiQrCodeOnInvoice),
            paymentDueDay,
            $"Payment is due by day {paymentDueDay} of the billing month.");
}
