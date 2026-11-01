// Permission and option constants mirrored from the API (Application/Security and Domain enums).

export const Permissions = {
  DashboardView: 'Dashboard.View',
  MasterDataView: 'MasterData.View',
  MasterDataManage: 'MasterData.Manage',
  ElectricityEnter: 'Electricity.Enter',
  ElectricityApprove: 'Electricity.Approve',
  InvoicesView: 'Invoices.View',
  InvoicesManage: 'Invoices.Manage',
  InvoicesApprove: 'Invoices.Approve',
  BillingRun: 'Billing.Run',
  SchedulerView: 'Scheduler.View',
  SchedulerManage: 'Scheduler.Manage',
  EmailView: 'Email.View',
  EmailManage: 'Email.Manage',
  ConfigurationManage: 'Configuration.Manage',
  AuditView: 'Audit.View',
  ReportsView: 'Reports.View',
  UsersManage: 'Users.Manage',
  ImportsRun: 'Imports.Run',
} as const;

export interface FieldOption {
  value: string | number | boolean | null;
  label: string;
}

/** "QueuedForEmail" -> "Queued For Email". */
export function splitWords(value: string | null | undefined): string {
  return (value ?? '').replace(/([a-z0-9])([A-Z])/g, '$1 $2');
}

export function enumOptions(values: readonly string[]): FieldOption[] {
  return values.map((value) => ({ value, label: splitWords(value) }));
}

export const ROLES = ['SuperAdministrator', 'HotelAdministrator', 'AccountsUser', 'InvoiceApprover', 'ReadOnlyUser', 'Auditor'];
export const TENANT_TYPES = ['Company', 'Individual'];
export const TAX_REGISTRATION_STATUSES = ['Registered', 'Unregistered', 'Composition', 'SpecialEconomicZone', 'Overseas'];
export const BANK_ACCOUNT_TYPES = ['Current', 'Savings', 'CashCredit', 'Overdraft'];
/** FormulaBased is reserved by the API and rejected. */
export const CALCULATION_METHODS = ['FixedMonthlyAmount', 'AreaBased', 'MeterBased', 'ManualMonthlyAmount'];
export const INVOICE_MODES = ['SeparateInvoice', 'ConsolidatedInvoice'];
export const BILLING_FREQUENCIES = ['Monthly', 'Quarterly', 'HalfYearly', 'Yearly'];
/** Categories a charge type may use (Consolidated/CreditNote/DebitNote are system-assigned). */
export const CHARGE_INVOICE_CATEGORIES = ['MonthlyRental', 'MaintenanceCharges', 'WaterCharges', 'TowerRental', 'ElectricityCharges', 'OtherCharges'];
export const INVOICE_CATEGORIES = [...CHARGE_INVOICE_CATEGORIES, 'Consolidated', 'DebitNote', 'CreditNote'];
export const INVOICE_STATUSES = ['Draft', 'Generated', 'Approved', 'QueuedForEmail', 'Sent', 'PartiallyPaid', 'Paid', 'Overdue', 'EmailFailed', 'Cancelled', 'Replaced'];
export const VOID_INVOICE_STATUSES = ['Cancelled', 'Replaced'];
export const PAYMENT_MODES = ['BankTransfer', 'Upi', 'Cheque', 'Cash', 'TdsDeduction', 'Other'];
export const EMAIL_STATUSES = ['Pending', 'Processing', 'Sent', 'Failed', 'DeadLetter', 'Cancelled'];
export const EMAIL_PURPOSES = ['Invoice', 'Notification', 'PasswordReset', 'Test'];
export const SCHEDULE_TYPES = ['Monthly', 'LastDayOfMonth', 'Daily', 'Interval'];
export const EXECUTION_STATUSES = ['Scheduled', 'Running', 'PartiallyCompleted', 'Completed', 'Failed', 'Cancelled'];
export const JOB_NAMES = [
  'MonthlyInvoiceGeneration',
  'InvoiceEmailDispatch',
  'ElectricityEntryReminder',
  'OverdueStatusUpdate',
  'FailedEmailRetry',
  'SchedulerRecovery',
  'TemporaryFileCleanup',
];
export const AGREEMENT_STATUSES = ['Current', 'Terminated', 'Expired'];

export const MONTHS = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];
export const MONTH_OPTIONS: FieldOption[] = MONTHS.map((label, index) => ({ value: index + 1, label }));

/** GST state codes accepted by the API (01-38, 97 Other Territory). */
export const STATES: readonly [string, string][] = [
  ['01', 'Jammu and Kashmir'],
  ['02', 'Himachal Pradesh'],
  ['03', 'Punjab'],
  ['04', 'Chandigarh'],
  ['05', 'Uttarakhand'],
  ['06', 'Haryana'],
  ['07', 'Delhi'],
  ['08', 'Rajasthan'],
  ['09', 'Uttar Pradesh'],
  ['10', 'Bihar'],
  ['11', 'Sikkim'],
  ['12', 'Arunachal Pradesh'],
  ['13', 'Nagaland'],
  ['14', 'Manipur'],
  ['15', 'Mizoram'],
  ['16', 'Tripura'],
  ['17', 'Meghalaya'],
  ['18', 'Assam'],
  ['19', 'West Bengal'],
  ['20', 'Jharkhand'],
  ['21', 'Odisha'],
  ['22', 'Chhattisgarh'],
  ['23', 'Madhya Pradesh'],
  ['24', 'Gujarat'],
  ['25', 'Daman and Diu'],
  ['26', 'Dadra and Nagar Haveli and Daman and Diu'],
  ['27', 'Maharashtra'],
  ['28', 'Andhra Pradesh (old)'],
  ['29', 'Karnataka'],
  ['30', 'Goa'],
  ['31', 'Lakshadweep'],
  ['32', 'Kerala'],
  ['33', 'Tamil Nadu'],
  ['34', 'Puducherry'],
  ['35', 'Andaman and Nicobar Islands'],
  ['36', 'Telangana'],
  ['37', 'Andhra Pradesh'],
  ['38', 'Ladakh'],
  ['97', 'Other Territory'],
];
export const STATE_OPTIONS: FieldOption[] = STATES.map(([code, name]) => ({ value: code, label: `${code} - ${name}` }));

export function stateName(code: unknown): string | null {
  return STATES.find(([value]) => value === code)?.[1] ?? null;
}

export const GSTIN_PATTERN = '^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$';
export const PAN_PATTERN = '^[A-Z]{5}[0-9]{4}[A-Z]$';
export const IFSC_PATTERN = '^[A-Z]{4}0[A-Z0-9]{6}$';
export const PIN_PATTERN = '^[1-9][0-9]{5}$';
export const PASSWORD_HINT = 'At least 12 characters with upper and lower case letters, a digit and a symbol.';
