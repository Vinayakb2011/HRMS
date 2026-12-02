using FluentValidation;
using HotelRental.Application.Abstractions;
using HotelRental.Application.Auditing;
using HotelRental.Application.Billing;
using HotelRental.Application.Invoices;
using HotelRental.Application.Scheduling;
using HotelRental.Application.Charges;
using HotelRental.Application.Email;
using HotelRental.Application.Electricity;
using HotelRental.Application.Settings;
using HotelRental.Application.Hotels;
using HotelRental.Application.Reports;
using HotelRental.Application.Tenants;
using Microsoft.Extensions.DependencyInjection;

namespace HotelRental.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IAuditLogQueryService, AuditLogQueryService>();
        services.AddScoped<IHotelService, HotelService>();
        services.AddScoped<IBankAccountService, BankAccountService>();
        services.AddScoped<ITenantService, TenantService>();
        services.AddScoped<IRentalAgreementService, RentalAgreementService>();
        services.AddScoped<IOpeningBalanceService, OpeningBalanceService>();
        services.AddScoped<IChargeTypeService, ChargeTypeService>();
        services.AddScoped<ChargeConfigurationService>();
        services.AddScoped<IChargeConfigurationService>(sp => sp.GetRequiredService<ChargeConfigurationService>());
        services.AddScoped<IAgreementRenewalHandler>(sp => sp.GetRequiredService<ChargeConfigurationService>());
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<IElectricityService, ElectricityService>();
        services.AddScoped<BillingPlanner>();
        services.AddScoped<IBillingService, BillingService>();
        services.AddScoped<IExecutionQueryService, ExecutionQueryService>();
        services.AddScoped<IInvoiceService, InvoiceService>();
        services.AddScoped<InvoicePdfService>();
        services.AddScoped<IInvoicePdfService>(sp => sp.GetRequiredService<InvoicePdfService>());
        services.AddScoped<IInvoiceGeneratedHandler>(sp => sp.GetRequiredService<InvoicePdfService>());
        services.AddSingleton<SchedulerEngine>();
        services.AddScoped<ISchedulerService, SchedulerService>();
        services.AddScoped<IScheduledJob, MonthlyInvoiceGenerationJob>();
        services.AddScoped<IScheduledJob, SchedulerRecoveryJob>();
        services.AddScoped<IScheduledJob, OverdueStatusUpdateJob>();
        services.AddScoped<IScheduledJob, ElectricityEntryReminderJob>();
        services.AddScoped<IScheduledJob, TemporaryFileCleanupJob>();
        services.AddScoped<InvoiceEmailComposer>();
        services.AddScoped<InvoiceEmailQueue>();
        services.AddScoped<IInvoiceGeneratedHandler>(sp => sp.GetRequiredService<InvoiceEmailQueue>());
        services.AddScoped<IInvoiceApprovedHandler>(sp => sp.GetRequiredService<InvoiceEmailQueue>());
        services.AddScoped<IEmailDispatcher, EmailDispatcher>();
        services.AddScoped<IAdminNotifier, OutboxAdminNotifier>();
        services.AddScoped<IEmailOutboxService, EmailOutboxService>();
        services.AddScoped<IEmailTemplateService, EmailTemplateService>();
        services.AddScoped<IEmailSettingsService, EmailSettingsService>();
        services.AddScoped<IScheduledJob, InvoiceEmailDispatchJob>();
        services.AddScoped<IScheduledJob, FailedEmailRetryJob>();
        services.AddScoped<ReportLookups>();
        services.AddScoped<IReportService, ReportService>();
        services.AddSingleton<IReportExporter, CsvReportExporter>();
        services.AddScoped<IReport, InvoiceRegisterReport>();
        services.AddScoped<IReport, HotelInvoiceReport>();
        services.AddScoped<IReport, TenantInvoiceReport>();
        services.AddScoped<IReport, ChargeTypeInvoiceReport>();
        services.AddScoped<IReport, GstSummaryReport>();
        services.AddScoped<IReport, GstDetailReport>();
        services.AddScoped<IReport, OutstandingAgeingReport>();
        services.AddScoped<IReport, CollectionsReport>();
        services.AddScoped<IReport, TenantStatementReport>();
        services.AddScoped<IReport, EmailDeliveryReport>();
        services.AddScoped<IReport, FailedEmailReport>();
        services.AddScoped<IReport, PendingElectricityReport>();
        services.AddScoped<IReport, SchedulerExecutionReport>();
        services.AddScoped<IReport, TenantMasterReport>();
        services.AddScoped<IReport, AgreementReport>();
        services.AddScoped<IReport, AuditReport>();
        services.AddScoped<IDashboardService, DashboardService>();
        return services;
    }
}
