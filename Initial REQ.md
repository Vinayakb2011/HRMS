You are acting as a principal solution architect, senior ASP.NET Core developer,

senior Angular developer, PostgreSQL database architect, security engineer,

UI/UX designer, QA architect, and DevOps engineer.



Build a top-quality, professional web application named:



Hotel Rental Invoice Management System



The application will initially be hosted on a local Windows system at a hotel.

It must be designed so that it can later be deployed to a cloud or centralized

server without redesigning the business layer.



============================================================

1\. BUSINESS OBJECTIVE

============================================================



The hotel currently manages rental customers manually and manually prepares

and emails monthly invoices.



The application must digitize:



1\. Hotel master data

2\. Hotel bank and payment information

3\. Client and tenant master data

4\. Existing/ongoing tenant rental details

5\. Rental configurations

6\. Monthly rental invoices

7\. Maintenance-charge invoices

8\. Water-charge invoices

9\. Tower-rental invoices

10\. Electricity invoices

11\. Monthly automated invoice generation

12\. PDF generation

13\. Email delivery with invoice attachments

14\. UPI QR-code payment option

15\. Configuration management

16\. Complete audit history

17\. Transactional history

18\. Scheduler monitoring

19\. Email delivery monitoring



The scheduler must automatically generate applicable invoices and send them

to active tenants on the first day of every month.



Electricity charges are manually entered before monthly invoices are generated.

The application must provide a pending-electricity-entry dashboard before the

scheduled invoice run.



============================================================

2\. TECHNOLOGY STACK

============================================================



Use:



\- ASP.NET Core Web API targeting .NET 10

\- Angular with the latest stable version compatible with the development tools

\- TypeScript with strict mode enabled

\- PostgreSQL

\- Entity Framework Core with the Npgsql PostgreSQL provider

\- Quartz.NET with PostgreSQL persistent job storage

\- ASP.NET Core Identity

\- JWT access token authentication

\- Refresh-token rotation

\- MailKit for Gmail SMTP

\- QuestPDF or another actively maintained .NET-compatible PDF library

\- QRCoder or another appropriate QR-code library

\- FluentValidation

\- AutoMapper or explicit mapping extensions

\- Serilog structured logging

\- OpenAPI/Swagger

\- xUnit, FluentAssertions, and appropriate mocking libraries

\- Angular Material or another professional Angular component library

\- Docker Compose only as an optional local-development facility

\- IIS or Windows Service hosting documentation for actual local installation



Before installing packages:



1\. Check the latest stable package version.

2\. Confirm the package supports .NET 10.

3\. Do not use preview packages unless unavoidable.

4\. Report incompatible packages before proceeding.

5\. Do not invent package names or APIs.

6\. Do not use obsolete ASP.NET Core or Angular implementation patterns.



============================================================

3\. SOLUTION ARCHITECTURE

============================================================



Implement a modular monolith with clear separation between modules.



Use this solution structure:



HotelRentalManagement/

&#x20; src/

&#x20;   HotelRental.Api/

&#x20;   HotelRental.Application/

&#x20;   HotelRental.Domain/

&#x20;   HotelRental.Infrastructure/

&#x20;   HotelRental.Scheduler/

&#x20;   HotelRental.Contracts/

&#x20;   hotel-rental-ui/

&#x20; tests/

&#x20;   HotelRental.Domain.Tests/

&#x20;   HotelRental.Application.Tests/

&#x20;   HotelRental.IntegrationTests/

&#x20;   hotel-rental-ui-tests/

&#x20; deployment/

&#x20; database/

&#x20; documentation/



Follow Clean Architecture principles pragmatically.



Dependencies:



\- Domain must not reference Infrastructure or Api.

\- Application may reference Domain.

\- Infrastructure may reference Application and Domain.

\- Api may reference Application and Infrastructure.

\- Scheduler may reference Application and Infrastructure.

\- Angular must communicate only through documented REST APIs.



Use feature-based folders inside each project.



Do not introduce microservices, Kafka, RabbitMQ, Kubernetes, Redis, or cloud-only

services in the initial implementation.



============================================================

4\. APPLICATION USERS AND AUTHORIZATION

============================================================



Initial role:



\- Hotel Administrator



Design role-based authorization so the following roles can be enabled later:



\- Super Administrator

\- Hotel Administrator

\- Accounts User

\- Invoice Approver

\- Read-Only User

\- Auditor



Hotel Administrator must be able to:



\- Manage hotel details

\- Manage hotel addresses and tax details

\- Manage bank accounts

\- Manage UPI payment details

\- Manage tenants

\- Manage tenant rental configurations

\- Enter electricity charges

\- Configure invoice numbering

\- Configure invoice templates

\- Run monthly billing manually

\- Monitor scheduler execution

\- Resend failed emails

\- Download invoice PDFs

\- View reports

\- View audit history

\- Enable or disable master records



Enforce authorization in the backend and not only in the Angular interface.



============================================================

5\. HOTEL MASTER MODULE

============================================================



Allow Hotel Administrator to add, view, update, enable, disable, and logically

delete hotel records.



Hotel fields:



\- HotelId

\- HotelCode

\- LegalName

\- DisplayName

\- AddressLine1

\- AddressLine2

\- Landmark

\- City

\- District

\- State

\- StateCode

\- Country

\- PostalCode

\- PhoneNumber

\- AlternatePhoneNumber

\- EmailAddress

\- Website

\- GSTNumber

\- PANNumber

\- CINNumber, optional

\- LogoPath

\- AuthorizedSignatoryName

\- SignatureImagePath, optional

\- DefaultCurrency

\- DefaultTimeZone

\- FinancialYearStartMonth

\- DefaultPaymentDueDay

\- DefaultCGSTRate

\- DefaultSGSTRate

\- DefaultIGSTRate

\- InvoiceTerms

\- PaymentInstructions

\- IsActive

\- CreatedAt

\- CreatedBy

\- UpdatedAt

\- UpdatedBy

\- RowVersion



Provide validation for GST number, PAN number, email, telephone number, state

code, and required fields.



Do not permanently delete hotel records referenced by financial transactions.

Use logical deletion or disabling.



============================================================

6\. HOTEL BANK AND UPI DETAILS

============================================================



Allow multiple bank accounts per hotel.



Fields:



\- HotelBankAccountId

\- HotelId

\- AccountDisplayName

\- AccountHolderName

\- BankName

\- BranchName

\- AccountNumber

\- IFSCCode

\- AccountType

\- UPIId

\- PaymentPayeeName

\- IsDefaultForInvoice

\- IncludeBankDetailsOnInvoice

\- IncludeUpiQrCodeOnInvoice

\- IsActive

\- EffectiveFrom

\- EffectiveTo

\- Audit fields



Only one active default invoice bank account may exist for a hotel at one time.



The invoice must display the configured bank details.



Generate a UPI-compliant payment URI using configurable values such as:



upi://pay?pa={UPI\_ID}\&pn={PAYEE\_NAME}\&am={INVOICE\_AMOUNT}\&cu=INR\&tn={INVOICE\_NUMBER}



URL-encode every value appropriately.



Generate a QR code from the payment URI and place it on the invoice only when:



\- UPI is enabled for the hotel,

\- the tenant is eligible,

\- a valid UPI ID exists,

\- and the invoice has an amount payable greater than zero.



Do not store payment credentials or a UPI PIN.



Display text under the QR code indicating that payment confirmation remains

subject to bank reconciliation.



============================================================

7\. CLIENT/TENANT MASTER MODULE

============================================================



Allow Hotel Administrator to add, import, view, update, enable, disable, and

logically delete clients/tenants.



Support migration of tenants whose rentals began before the application was

introduced.



Tenant fields:



\- TenantId

\- TenantCode

\- TenantType: Individual or Company

\- LegalName

\- DisplayName

\- ContactPersonName

\- BillingAddressLine1

\- BillingAddressLine2

\- City

\- State

\- StateCode

\- Country

\- PostalCode

\- PrimaryPhone

\- AlternatePhone

\- PrimaryEmail

\- CCEmailAddresses

\- GSTNumber

\- PANNumber

\- TaxRegistrationStatus

\- IsIGSTApplicable

\- TDSApplicable

\- DefaultTDSRate, optional

\- IsActive

\- ExistingTenantBeforeSystem

\- OriginalRentalStartDate

\- MigrationRemarks

\- CreatedAt

\- CreatedBy

\- UpdatedAt

\- UpdatedBy

\- RowVersion



IGST applicability must be explicitly enabled or disabled for each tenant,

while also supporting validation against the hotel's and tenant's state codes.



Business rules:



\- If IsIGSTApplicable is true, apply IGST and do not apply CGST/SGST.

\- If IsIGSTApplicable is false, apply CGST and SGST.

\- Do not apply CGST/SGST and IGST together on the same invoice line.

\- Preserve the tax configuration snapshot on every generated invoice.

\- A later tenant master update must not change previously issued invoices.

\- Disabling a tenant must prevent future automatic billing.

\- Existing invoices and audit records must remain available.

\- Do not allow hard deletion when financial records exist.



============================================================

8\. RENTAL DETAILS AND BILLING CONFIGURATION

============================================================



Create a rental agreement or rental configuration module.



Fields:



\- RentalAgreementId

\- HotelId

\- TenantId

\- AgreementNumber

\- RentalLocationName

\- ShopOrUnitNumber

\- Floor

\- UsageDescription

\- AreaInSquareFeet

\- AgreementStartDate

\- AgreementEndDate, optional for continuing rent

\- BillingStartDate

\- LockInPeriodMonths

\- NoticePeriodMonths

\- SecurityDepositAmount

\- AdvancePaymentAmount

\- MonthlyRentAmount

\- PaymentDueDay

\- InterestApplicable

\- InterestRate

\- RentEscalationApplicable

\- EscalationPercentage

\- EscalationFrequencyMonths

\- NextEscalationDate

\- IsAutoInvoiceEnabled

\- IsActive

\- TerminationDate

\- Remarks

\- AgreementDocumentPath

\- Audit fields



Support ongoing manual rentals:



\- AgreementStartDate may be earlier than system implementation date.

\- BillingStartDate controls when system-generated invoices begin.

\- Opening balances may be recorded separately.

\- The system must not retroactively generate invoices unless the administrator

&#x20; explicitly starts a historical billing operation.

\- Historical invoices can be entered as opening transactions if required.



Prevent overlapping active agreements for the same exclusive rental unit unless

an authorized administrator uses an explicit override with a recorded reason.



============================================================

9\. CHARGE TYPES

============================================================



Create configurable charge types.



Default charge types:



1\. Monthly Rental

2\. Maintenance Charges

3\. Water Charges

4\. Tower Rental

5\. Electricity Charges



Allow future charge types without schema changes.



Charge-type fields:



\- ChargeTypeId

\- Code

\- Name

\- Description

\- CalculationMethod

\- InvoiceMode

\- TaxApplicable

\- DefaultCGSTRate

\- DefaultSGSTRate

\- DefaultIGSTRate

\- RequiresMonthlyManualEntry

\- IsActive

\- DisplayOrder

\- Audit fields



Calculation methods:



\- FixedMonthlyAmount

\- AreaBased

\- MeterBased

\- ManualMonthlyAmount

\- FormulaBased, reserved for future use



Invoice modes:



\- SeparateInvoice

\- ConsolidatedInvoice



The initial default should support separate invoices because existing manual

examples contain separate rental, maintenance, water, and tower-rental bills.



============================================================

10\. TENANT CHARGE CONFIGURATION

============================================================



Allow individual charge configuration for each tenant rental agreement.



Fields:



\- TenantChargeConfigurationId

\- RentalAgreementId

\- ChargeTypeId

\- BillingFrequency

\- FixedAmount

\- RatePerSquareFoot

\- AreaInSquareFeet

\- MinimumCharge

\- TaxApplicable

\- CGSTRate

\- SGSTRate

\- IGSTRate

\- InvoiceMode

\- EffectiveFrom

\- EffectiveTo

\- IsAutoBillEnabled

\- IsActive

\- Audit fields



Calculations:



Fixed charge:

TaxableAmount = FixedAmount



Area-based charge:

TaxableAmount = AreaInSquareFeet \* RatePerSquareFoot



Tax calculation for intra-state:

CGST = TaxableAmount \* CGSTRate / 100

SGST = TaxableAmount \* SGSTRate / 100

IGST = 0



Tax calculation for inter-state:

IGST = TaxableAmount \* IGSTRate / 100

CGST = 0

SGST = 0



GrossAmount = TaxableAmount + CGST + SGST + IGST



Use decimal data types only for financial calculations.

Never use float or double for currency.

Define and consistently apply a rounding policy.



============================================================

11\. ELECTRICITY CHARGE ENTRY

============================================================



Electricity charges require manual entry before the monthly email run.



Create an electricity billing workspace.



Fields:



\- ElectricityEntryId

\- HotelId

\- TenantId

\- RentalAgreementId

\- BillingYear

\- BillingMonth

\- PreviousMeterReading, optional

\- CurrentMeterReading, optional

\- UnitsConsumed, optional

\- RatePerUnit, optional

\- FixedCharge, optional

\- ManualTaxableAmount

\- SourceBillNumber, optional

\- SourceBillDate, optional

\- SourceDocumentPath, optional

\- EntryStatus

\- Remarks

\- EnteredAt

\- EnteredBy

\- ApprovedAt

\- ApprovedBy

\- Audit fields



Statuses:



\- Pending

\- Entered

\- Approved

\- IncludedInInvoice

\- Skipped

\- Cancelled



Provide a dashboard before the monthly run showing:



\- Active tenants requiring electricity entry

\- Entry completed

\- Entry pending

\- Entry approved

\- Entry skipped

\- Invalid or missing configuration



Business rules:



\- Provide reminder notifications on the final calendar day of the month.

\- Administrator must be able to enter charges ahead of the first-day run.

\- The monthly scheduler must never invent an electricity amount.

\- For a missing electricity entry, apply a configurable policy:

&#x20; 1. Skip only the electricity invoice and continue other invoices, or

&#x20; 2. Hold every invoice for that tenant.

\- Default policy: skip only the electricity invoice and flag it for action.

\- Record the exact reason for every skipped electricity invoice.

\- Allow electricity invoice generation after the missing entry is completed.

\- Prevent duplicate electricity invoices for the same tenant, charge type,

&#x20; billing month, and agreement.



============================================================

12\. INVOICE GENERATION

============================================================



Support these invoice categories:



\- Monthly Rental Invoice

\- Maintenance Charges Invoice

\- Water Charges Invoice

\- Tower Rental Invoice

\- Electricity Invoice

\- Consolidated Invoice, configurable

\- Debit Note

\- Credit Note



Invoice header fields:



\- InvoiceId

\- HotelId

\- TenantId

\- RentalAgreementId

\- InvoiceNumber

\- InvoiceCategory

\- BillingYear

\- BillingMonth

\- BillingPeriodStart

\- BillingPeriodEnd

\- InvoiceDate

\- DueDate

\- Currency

\- PlaceOfSupply

\- TenantGSTNumberSnapshot

\- TenantPANNumberSnapshot

\- HotelGSTNumberSnapshot

\- HotelPANNumberSnapshot

\- TaxMode

\- TaxableAmount

\- CGSTAmount

\- SGSTAmount

\- IGSTAmount

\- RoundingAdjustment

\- TotalAmount

\- AmountPaid

\- BalanceAmount

\- AmountInWords

\- InvoiceStatus

\- PdfFilePath

\- PdfChecksum

\- SchedulerExecutionId, optional

\- ApprovedBy

\- ApprovedAt

\- SentAt

\- Audit fields



Invoice-line fields:



\- InvoiceLineId

\- InvoiceId

\- ChargeTypeId

\- Description

\- Quantity

\- Unit

\- Rate

\- TaxableAmount

\- CGSTRate

\- CGSTAmount

\- SGSTRate

\- SGSTAmount

\- IGSTRate

\- IGSTAmount

\- TotalAmount

\- DisplayOrder



Statuses:



\- Draft

\- Generated

\- Approved

\- QueuedForEmail

\- Sent

\- PartiallyPaid

\- Paid

\- Overdue

\- EmailFailed

\- Cancelled

\- Replaced



Uniqueness rule:



Create a database unique constraint using the relevant business key, including:



\- HotelId

\- TenantId

\- RentalAgreementId

\- ChargeType or InvoiceCategory

\- BillingYear

\- BillingMonth

\- active/non-cancelled state as appropriate



Use application-level validation and database-level protection.



Monthly job retries must not create duplicate invoices.



Store complete snapshots of:



\- Hotel identity

\- Hotel address

\- Hotel tax data

\- Tenant identity

\- Tenant address

\- Tenant tax data

\- Bank data

\- Tax rates

\- Payment terms



Never reconstruct an old invoice using current mutable master data.



============================================================

13\. INVOICE NUMBERING

============================================================



Create configurable invoice-number sequences by:



\- Hotel

\- Invoice category

\- Financial year



Example formats:



\- RENT/2026-27/000001

\- MAINT/2026-27/000001

\- WATER/2026-27/000001

\- TOWER/2026-27/000001

\- ELEC/2026-27/000001

\- CN/2026-27/000001

\- DN/2026-27/000001



Fields:



\- InvoiceSequenceId

\- HotelId

\- InvoiceCategory

\- Prefix

\- FinancialYear

\- NextNumber

\- PaddingLength

\- Separator

\- IsActive

\- RowVersion



Allocate invoice numbers inside a PostgreSQL transaction with concurrency

protection.



Never reuse an invoice number, including after cancellation.



============================================================

14\. PDF INVOICE DESIGN

============================================================



Generate a professional A4 PDF.



Invoice PDF sections:



1\. Hotel logo

2\. Hotel legal and display names

3\. Hotel address and contact information

4\. Hotel GST and PAN information

5\. "Tax Invoice" heading

6\. Invoice category

7\. Invoice number

8\. Invoice date

9\. Billing month and period

10\. Due date

11\. Tenant legal name

12\. Tenant billing address

13\. Tenant GST and PAN

14\. Rental unit/location

15\. Agreement reference

16\. Charge-details table

17\. Taxable amount

18\. CGST and SGST or IGST

19\. Rounding adjustment

20\. Total invoice amount

21\. Amount in words

22\. Bank-payment details

23\. UPI QR code

24\. Payment instructions

25\. Terms and conditions

26\. Authorized-signatory section

27\. System-generated-invoice statement



Make the invoice visually professional, readable, print-friendly, and suitable

for email attachment.



Use Indian number formatting and Indian currency wording.



Examples:



\- 826000 must display as ₹8,26,000.00

\- Amount in words: Indian Rupees Eight Lakh Twenty-Six Thousand Only



Do not allow inconsistent manual due dates.



Calculate:



\- Invoice date from billing configuration

\- Due date from tenant or hotel payment terms

\- Billing month from the scheduler's target period



Store the generated PDF and its checksum.



Regenerating an approved invoice must not silently change the financial values.

Use invoice versioning, cancellation, credit note, or debit note.



============================================================

15\. SCHEDULER

============================================================



Use Quartz.NET with PostgreSQL-backed persistent job storage.



Do not rely only on an in-memory scheduler.



Required jobs:



1\. MonthlyInvoiceGenerationJob

2\. InvoiceEmailDispatchJob

3\. ElectricityEntryReminderJob

4\. OverdueStatusUpdateJob

5\. FailedEmailRetryJob

6\. SchedulerRecoveryJob

7\. TemporaryFileCleanupJob



Default monthly invoice schedule:



\- Run on the first calendar day of every month.

\- Make the execution time configurable.

\- Use the hotel's configured timezone.

\- Default execution time: 08:00 local hotel time.



Do not hard-code only one cron expression.

Store scheduler configuration in the database.



Recommended workflow:



Step 1:

Create a scheduler execution record.



Step 2:

Determine the billing year and month.



Step 3:

Select active hotels.



Step 4:

Select active tenants and agreements eligible for billing.



Step 5:

Read effective charge configurations.



Step 6:

Validate electricity entries.



Step 7:

Generate invoice records transactionally.



Step 8:

Commit invoice transactions.



Step 9:

Generate PDFs.



Step 10:

Create email-outbox records.



Step 11:

Dispatch queued emails.



Step 12:

Record overall and tenant-level results.



Do not generate and send every tenant invoice inside one large database

transaction.



Use one controlled transaction per invoice or tenant billing unit.



============================================================

16\. SCHEDULER RELIABILITY AND IDEMPOTENCY

============================================================



The local system might be switched off during the scheduled time.



Implement:



\- Quartz persistent job storage

\- Misfire instructions

\- Startup recovery

\- Database uniqueness controls

\- Application-level idempotency keys

\- Retry policies with exponential backoff

\- Execution locking

\- Per-tenant status

\- Clear scheduler logs

\- Manual rerun

\- Partial retry

\- Safe restart behavior



Scheduler execution fields:



\- SchedulerExecutionId

\- JobName

\- ScheduledFireTime

\- ActualStartTime

\- CompletionTime

\- BillingYear

\- BillingMonth

\- Status

\- TotalTenants

\- SuccessfulTenants

\- FailedTenants

\- SkippedTenants

\- TotalInvoices

\- TotalEmails

\- ErrorSummary

\- TriggeredBy: Scheduler, Recovery, or Manual

\- TriggeredByUserId, optional



Execution statuses:



\- Scheduled

\- Running

\- PartiallyCompleted

\- Completed

\- Failed

\- Cancelled



If the application was offline on the first day:



\- Detect unprocessed monthly billing when the backend starts.

\- Process pending billing only once.

\- Do not create duplicates.

\- Record the recovery execution.

\- Show a warning on the administrator dashboard.



Provide a manual "Run Monthly Billing" operation with:



\- Billing month selection

\- Hotel selection

\- Tenant selection, optional

\- Preview/dry run

\- Validation summary

\- Confirmation

\- Execution progress

\- Result summary



A manual rerun must default to processing only failed or pending items.



============================================================

17\. EMAIL DELIVERY

============================================================



Use MailKit.



Create an email-provider abstraction:



\- IEmailSender

\- GmailSmtpEmailSender



This must allow Gmail to be replaced later without changing invoice logic.



Gmail SMTP configuration must be externalized:



\- Host

\- Port

\- UseStartTls

\- Username

\- Password or app password

\- SenderEmail

\- SenderDisplayName

\- ReplyToEmail

\- Timeout

\- MaximumRetryCount



Never store SMTP passwords in:



\- source code,

\- Git,

\- appsettings.json committed to Git,

\- frontend code,

\- logs,

\- audit payloads.



For local development, use .NET user-secrets.

For local IIS or Windows Service installation, use an encrypted or

machine-protected secret mechanism and document its setup.



Generate email subject such as:



Invoice {InvoiceNumber} for {BillingMonth} - {HotelDisplayName}



Email body must include:



\- Tenant name

\- Billing month

\- Invoice category

\- Invoice number

\- Invoice date

\- Due date

\- Total amount

\- Hotel contact information

\- Payment guidance

\- A note that the invoice PDF is attached



Attach the generated invoice PDF.



Support:



\- To address

\- Multiple CC addresses

\- Reply-to address

\- HTML email body

\- Plain-text fallback

\- Attachment size validation

\- Email template preview

\- Test email operation



Do not send emails directly inside the invoice database transaction.



Use an email outbox table.



Email outbox fields:



\- EmailOutboxId

\- HotelId

\- TenantId

\- InvoiceId

\- RecipientEmail

\- CCAddresses

\- Subject

\- HtmlBody

\- TextBody

\- AttachmentPath

\- Status

\- AttemptCount

\- NextAttemptAt

\- LastAttemptAt

\- SentAt

\- GmailMessageId, if available

\- LastErrorCode

\- SanitizedLastError

\- CreatedAt



Statuses:



\- Pending

\- Processing

\- Sent

\- Failed

\- DeadLetter

\- Cancelled



Implement bounded retries.

Do not retry forever.

Provide administrator actions:



\- Retry

\- Resend

\- Cancel

\- Preview

\- Download attachment



A deliberate resend must create an email-attempt record but must not create a

new invoice.



============================================================

18\. GMAIL SECURITY

============================================================



Support Gmail SMTP initially.



Do not use the user's normal Gmail password.



Support a Gmail App Password for the initial low-volume local deployment when

the Gmail account allows it and two-step verification is enabled.



Keep the provider abstraction ready for:



\- Gmail OAuth 2.0

\- Google Workspace SMTP relay

\- Microsoft 365

\- AWS SES

\- Other transactional-email providers



Validate SMTP connectivity from the administrator configuration screen without

displaying the secret.



Do not log SMTP credentials or complete authentication failures containing

sensitive information.



============================================================

19\. AUDIT LOGGING

============================================================



Audit all master and transactional changes.



Audit these actions:



\- Create

\- Update

\- Enable

\- Disable

\- Logical delete

\- Login

\- Logout

\- Password change

\- Invoice generation

\- Invoice approval

\- Invoice cancellation

\- PDF generation

\- Email send

\- Email retry

\- Scheduler execution

\- Manual scheduler execution

\- Configuration change

\- Bank detail change

\- UPI detail change

\- Tax configuration change

\- Electricity entry or modification



Audit fields:



\- AuditLogId

\- EntityType

\- EntityId

\- Action

\- OldValuesJson

\- NewValuesJson

\- ChangedFieldsJson

\- UserId

\- UserName

\- TimestampUtc

\- IPAddress

\- CorrelationId

\- Reason

\- Source

\- SchedulerExecutionId, optional



Mask:



\- SMTP secrets

\- Password hashes

\- Authentication tokens

\- Sensitive bank-account information where appropriate



Financial audit records must be append-only for normal users.



============================================================

20\. ANGULAR UI/UX

============================================================



Build a polished, responsive administrator portal.



Design objectives:



\- Professional financial-application appearance

\- Clear information hierarchy

\- Accessible colors and typography

\- Responsive layout

\- Keyboard accessibility

\- WCAG-aligned controls

\- Consistent validation

\- Minimal unnecessary clicks

\- Clear empty states

\- Clear loading indicators

\- Clear error states

\- Confirmation for destructive or financial actions



Create these screens:



Authentication:

\- Login

\- Change Password

\- Forgot Password, if email configuration is available



Dashboard:

\- Active hotels

\- Active tenants

\- Active agreements

\- Current-month invoice count

\- Generated invoices

\- Sent invoices

\- Failed emails

\- Pending electricity entries

\- Upcoming scheduled run

\- Last scheduler execution

\- Scheduler health

\- Monthly taxable amount

\- Monthly tax amount

\- Monthly invoice total



Hotel Management:

\- Hotel list

\- Add hotel

\- Edit hotel

\- Hotel details

\- Hotel logo and signature

\- Bank accounts

\- UPI configuration

\- Tax configuration



Tenant Management:

\- Tenant list

\- Add tenant

\- Edit tenant

\- Tenant details

\- Enable/disable tenant

\- Tenant billing history

\- Email-delivery history

\- Tenant audit history



Rental Management:

\- Agreement list

\- Create agreement

\- Edit agreement

\- Charge configuration

\- Agreement-document upload

\- Renewal or termination

\- Existing-tenant migration



Electricity:

\- Monthly electricity-entry grid

\- Pending-entry dashboard

\- Bulk entry where safe

\- Approval

\- Supporting-document upload



Invoices:

\- Invoice list

\- Advanced filters

\- Invoice preview

\- Download PDF

\- Cancel invoice

\- Resend email

\- View email history

\- View scheduler execution

\- Credit/debit note operations



Scheduler:

\- Schedule configuration

\- Job list

\- Next execution

\- Previous executions

\- Execution details

\- Failed tenant list

\- Run manually

\- Retry failed items

\- Recovery status



Configuration:

\- Charge types

\- Invoice sequences

\- Tax rates

\- Email settings

\- Email templates

\- Due-date rules

\- Local timezone

\- Missing-electricity policy

\- Scheduler settings



Audit:

\- Search by user

\- Search by entity type

\- Search by date

\- Search by action

\- Before/after comparison



Use:



\- Lazy-loaded feature routes

\- Route guards

\- HTTP interceptor for token handling

\- Global API error handler

\- Reactive forms

\- Reusable form controls

\- Reusable confirmation dialogs

\- Server-side pagination, sorting, and filtering

\- Toast notifications

\- Skeleton loading

\- Accessible tables



Never calculate authoritative invoice totals only in Angular.

All final financial calculations must occur in the backend.

Angular may show a preview returned by the backend.



============================================================

21\. API DESIGN

============================================================



Use RESTful, versioned APIs under:



/api/v1/



Suggested endpoints:



\- /api/v1/auth

\- /api/v1/hotels

\- /api/v1/hotels/{hotelId}/bank-accounts

\- /api/v1/tenants

\- /api/v1/rental-agreements

\- /api/v1/charge-types

\- /api/v1/tenant-charge-configurations

\- /api/v1/electricity-entries

\- /api/v1/invoices

\- /api/v1/invoices/{invoiceId}/pdf

\- /api/v1/invoices/{invoiceId}/resend

\- /api/v1/email-outbox

\- /api/v1/scheduler/configuration

\- /api/v1/scheduler/executions

\- /api/v1/scheduler/run

\- /api/v1/audit-logs

\- /api/v1/reports



Use:



\- Request and response DTOs

\- FluentValidation

\- ProblemDetails

\- Correlation IDs

\- Pagination metadata

\- CancellationToken

\- Async database and I/O operations

\- Proper HTTP status codes

\- Optimistic-concurrency handling



Do not expose Entity Framework entities directly.



Generate OpenAPI documentation.



============================================================

22\. DATABASE DESIGN

============================================================



Use PostgreSQL.



Use:



\- UUID primary keys for business entities

\- timestamptz for audit timestamps

\- date for business dates

\- numeric types for currency and tax rates

\- PostgreSQL constraints

\- Foreign keys

\- Check constraints

\- Unique indexes

\- Filtered/partial indexes where appropriate

\- Row-version or concurrency-token strategy

\- snake\_case database naming



Create normalized tables for:



\- users

\- roles

\- user\_roles

\- hotels

\- hotel\_bank\_accounts

\- tenants

\- rental\_agreements

\- charge\_types

\- tenant\_charge\_configurations

\- electricity\_entries

\- invoice\_sequences

\- invoices

\- invoice\_lines

\- invoice\_snapshots or structured snapshot columns

\- invoice\_documents

\- email\_templates

\- email\_outbox

\- email\_attempts

\- scheduler\_configurations

\- scheduler\_executions

\- scheduler\_execution\_items

\- documents

\- audit\_logs

\- application\_settings



Create migrations and seed:



\- Initial administrator

\- Default charge types

\- Default tax configuration

\- Default scheduler configuration

\- Default email templates



Do not seed real credentials.



Provide a secure first-login password-change mechanism.



============================================================

23\. SECURITY

============================================================



Implement:



\- Secure password policy

\- Password hashing through ASP.NET Core Identity

\- Account lockout

\- JWT validation

\- Short-lived access tokens

\- Refresh-token rotation and revocation

\- Role and permission authorization

\- HTTPS

\- CORS allowlist

\- CSRF review based on token-storage design

\- Security headers

\- Content Security Policy

\- File upload validation

\- File type and file size restrictions

\- Path traversal prevention

\- SQL-injection prevention through parameterized access

\- XSS prevention

\- Safe HTML email templating

\- Rate limiting on authentication endpoints

\- Secret protection

\- Sensitive-data masking

\- Audit logging

\- Dependency vulnerability checking



Do not store long-lived JWT access tokens in insecure browser storage without

documenting and mitigating the risk.



Choose a consistent secure authentication approach and explain it in the

architecture documentation.



============================================================

24\. OBSERVABILITY AND HEALTH

============================================================



Provide:



\- Structured Serilog logs

\- Correlation ID per HTTP request

\- Scheduler execution ID

\- Tenant ID and invoice ID log properties

\- Health endpoint

\- Database health check

\- Scheduler health check

\- SMTP connectivity diagnostic

\- Disk-space warning for PDF/document storage

\- Application-start and shutdown logs



Never log:



\- passwords

\- SMTP secrets

\- complete JWTs

\- refresh tokens

\- full sensitive bank details



Use UTC for technical timestamps.

Use hotel timezone for monthly business scheduling and displayed dates.



============================================================

25\. REPORTS

============================================================



Create:



\- Monthly invoice register

\- Hotel-wise invoice report

\- Tenant-wise invoice report

\- Charge-type-wise invoice report

\- GST summary report

\- CGST/SGST/IGST report

\- Email delivery report

\- Failed-email report

\- Pending-electricity report

\- Scheduler execution report

\- Tenant master report

\- Rental agreement report

\- Audit report



Support CSV and Excel export where appropriate.

Support PDF export for selected reports where practical.



============================================================

26\. TESTING

============================================================



Write automated tests covering:



\- Fixed monthly rent calculation

\- Area-based maintenance calculation

\- CGST and SGST calculation

\- IGST calculation

\- Mutual exclusion of IGST and CGST/SGST

\- Currency rounding

\- Indian amount-to-words conversion

\- Duplicate invoice prevention

\- Invoice number concurrency

\- Scheduler idempotency

\- Scheduler recovery after downtime

\- Missing electricity entry behavior

\- Tenant disable behavior

\- Agreement effective dates

\- Tax snapshot preservation

\- Bank-detail snapshot preservation

\- Email-outbox retries

\- Dead-letter handling

\- Authorization

\- Audit-field population

\- Logical deletion

\- PDF generation

\- UPI URI encoding

\- QR-code generation



Create integration tests using a real PostgreSQL test container if compatible

with the local development environment.



Do not use an in-memory database for tests intended to verify PostgreSQL

constraints or transaction behavior.



============================================================

27\. LOCAL DEPLOYMENT

============================================================



Prepare documentation for two local deployment options.



Preferred option:



\- Angular production build hosted in IIS

\- ASP.NET Core API hosted in IIS or as a Windows Service

\- PostgreSQL installed locally

\- Scheduler hosted continuously with the backend or separate worker

\- Local protected document directory

\- HTTPS certificate

\- Windows start-up recovery

\- Daily PostgreSQL backup



Alternative development option:



\- Docker Compose for PostgreSQL and optional backend/frontend containers



Document:



\- Prerequisites

\- PostgreSQL installation

\- Database creation

\- Migration execution

\- Administrator creation

\- Gmail configuration

\- Secret configuration

\- IIS setup

\- Windows Service setup

\- Scheduler service recovery

\- Folder permissions

\- HTTPS setup

\- Firewall considerations

\- Backup

\- Restore

\- Upgrade

\- Log locations

\- Troubleshooting



Configure Windows Service recovery to restart after failure.



Clearly document that monthly scheduling requires:



\- Machine powered on

\- Backend/scheduler service running

\- PostgreSQL available

\- Internet available

\- Gmail configuration valid



============================================================

28\. GMAIL CONFIGURATION DOCUMENTATION

============================================================



Document an initial Gmail SMTP setup using an App Password only when supported.



Do not ask for or use a normal Gmail password.



Document:



\- Enable two-step verification

\- Create an App Password when available

\- Store the App Password securely

\- Configure smtp.gmail.com

\- Use TLS

\- Send a test email

\- Revoke and replace the App Password

\- Diagnose authentication failures



Also document Gmail OAuth 2.0 or Google Workspace SMTP relay as the preferred

future option.



============================================================

29\. DATA MIGRATION

============================================================



Provide an import process for existing manual tenants.



Support CSV or Excel templates for:



\- Hotels

\- Bank accounts

\- Tenants

\- Rental agreements

\- Tenant charge configurations

\- Opening balances, if included in scope

\- Historical invoice references, optional



Import flow:



1\. Upload

2\. Validate

3\. Show errors

4\. Preview valid records

5\. Confirm import

6\. Import transactionally

7\. Produce an import summary

8\. Audit the import



Do not silently import invalid GST numbers, duplicate tenant codes, invalid

dates, or overlapping agreements.



============================================================

30\. REQUIRED DOCUMENTATION

============================================================



Create:



\- README.md

\- Architecture.md

\- DatabaseDesign.md

\- ApiDocumentation.md

\- SchedulerDesign.md

\- BillingRules.md

\- Security.md

\- LocalDeployment.md

\- GmailSetup.md

\- BackupAndRestore.md

\- Troubleshooting.md

\- UserGuide.md

\- TestStrategy.md



Include Mermaid diagrams for:



\- System architecture

\- Monthly billing workflow

\- Email-outbox workflow

\- Scheduler recovery workflow

\- Entity relationships

\- Local deployment topology



============================================================

31\. IMPLEMENTATION STAGES

============================================================



Do not generate the entire application in one uncontrolled step.



Execute in this order:



Stage 1:

\- Confirm installed .NET, Node.js, npm, Angular CLI, and PostgreSQL versions.

\- Produce the final solution plan.

\- Produce the folder structure.

\- Identify package compatibility.

\- Do not write application code yet.



Stage 2:

\- Create backend and frontend projects.

\- Configure shared development settings.

\- Configure PostgreSQL.

\- Add initial health checks.



Stage 3:

\- Implement authentication, users, roles, and audit infrastructure.



Stage 4:

\- Implement hotel, bank account, UPI, and tax masters.



Stage 5:

\- Implement tenant and rental-agreement masters.



Stage 6:

\- Implement charge types and tenant charge configurations.



Stage 7:

\- Implement electricity monthly entry.



Stage 8:

\- Implement invoice calculation and invoice numbering.



Stage 9:

\- Implement professional PDF generation and UPI QR codes.



Stage 10:

\- Implement Quartz.NET persistent scheduling, recovery, and idempotency.



Stage 11:

\- Implement Gmail SMTP, email templates, outbox, retries, and monitoring.



Stage 12:

\- Implement Angular dashboard and all management screens.



Stage 13:

\- Implement reports, export, search, pagination, and audit viewer.



Stage 14:

\- Add unit, integration, scheduler, security, and UI tests.



Stage 15:

\- Complete local IIS/Windows Service deployment documentation.



At the end of each stage:



\- Build the backend.

\- Build the Angular frontend.

\- Run tests.

\- Resolve compilation errors.

\- Summarize files created or changed.

\- List database migrations.

\- List security considerations.

\- List incomplete items.

\- Do not proceed while the solution is failing to build.



============================================================

32\. DEFINITION OF DONE

============================================================



The solution is complete only when:



\- Hotel Administrator can log in securely.

\- Hotel details can be fully managed.

\- Bank and UPI details can be managed.

\- Tenant details can be fully managed.

\- Existing ongoing tenants can be migrated.

\- Rental charge configurations are effective-dated.

\- Electricity charges can be entered manually.

\- Monthly invoices can be previewed.

\- Tax calculations are correct.

\- PDF invoices are professional.

\- UPI QR codes contain correct payment information.

\- The first-day scheduler generates invoices exactly once.

\- Missed schedules recover safely.

\- Emails are queued and sent with PDF attachments.

\- Failed emails can be retried.

\- Previous invoices remain historically accurate.

\- All important changes are audited.

\- The application runs locally after machine restart.

\- Database backup and restore are documented.

\- Automated tests cover financial and scheduler-critical scenarios.

\- README and operating instructions are complete.



============================================================

33\. IMPORTANT RESTRICTIONS

============================================================



Do not:



\- Create microservices.

\- Invent electricity amounts.

\- Generate duplicate invoices.

\- Send emails inside a financial database transaction.

\- Hard-code Gmail credentials.

\- Store secrets in Angular.

\- Expose EF Core entities from APIs.

\- Use float or double for money.

\- Permanently delete financial history.

\- Modify approved invoice values silently.

\- Apply IGST together with CGST/SGST.

\- Rebuild historical invoices from current master data.

\- Depend only on an in-memory scheduler.

\- Assume the local computer is always online.

\- Continue after compilation or migration failure.

\- Add unrelated hotel room booking, restaurant, housekeeping, or payroll

&#x20; features.



Start with Stage 1 only.



First inspect the current repository and installed development tools.

Then provide:



1\. Environment assessment

2\. Compatibility assessment

3\. Proposed folder structure

4\. NuGet and npm package plan

5\. Database migration plan

6\. Implementation sequence

7\. Risks and mitigations

8\. Questions or assumptions that genuinely block implementation



Do not create implementation code until Stage 1 is completed.

