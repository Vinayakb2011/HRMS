// TypeScript shapes of the HotelRental.Contracts DTOs (System.Text.Json web defaults: camelCase).
// DateOnly = 'yyyy-MM-dd', DateTimeOffset = ISO string, Guid = string, decimal = number.

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  errors?: Record<string, string[]>;
  correlationId?: string;
}

export interface CurrentUser {
  id: string;
  email: string;
  displayName: string;
  roles: string[];
  permissions: string[];
  mustChangePassword: boolean;
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  user: CurrentUser;
}

export interface UserResponse {
  id: string;
  email: string;
  displayName: string;
  roles: string[];
  isActive: boolean;
  isLockedOut: boolean;
  mustChangePassword: boolean;
  lastLoginAt: string | null;
}

export interface AuditLogResponse {
  id: string;
  entityType: string;
  entityId: string | null;
  action: string;
  oldValuesJson: string | null;
  newValuesJson: string | null;
  changedFieldsJson: string | null;
  userId: string | null;
  userName: string | null;
  timestampUtc: string;
  ipAddress: string | null;
  correlationId: string | null;
  reason: string | null;
  source: string;
  schedulerExecutionId: string | null;
}

interface Audited {
  isActive: boolean;
  createdAt: string;
  updatedAt: string | null;
  rowVersion: number;
}

export interface HotelResponse extends Audited {
  id: string;
  hotelCode: string;
  legalName: string;
  displayName: string;
  addressLine1: string;
  addressLine2: string | null;
  landmark: string | null;
  city: string;
  district: string | null;
  state: string;
  stateCode: string;
  country: string;
  postalCode: string;
  phoneNumber: string;
  alternatePhoneNumber: string | null;
  emailAddress: string;
  website: string | null;
  gstNumber: string;
  panNumber: string;
  cinNumber: string | null;
  hasLogo: boolean;
  authorizedSignatoryName: string;
  hasSignature: boolean;
  defaultCurrency: string;
  defaultTimeZone: string;
  financialYearStartMonth: number;
  defaultPaymentDueDay: number;
  defaultCgstRate: number;
  defaultSgstRate: number;
  defaultIgstRate: number;
  isUpiEnabled: boolean;
  invoiceTerms: string | null;
  paymentInstructions: string | null;
  createdBy: string | null;
  updatedBy: string | null;
}

export interface BankAccountResponse extends Audited {
  id: string;
  hotelId: string;
  accountDisplayName: string;
  accountHolderName: string;
  bankName: string;
  branchName: string | null;
  accountNumber: string;
  ifscCode: string;
  accountType: string;
  upiId: string | null;
  paymentPayeeName: string | null;
  isDefaultForInvoice: boolean;
  includeBankDetailsOnInvoice: boolean;
  includeUpiQrCodeOnInvoice: boolean;
  effectiveFrom: string;
  effectiveTo: string | null;
}

export interface TenantResponse extends Audited {
  id: string;
  tenantCode: string;
  tenantType: string;
  legalName: string;
  displayName: string;
  contactPersonName: string | null;
  billingAddressLine1: string;
  billingAddressLine2: string | null;
  city: string;
  state: string;
  stateCode: string;
  country: string;
  postalCode: string;
  primaryPhone: string;
  alternatePhone: string | null;
  primaryEmail: string;
  ccEmailAddresses: string | null;
  gstNumber: string | null;
  panNumber: string | null;
  taxRegistrationStatus: string;
  isIgstApplicable: boolean;
  tdsApplicable: boolean;
  defaultTdsRate: number | null;
  existingTenantBeforeSystem: boolean;
  originalRentalStartDate: string | null;
  migrationRemarks: string | null;
  activeAgreementCount: number;
  createdBy: string | null;
  updatedBy: string | null;
}

export interface RentalAgreementResponse extends Audited {
  id: string;
  hotelId: string;
  hotelName: string;
  hotelStateCode: string;
  tenantId: string;
  tenantName: string;
  tenantStateCode: string;
  tenantIsIgstApplicable: boolean;
  agreementNumber: string;
  rentalLocationName: string;
  shopOrUnitNumber: string;
  floor: string | null;
  usageDescription: string | null;
  areaInSquareFeet: number;
  agreementStartDate: string;
  agreementEndDate: string | null;
  billingStartDate: string;
  lockInPeriodMonths: number;
  noticePeriodMonths: number;
  securityDepositAmount: number;
  advancePaymentAmount: number;
  monthlyRentAmount: number;
  paymentDueDay: number | null;
  interestApplicable: boolean;
  interestRate: number | null;
  rentEscalationApplicable: boolean;
  escalationPercentage: number | null;
  escalationFrequencyMonths: number | null;
  nextEscalationDate: string | null;
  isAutoInvoiceEnabled: boolean;
  isUnitExclusive: boolean;
  terminationDate: string | null;
  terminationReason: string | null;
  remarks: string | null;
  hasDocument: boolean;
  overlapOverrideReason: string | null;
  renewedFromAgreementId: string | null;
  taxModeWarning: string | null;
}

export interface OpeningBalanceResponse {
  id: string;
  hotelId: string;
  tenantId: string;
  tenantName: string;
  rentalAgreementId: string | null;
  asOfDate: string;
  amount: number;
  reference: string | null;
  remarks: string | null;
  createdAt: string;
  createdBy: string | null;
}

export interface ChargeTypeResponse {
  id: string;
  code: string;
  name: string;
  description: string | null;
  calculationMethod: string;
  invoiceMode: string;
  invoiceCategory: string;
  taxApplicable: boolean;
  defaultCgstRate: number;
  defaultSgstRate: number;
  defaultIgstRate: number;
  sacCode: string | null;
  requiresMonthlyManualEntry: boolean;
  displayOrder: number;
  isSystem: boolean;
  isActive: boolean;
  rowVersion: number;
}

export interface ChargeConfigurationResponse {
  id: string;
  rentalAgreementId: string;
  agreementNumber: string;
  chargeTypeId: string;
  chargeTypeCode: string;
  chargeTypeName: string;
  calculationMethod: string;
  billingFrequency: string;
  fixedAmount: number | null;
  ratePerSquareFoot: number | null;
  areaInSquareFeet: number | null;
  minimumCharge: number | null;
  taxApplicable: boolean;
  cgstRate: number;
  sgstRate: number;
  igstRate: number;
  invoiceMode: string;
  effectiveFrom: string;
  effectiveTo: string | null;
  isAutoBillEnabled: boolean;
  lineDescription: string | null;
  isActive: boolean;
  rowVersion: number;
}

export interface ChargePreviewResponse {
  taxMode: string;
  quantity: number;
  unit: string;
  rate: number;
  taxableAmount: number;
  cgstRate: number;
  cgstAmount: number;
  sgstRate: number;
  sgstAmount: number;
  igstRate: number;
  igstAmount: number;
  totalAmount: number;
  note: string | null;
}

export interface ElectricityEntryResponse {
  id: string;
  hotelId: string;
  tenantId: string;
  tenantName: string;
  rentalAgreementId: string;
  agreementNumber: string;
  shopOrUnitNumber: string;
  chargeTypeId: string;
  chargeTypeName: string;
  billingYear: number;
  billingMonth: number;
  previousMeterReading: number | null;
  currentMeterReading: number | null;
  unitsConsumed: number | null;
  ratePerUnit: number | null;
  fixedCharge: number | null;
  manualTaxableAmount: number;
  sourceBillNumber: string | null;
  sourceBillDate: string | null;
  hasSourceDocument: boolean;
  entryStatus: string;
  remarks: string | null;
  skipReason: string | null;
  enteredAt: string | null;
  enteredBy: string | null;
  approvedAt: string | null;
  approvedBy: string | null;
  invoiceId: string | null;
}

export interface ElectricityWorkspaceRow {
  hotelId: string;
  tenantId: string;
  tenantName: string;
  rentalAgreementId: string;
  agreementNumber: string;
  shopOrUnitNumber: string;
  chargeTypeId: string;
  chargeTypeName: string;
  status: string;
  configurationIssue: string | null;
  lastMonthReading: number | null;
  entry: ElectricityEntryResponse | null;
}

export interface ElectricitySummary {
  required: number;
  completed: number;
  pending: number;
  entered: number;
  approved: number;
  skipped: number;
  invalid: number;
}

export interface ElectricityWorkspaceResponse {
  billingYear: number;
  billingMonth: number;
  summary: ElectricitySummary;
  rows: ElectricityWorkspaceRow[];
}

export interface SettingResponse {
  key: string;
  value: string;
  description: string | null;
  allowedValues: string[] | null;
  updatedAt: string | null;
  updatedBy: string | null;
}

export interface InvoiceSummaryResponse {
  id: string;
  invoiceNumber: string;
  invoiceCategory: string;
  hotelId: string;
  hotelName: string;
  tenantId: string;
  tenantName: string;
  rentalAgreementId: string | null;
  agreementNumber: string | null;
  billingYear: number;
  billingMonth: number;
  invoiceDate: string;
  dueDate: string;
  taxMode: string;
  taxableAmount: number;
  taxAmount: number;
  totalAmount: number;
  amountPaid: number;
  balanceAmount: number;
  invoiceStatus: string;
  hasPdf: boolean;
  sentAt: string | null;
  schedulerExecutionId: string | null;
  createdAt: string;
}

export interface InvoiceLineResponse {
  id: string;
  chargeTypeId: string | null;
  description: string;
  sacCode: string | null;
  quantity: number;
  unit: string;
  rate: number;
  taxableAmount: number;
  cgstRate: number;
  cgstAmount: number;
  sgstRate: number;
  sgstAmount: number;
  igstRate: number;
  igstAmount: number;
  totalAmount: number;
  displayOrder: number;
}

export interface InvoicePaymentResponse {
  id: string;
  paymentDate: string;
  amount: number;
  paymentMode: string;
  reference: string | null;
  remarks: string | null;
  createdAt: string;
  createdBy: string | null;
}

export interface InvoiceDetailResponse {
  summary: InvoiceSummaryResponse;
  financialYear: string;
  billingPeriodStart: string;
  billingPeriodEnd: string;
  placeOfSupply: string;
  hotelGstNumber: string;
  hotelPanNumber: string;
  tenantGstNumber: string | null;
  tenantPanNumber: string | null;
  cgstAmount: number;
  sgstAmount: number;
  igstAmount: number;
  roundingAdjustment: number;
  creditsApplied: number;
  amountInWords: string;
  approvedBy: string | null;
  approvedAt: string | null;
  cancelledAt: string | null;
  cancelledBy: string | null;
  cancellationReason: string | null;
  replacesInvoiceId: string | null;
  replacedByInvoiceId: string | null;
  originalInvoiceId: string | null;
  pdfChecksum: string | null;
  lines: InvoiceLineResponse[];
  payments: InvoicePaymentResponse[];
  relatedNotes: InvoiceSummaryResponse[];
}

export interface InvoiceSequenceResponse {
  id: string;
  hotelId: string;
  hotelName: string;
  invoiceCategory: string;
  prefix: string;
  financialYear: string;
  nextNumber: number;
  paddingLength: number;
  separator: string;
  isActive: boolean;
  nextInvoiceNumberPreview: string;
  rowVersion: number;
}

export interface BillingPreviewLine {
  description: string;
  quantity: number;
  unit: string;
  rate: number;
  taxableAmount: number;
  cgstAmount: number;
  sgstAmount: number;
  igstAmount: number;
  totalAmount: number;
}

export interface BillingPreviewItem {
  hotelId: string;
  hotelName: string;
  tenantId: string;
  tenantName: string;
  rentalAgreementId: string;
  agreementNumber: string;
  invoiceCategory: string;
  chargeDescription: string;
  status: string;
  message: string | null;
  existingInvoiceNumber: string | null;
  taxMode: string;
  taxableAmount: number;
  taxAmount: number;
  totalAmount: number;
  lines: BillingPreviewLine[];
}

export interface BillingPreviewResponse {
  billingYear: number;
  billingMonth: number;
  readyCount: number;
  alreadyInvoicedCount: number;
  skippedCount: number;
  heldCount: number;
  errorCount: number;
  totalTaxableAmount: number;
  totalTaxAmount: number;
  totalAmount: number;
  warnings: string[];
  items: BillingPreviewItem[];
}

export interface ExecutionItemResponse {
  id: string;
  hotelId: string | null;
  tenantId: string | null;
  tenantName: string | null;
  rentalAgreementId: string | null;
  agreementNumber: string | null;
  chargeDescription: string | null;
  status: string;
  invoiceId: string | null;
  invoiceNumber: string | null;
  message: string | null;
  createdAt: string;
}

export interface ExecutionResponse {
  id: string;
  jobName: string;
  scheduledFireTime: string | null;
  actualStartTime: string;
  completionTime: string | null;
  billingYear: number | null;
  billingMonth: number | null;
  hotelId: string | null;
  status: string;
  totalTenants: number;
  successfulTenants: number;
  failedTenants: number;
  skippedTenants: number;
  totalInvoices: number;
  totalEmails: number;
  errorSummary: string | null;
  triggeredBy: string;
  triggeredByUserId: string | null;
  triggeredByUserName: string | null;
  items: ExecutionItemResponse[] | null;
}

export interface SchedulerConfigurationResponse {
  id: string;
  jobName: string;
  displayName: string;
  description: string | null;
  scheduleType: string;
  dayOfMonth: number | null;
  timeOfDay: string | null;
  intervalMinutes: number | null;
  timeZoneId: string;
  isEnabled: boolean;
  lastRunAt: string | null;
  nextRunAt: string | null;
  lastStatus: string | null;
  lastMessage: string | null;
  updatedAt: string | null;
  updatedBy: string | null;
}

export interface SchedulerStatusResponse {
  workerOnline: boolean;
  lastHeartbeatAt: string | null;
  workerMachine: string | null;
  nextMonthlyRunAt: string | null;
  currentMonthBillingStatus: string | null;
  currentMonthExecutionId: string | null;
  warnings: string[];
}

export interface EmailOutboxSummaryResponse {
  id: string;
  hotelId: string | null;
  tenantId: string | null;
  invoiceId: string | null;
  invoiceNumber: string | null;
  purpose: string;
  recipientEmail: string;
  ccAddresses: string | null;
  subject: string;
  hasAttachment: boolean;
  status: string;
  attemptCount: number;
  maxAttempts: number;
  nextAttemptAt: string;
  lastAttemptAt: string | null;
  sentAt: string | null;
  lastErrorCode: string | null;
  sanitizedLastError: string | null;
  resendOfId: string | null;
  createdAt: string;
  createdBy: string | null;
}

export interface EmailAttemptResponse {
  id: string;
  attemptNumber: number;
  attemptedAt: string;
  succeeded: boolean;
  errorCode: string | null;
  sanitizedError: string | null;
  providerMessageId: string | null;
  durationMilliseconds: number;
  triggeredBy: string;
}

export interface EmailOutboxDetailResponse {
  summary: EmailOutboxSummaryResponse;
  replyToEmail: string | null;
  gmailMessageId: string | null;
  attempts: EmailAttemptResponse[];
}

export interface EmailPreviewResponse {
  subject: string;
  htmlBody: string;
  textBody: string;
  recipientEmail: string | null;
  ccAddresses: string | null;
  attachmentFileName: string | null;
}

export interface EmailTemplateResponse {
  id: string;
  code: string;
  name: string;
  description: string | null;
  subjectTemplate: string;
  htmlBodyTemplate: string;
  textBodyTemplate: string;
  placeholders: string[];
  updatedAt: string | null;
  updatedBy: string | null;
  rowVersion: number;
}

export interface EmailSettingsResponse {
  provider: string;
  host: string | null;
  port: number | null;
  useStartTls: boolean;
  username: string | null;
  passwordConfigured: boolean;
  senderEmail: string | null;
  senderDisplayName: string | null;
  replyToEmail: string | null;
  timeoutSeconds: number;
  maximumRetryCount: number;
  maxAttachmentBytes: number;
  pickupDirectory: string | null;
}

export interface EmailTestResult {
  succeeded: boolean;
  message: string;
  messageId: string | null;
}

export type ReportColumnType = 'Text' | 'Money' | 'Number' | 'Date' | 'DateTime' | 'Status';

export interface ReportColumn {
  key: string;
  title: string;
  type: ReportColumnType;
  total: boolean;
  inPdf: boolean;
}

export interface ReportDefinition {
  code: string;
  title: string;
  description: string;
  category: string;
  filters: string[];
  statusOptions: string[];
}

export interface ReportResult {
  code: string;
  title: string;
  subtitle: string;
  columns: ReportColumn[];
  rows: Record<string, unknown>[];
  totals: Record<string, number>;
  rowCount: number;
  truncated: boolean;
  generatedAt: string;
}

export interface DashboardExecution {
  id: string;
  jobName: string;
  status: string;
  startedAt: string;
  billingYear: number | null;
  billingMonth: number | null;
  totalInvoices: number;
}

export interface DashboardTrendPoint {
  year: number;
  month: number;
  invoiced: number;
  collected: number;
}

export interface DashboardResponse {
  billingYear: number;
  billingMonth: number;
  activeHotels: number;
  activeTenants: number;
  activeAgreements: number;
  invoiceCount: number;
  awaitingEmailCount: number;
  sentCount: number;
  failedEmails: number;
  pendingElectricity: number;
  monthlyTaxableAmount: number;
  monthlyTaxAmount: number;
  monthlyInvoiceTotal: number;
  collectedThisMonth: number;
  outstandingAmount: number;
  outstandingCount: number;
  overdueAmount: number;
  overdueCount: number;
  workerOnline: boolean;
  nextScheduledRun: string | null;
  lastExecution: DashboardExecution | null;
  trend: DashboardTrendPoint[];
  warnings: string[];
}
