import { FormGroup } from '@angular/forms';
import {
  BANK_ACCOUNT_TYPES,
  BILLING_FREQUENCIES,
  CALCULATION_METHODS,
  CHARGE_INVOICE_CATEGORIES,
  FieldOption,
  GSTIN_PATTERN,
  IFSC_PATTERN,
  INVOICE_MODES,
  PAN_PATTERN,
  PIN_PATTERN,
  STATE_OPTIONS,
  TAX_REGISTRATION_STATUSES,
  TENANT_TYPES,
  stateName,
} from '../../core/constants';
import { ChargeTypeResponse } from '../../core/models';
import { FieldDef } from '../../shared/entity-form';

/** Selecting a GST state code fills in the state name. */
function fillStateName(target: string) {
  return (value: unknown, form: FormGroup) => {
    const name = stateName(value);
    if (name) {
      form.get(target)?.setValue(name);
    }
  };
}

const rate = (key: string, label: string): FieldDef => ({ key, label, type: 'number', required: true, min: 0, max: 50 });

export const HOTEL_FIELDS: FieldDef[] = [
  { key: 'hotelCode', label: 'Hotel code', required: true, maxLength: 20, uppercase: true, section: 'Identity' },
  { key: 'legalName', label: 'Legal name', required: true, maxLength: 200 },
  { key: 'displayName', label: 'Display name', required: true, maxLength: 150 },
  { key: 'gstNumber', label: 'GSTIN', required: true, uppercase: true, pattern: GSTIN_PATTERN, patternMessage: 'Enter a valid 15-character GSTIN.' },
  { key: 'panNumber', label: 'PAN', required: true, uppercase: true, pattern: PAN_PATTERN, patternMessage: 'Format: ABCDE1234F' },
  { key: 'cinNumber', label: 'CIN', uppercase: true, maxLength: 21 },
  { key: 'addressLine1', label: 'Address line 1', required: true, wide: true, section: 'Address' },
  { key: 'addressLine2', label: 'Address line 2', wide: true },
  { key: 'landmark', label: 'Landmark' },
  { key: 'city', label: 'City', required: true },
  { key: 'district', label: 'District' },
  { key: 'stateCode', label: 'GST state', type: 'select', required: true, options: STATE_OPTIONS, onChange: fillStateName('state') },
  { key: 'state', label: 'State name', required: true },
  { key: 'postalCode', label: 'PIN code', required: true, pattern: PIN_PATTERN, patternMessage: 'Enter a 6-digit PIN code.' },
  { key: 'country', label: 'Country', required: true },
  { key: 'phoneNumber', label: 'Phone', required: true, section: 'Contact' },
  { key: 'alternatePhoneNumber', label: 'Alternate phone' },
  { key: 'emailAddress', label: 'Email', type: 'email', required: true, hint: 'Receives reminders and is the invoice reply-to address.' },
  { key: 'website', label: 'Website' },
  { key: 'authorizedSignatoryName', label: 'Authorised signatory', required: true },
  { key: 'defaultPaymentDueDay', label: 'Payment due day of month', type: 'number', required: true, min: 1, max: 31, section: 'Billing defaults' },
  { key: 'financialYearStartMonth', label: 'Financial year start month', type: 'number', required: true, min: 1, max: 12 },
  { key: 'defaultTimeZone', label: 'Time zone', required: true },
  { key: 'defaultCurrency', label: 'Currency', disabled: true },
  rate('defaultCgstRate', 'Default CGST %'),
  rate('defaultSgstRate', 'Default SGST %'),
  rate('defaultIgstRate', 'Default IGST %'),
  { key: 'isUpiEnabled', label: 'Allow UPI QR codes on invoices', type: 'checkbox' },
  { key: 'invoiceTerms', label: 'Invoice terms', type: 'textarea', maxLength: 2000 },
  { key: 'paymentInstructions', label: 'Payment instructions', type: 'textarea', maxLength: 2000 },
];

export const NEW_HOTEL = {
  country: 'India',
  defaultCurrency: 'INR',
  defaultTimeZone: 'Asia/Kolkata',
  financialYearStartMonth: 4,
  defaultPaymentDueDay: 10,
  defaultCgstRate: 9,
  defaultSgstRate: 9,
  defaultIgstRate: 18,
  isUpiEnabled: true,
};

export const BANK_ACCOUNT_FIELDS: FieldDef[] = [
  { key: 'accountDisplayName', label: 'Display name', required: true },
  { key: 'accountHolderName', label: 'Account holder', required: true },
  { key: 'bankName', label: 'Bank', required: true },
  { key: 'branchName', label: 'Branch' },
  { key: 'accountNumber', label: 'Account number', required: true },
  { key: 'ifscCode', label: 'IFSC', required: true, uppercase: true, pattern: IFSC_PATTERN, patternMessage: 'Format: ABCD0123456' },
  { key: 'accountType', label: 'Account type', type: 'select', required: true, options: BANK_ACCOUNT_TYPES },
  { key: 'upiId', label: 'UPI ID', hint: 'For example hotel@okaxis' },
  { key: 'paymentPayeeName', label: 'UPI payee name' },
  { key: 'effectiveFrom', label: 'Effective from', type: 'date', required: true },
  { key: 'effectiveTo', label: 'Effective to', type: 'date' },
  { key: 'isDefaultForInvoice', label: 'Default account for invoices', type: 'checkbox' },
  { key: 'includeBankDetailsOnInvoice', label: 'Print bank details on invoices', type: 'checkbox' },
  { key: 'includeUpiQrCodeOnInvoice', label: 'Print UPI QR code on invoices', type: 'checkbox' },
];

export const TENANT_FIELDS: FieldDef[] = [
  { key: 'tenantCode', label: 'Tenant code', required: true, maxLength: 20, uppercase: true, section: 'Identity' },
  { key: 'tenantType', label: 'Type', type: 'select', required: true, options: TENANT_TYPES },
  { key: 'legalName', label: 'Legal name', required: true, maxLength: 200 },
  { key: 'displayName', label: 'Display name', required: true, maxLength: 150 },
  { key: 'contactPersonName', label: 'Contact person' },
  { key: 'taxRegistrationStatus', label: 'GST registration', type: 'select', required: true, options: TAX_REGISTRATION_STATUSES },
  { key: 'gstNumber', label: 'GSTIN', uppercase: true, pattern: GSTIN_PATTERN, patternMessage: 'Enter a valid 15-character GSTIN.', hint: 'Required for registered tenants.' },
  { key: 'panNumber', label: 'PAN', uppercase: true, pattern: PAN_PATTERN, patternMessage: 'Format: ABCDE1234F' },
  { key: 'isIgstApplicable', label: 'Inter-state supply (charge IGST)', type: 'checkbox' },
  { key: 'billingAddressLine1', label: 'Billing address line 1', required: true, wide: true, section: 'Billing address' },
  { key: 'billingAddressLine2', label: 'Billing address line 2', wide: true },
  { key: 'city', label: 'City', required: true },
  { key: 'stateCode', label: 'GST state', type: 'select', required: true, options: STATE_OPTIONS, onChange: fillStateName('state') },
  { key: 'state', label: 'State name', required: true },
  { key: 'postalCode', label: 'PIN code', required: true },
  { key: 'country', label: 'Country', required: true },
  { key: 'primaryEmail', label: 'Invoice email', type: 'email', required: true, section: 'Contact' },
  { key: 'ccEmailAddresses', label: 'CC emails', hint: 'Separate addresses with ; or ,', wide: true },
  { key: 'primaryPhone', label: 'Phone', required: true },
  { key: 'alternatePhone', label: 'Alternate phone' },
  { key: 'tdsApplicable', label: 'Tenant deducts TDS', type: 'checkbox', section: 'Tax and history' },
  { key: 'defaultTdsRate', label: 'TDS rate %', type: 'number', min: 0, max: 30 },
  { key: 'existingTenantBeforeSystem', label: 'Tenant existed before this system', type: 'checkbox' },
  { key: 'originalRentalStartDate', label: 'Original rental start', type: 'date' },
  { key: 'migrationRemarks', label: 'Migration remarks', type: 'textarea', maxLength: 1000 },
];

export const NEW_TENANT = { tenantType: 'Company', taxRegistrationStatus: 'Registered', country: 'India' };

export function agreementFields(hotels: FieldOption[], tenants: FieldOption[], editing: boolean): FieldDef[] {
  return [
    { key: 'hotelId', label: 'Hotel', type: 'select', required: true, options: hotels, disabled: editing, section: 'Parties' },
    { key: 'tenantId', label: 'Tenant', type: 'select', required: true, options: tenants, disabled: editing },
    { key: 'agreementNumber', label: 'Agreement number', required: true, maxLength: 50, uppercase: true },
    { key: 'rentalLocationName', label: 'Location', required: true, section: 'Premises' },
    { key: 'shopOrUnitNumber', label: 'Shop / unit number', required: true },
    { key: 'floor', label: 'Floor' },
    { key: 'areaInSquareFeet', label: 'Area (sq. ft.)', type: 'number', required: true, min: 0 },
    { key: 'usageDescription', label: 'Usage', wide: true },
    { key: 'isUnitExclusive', label: 'Unit is exclusive (no overlapping agreements)', type: 'checkbox' },
    { key: 'agreementStartDate', label: 'Agreement start', type: 'date', required: true, section: 'Term' },
    { key: 'agreementEndDate', label: 'Agreement end', type: 'date' },
    { key: 'billingStartDate', label: 'Billing starts', type: 'date', required: true, hint: 'No invoices are raised for earlier months.' },
    { key: 'lockInPeriodMonths', label: 'Lock-in (months)', type: 'number', min: 0 },
    { key: 'noticePeriodMonths', label: 'Notice period (months)', type: 'number', min: 0 },
    { key: 'paymentDueDay', label: 'Payment due day', type: 'number', min: 1, max: 31, hint: 'Blank uses the hotel default.' },
    { key: 'monthlyRentAmount', label: 'Monthly rent (₹)', type: 'number', required: true, min: 0, section: 'Money' },
    { key: 'securityDepositAmount', label: 'Security deposit (₹)', type: 'number', min: 0 },
    { key: 'advancePaymentAmount', label: 'Advance paid (₹)', type: 'number', min: 0 },
    { key: 'interestApplicable', label: 'Interest on late payment', type: 'checkbox' },
    { key: 'interestRate', label: 'Interest rate % p.a.', type: 'number', min: 0 },
    { key: 'rentEscalationApplicable', label: 'Rent escalation applies', type: 'checkbox' },
    { key: 'escalationPercentage', label: 'Escalation %', type: 'number', min: 0 },
    { key: 'escalationFrequencyMonths', label: 'Escalation every (months)', type: 'number', min: 1 },
    { key: 'nextEscalationDate', label: 'Next escalation', type: 'date' },
    { key: 'isAutoInvoiceEnabled', label: 'Generate invoices automatically', type: 'checkbox', section: 'Other' },
    { key: 'remarks', label: 'Remarks', type: 'textarea', maxLength: 2000 },
    { key: 'overrideOverlap', label: 'Allow an overlapping exclusive agreement (administrators)', type: 'checkbox' },
    { key: 'overlapOverrideReason', label: 'Reason for allowing the overlap', wide: true },
  ];
}

export const NEW_AGREEMENT = { isAutoInvoiceEnabled: true, isUnitExclusive: true, lockInPeriodMonths: 0, noticePeriodMonths: 0, securityDepositAmount: 0, advancePaymentAmount: 0 };

export const CHARGE_TYPE_FIELDS: FieldDef[] = [
  { key: 'code', label: 'Code', required: true, maxLength: 20, uppercase: true },
  { key: 'name', label: 'Name', required: true, maxLength: 100 },
  { key: 'calculationMethod', label: 'Calculation', type: 'select', required: true, options: CALCULATION_METHODS },
  { key: 'invoiceCategory', label: 'Invoice category', type: 'select', required: true, options: CHARGE_INVOICE_CATEGORIES },
  { key: 'invoiceMode', label: 'Invoice mode', type: 'select', required: true, options: INVOICE_MODES },
  { key: 'sacCode', label: 'SAC code', maxLength: 10 },
  { key: 'taxApplicable', label: 'GST applies', type: 'checkbox' },
  rate('defaultCgstRate', 'Default CGST %'),
  rate('defaultSgstRate', 'Default SGST %'),
  rate('defaultIgstRate', 'Default IGST %'),
  { key: 'displayOrder', label: 'Display order', type: 'number', min: 0 },
  { key: 'requiresMonthlyManualEntry', label: 'Needs a monthly entry (e.g. electricity)', type: 'checkbox' },
  { key: 'description', label: 'Description', type: 'textarea', maxLength: 500 },
];

export const NEW_CHARGE_TYPE = {
  calculationMethod: 'FixedMonthlyAmount',
  invoiceMode: 'SeparateInvoice',
  invoiceCategory: 'OtherCharges',
  taxApplicable: true,
  defaultCgstRate: 9,
  defaultSgstRate: 9,
  defaultIgstRate: 18,
  displayOrder: 100,
};

export function chargeConfigurationFields(chargeTypes: ChargeTypeResponse[]): FieldDef[] {
  const applyDefaults = (value: unknown, form: FormGroup) => {
    const type = chargeTypes.find((item) => item.id === value);
    if (type) {
      form.patchValue({
        cgstRate: type.defaultCgstRate,
        sgstRate: type.defaultSgstRate,
        igstRate: type.defaultIgstRate,
        taxApplicable: type.taxApplicable,
        invoiceMode: type.invoiceMode,
      });
    }
  };
  return [
    {
      key: 'chargeTypeId',
      label: 'Charge',
      type: 'select',
      required: true,
      options: chargeTypes.map((type) => ({ value: type.id, label: `${type.name} (${type.code}) - ${type.calculationMethod}` })),
      onChange: applyDefaults,
      wide: true,
    },
    { key: 'billingFrequency', label: 'Frequency', type: 'select', required: true, options: BILLING_FREQUENCIES },
    { key: 'invoiceMode', label: 'Invoice mode', type: 'select', required: true, options: INVOICE_MODES },
    { key: 'fixedAmount', label: 'Fixed amount (₹)', type: 'number', min: 0, hint: 'Fixed monthly charges.' },
    { key: 'ratePerSquareFoot', label: 'Rate per sq. ft. (₹)', type: 'number', min: 0, hint: 'Area-based charges.' },
    { key: 'areaInSquareFeet', label: 'Area (sq. ft.)', type: 'number', min: 0, hint: 'Blank uses the agreement area.' },
    { key: 'minimumCharge', label: 'Minimum charge (₹)', type: 'number', min: 0 },
    { key: 'taxApplicable', label: 'GST applies', type: 'checkbox' },
    rate('cgstRate', 'CGST %'),
    rate('sgstRate', 'SGST %'),
    rate('igstRate', 'IGST %'),
    { key: 'effectiveFrom', label: 'Effective from', type: 'date', required: true },
    { key: 'effectiveTo', label: 'Effective to', type: 'date' },
    { key: 'isAutoBillEnabled', label: 'Bill automatically', type: 'checkbox' },
    { key: 'lineDescription', label: 'Invoice line text', wide: true, hint: 'Blank uses the charge name.' },
  ];
}

export const OPENING_BALANCE_FIELDS = (hotels: FieldOption[], agreements: FieldOption[]): FieldDef[] => [
  { key: 'hotelId', label: 'Hotel', type: 'select', required: true, options: hotels },
  { key: 'rentalAgreementId', label: 'Agreement', type: 'select', options: agreements },
  { key: 'asOfDate', label: 'As of date', type: 'date', required: true },
  { key: 'amount', label: 'Amount (₹)', type: 'number', required: true, hint: 'Positive = tenant owes; negative = advance/credit.' },
  { key: 'reference', label: 'Reference' },
  { key: 'remarks', label: 'Remarks', type: 'textarea', maxLength: 500 },
];
