import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormArray, FormControl, FormGroup, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { Observable } from 'rxjs';
import { Api, openFile, saveFile } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { FieldOption, INVOICE_CATEGORIES, INVOICE_STATUSES, MONTH_OPTIONS, PAYMENT_MODES, Permissions, VOID_INVOICE_STATUSES } from '../../core/constants';
import { InrPipe, PeriodPipe, WordsPipe, todayIso } from '../../core/format';
import { Lookups } from '../../core/lookups';
import { EmailOutboxSummaryResponse, InvoiceDetailResponse, InvoiceSummaryResponse, PagedResult } from '../../core/models';
import { Notify, describeError } from '../../core/notify';
import { Dialogs } from '../../shared/dialogs';
import { PagedList, StatusChip } from '../../shared/list';
import { Loading, Pager } from '../../shared/pager';
import { EmailDetailDialog } from '../operations/email-detail';

const FILTER_KEYS = ['hotelId', 'tenantId', 'rentalAgreementId', 'invoiceStatus', 'invoiceCategory', 'billingYear', 'billingMonth', 'schedulerExecutionId', 'outstandingOnly', 'search'];

@Component({
  selector: 'app-invoice-list',
  imports: [FormsModule, DatePipe, MatButtonModule, MatIconModule, MatCheckboxModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatTableModule, StatusChip, Pager, Loading, InrPipe, PeriodPipe, WordsPipe],
  template: `
    <div class="page-header">
      <h1>Invoices</h1>
    </div>
    <div class="filters">
      <mat-form-field>
        <mat-label>Search</mat-label>
        <mat-icon matPrefix svgIcon="search" />
        <input matInput [(ngModel)]="filters['search']" (keyup.enter)="apply()" placeholder="Invoice number or tenant" />
      </mat-form-field>
      <mat-form-field>
        <mat-label>Hotel</mat-label>
        <mat-select [(ngModel)]="filters['hotelId']" (selectionChange)="apply()">
          <mat-option [value]="null">All hotels</mat-option>
          @for (hotel of hotels(); track hotel.value) {
            <mat-option [value]="hotel.value">{{ hotel.label }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field>
        <mat-label>Status</mat-label>
        <mat-select [(ngModel)]="filters['invoiceStatus']" (selectionChange)="apply()">
          <mat-option [value]="null">All</mat-option>
          @for (status of statuses; track status) {
            <mat-option [value]="status">{{ status | words }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field>
        <mat-label>Category</mat-label>
        <mat-select [(ngModel)]="filters['invoiceCategory']" (selectionChange)="apply()">
          <mat-option [value]="null">All</mat-option>
          @for (category of categories; track category) {
            <mat-option [value]="category">{{ category | words }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field class="narrow">
        <mat-label>Month</mat-label>
        <mat-select [(ngModel)]="filters['billingMonth']" (selectionChange)="apply()">
          <mat-option [value]="null">Any</mat-option>
          @for (option of months; track option.value) {
            <mat-option [value]="option.value">{{ option.label }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field class="narrow">
        <mat-label>Year</mat-label>
        <input matInput type="number" [(ngModel)]="filters['billingYear']" (change)="apply()" />
      </mat-form-field>
      <mat-checkbox [(ngModel)]="filters['outstandingOnly']" (change)="apply()">Unpaid only</mat-checkbox>
      <button mat-stroked-button type="button" (click)="apply()">Search</button>
      <button mat-button type="button" (click)="clear()">Clear</button>
    </div>
    @if (filters['tenantId'] || filters['rentalAgreementId'] || filters['schedulerExecutionId']) {
      <p class="info-banner">Showing invoices for a selected {{ filters['schedulerExecutionId'] ? 'billing run' : filters['rentalAgreementId'] ? 'agreement' : 'tenant' }}. <a href="" (click)="$event.preventDefault(); clear()">Show all</a></p>
    }
    <app-loading [active]="list.loading()" />
    <div class="table-wrap">
      <table mat-table [dataSource]="list.result().items">
        <ng-container matColumnDef="invoiceNumber">
          <th mat-header-cell *matHeaderCellDef>Invoice</th>
          <td mat-cell *matCellDef="let i">{{ i.invoiceNumber }}<br /><small class="muted">{{ i.invoiceCategory | words }}</small></td>
        </ng-container>
        <ng-container matColumnDef="date">
          <th mat-header-cell *matHeaderCellDef>Date / due</th>
          <td mat-cell *matCellDef="let i">{{ i.invoiceDate | date: 'dd-MMM-yyyy' }}<br /><small class="muted">Due {{ i.dueDate | date: 'dd-MMM-yyyy' }}</small></td>
        </ng-container>
        <ng-container matColumnDef="tenant">
          <th mat-header-cell *matHeaderCellDef>Tenant</th>
          <td mat-cell *matCellDef="let i">{{ i.tenantName }}<br /><small class="muted">{{ i.hotelName }} · {{ i.agreementNumber }}</small></td>
        </ng-container>
        <ng-container matColumnDef="period">
          <th mat-header-cell *matHeaderCellDef>Month</th>
          <td mat-cell *matCellDef="let i">{{ i.billingYear | period: i.billingMonth }}</td>
        </ng-container>
        <ng-container matColumnDef="total">
          <th mat-header-cell *matHeaderCellDef class="num">Total</th>
          <td mat-cell *matCellDef="let i" class="num">{{ i.totalAmount | inr }}</td>
        </ng-container>
        <ng-container matColumnDef="balance">
          <th mat-header-cell *matHeaderCellDef class="num">Balance</th>
          <td mat-cell *matCellDef="let i" class="num">{{ i.balanceAmount | inr }}</td>
        </ng-container>
        <ng-container matColumnDef="status">
          <th mat-header-cell *matHeaderCellDef>Status</th>
          <td mat-cell *matCellDef="let i"><app-status [value]="i.invoiceStatus" /></td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns" class="clickable" (click)="open(row)"></tr>
        <tr class="mat-row" *matNoDataRow>
          <td class="mat-cell empty" [attr.colspan]="columns.length">No invoices match these filters.</td>
        </tr>
      </table>
    </div>
    <app-pager [list]="list" />
  `,
})
export class InvoiceListPage implements OnInit {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly lookups = inject(Lookups);
  readonly statuses = INVOICE_STATUSES;
  readonly categories = INVOICE_CATEGORIES;
  readonly months = MONTH_OPTIONS;
  readonly hotels = signal<FieldOption[]>([]);
  readonly list = new PagedList<InvoiceSummaryResponse>('invoices');
  readonly columns = ['invoiceNumber', 'date', 'tenant', 'period', 'total', 'balance', 'status'];
  filters: Record<string, unknown> = {};

  ngOnInit(): void {
    this.lookups.hotels(false).subscribe((hotels) => this.hotels.set(hotels));
    const params = this.route.snapshot.queryParamMap;
    for (const key of FILTER_KEYS) {
      const value = params.get(key);
      if (value !== null) {
        this.filters[key] = ['billingYear', 'billingMonth'].includes(key) ? Number(value) : key === 'outstandingOnly' ? value === 'true' : value;
      }
    }
    this.list.search(this.filters);
  }

  apply(): void {
    const query = Object.fromEntries(Object.entries(this.filters).filter(([, value]) => value !== null && value !== '' && value !== false));
    void this.router.navigate([], { queryParams: query, replaceUrl: true });
    this.list.search(this.filters);
  }

  clear(): void {
    this.filters = {};
    this.apply();
  }

  open(invoice: InvoiceSummaryResponse): void {
    void this.router.navigate(['/invoices', invoice.id]);
  }
}

interface NoteDialogData {
  invoice: InvoiceSummaryResponse;
  save: (value: unknown) => Observable<InvoiceDetailResponse>;
}

@Component({
  selector: 'app-note-dialog',
  imports: [ReactiveFormsModule, MatDialogModule, MatButtonModule, MatFormFieldModule, MatInputModule, MatSelectModule],
  template: `
    <h2 mat-dialog-title>Credit or debit note for {{ data.invoice.invoiceNumber }}</h2>
    <mat-dialog-content>
      <p class="muted">The note gets its own number and PDF. Tax follows the original invoice (CGST+SGST or IGST).</p>
      <form [formGroup]="form" class="form-grid">
        <mat-form-field>
          <mat-label>Note type</mat-label>
          <mat-select formControlName="category">
            <mat-option value="CreditNote">Credit note (reduce amount due)</mat-option>
            <mat-option value="DebitNote">Debit note (increase amount due)</mat-option>
          </mat-select>
        </mat-form-field>
        <mat-form-field class="wide">
          <mat-label>Reason</mat-label>
          <input matInput formControlName="reason" maxlength="500" />
        </mat-form-field>
        <div formArrayName="lines" class="wide">
          @for (line of lines.controls; track $index) {
            <div class="line-row" [formGroupName]="$index">
              <mat-form-field class="grow">
                <mat-label>Description</mat-label>
                <input matInput formControlName="description" maxlength="200" />
              </mat-form-field>
              <mat-form-field>
                <mat-label>Taxable amount ₹</mat-label>
                <input matInput type="number" min="0" step="any" formControlName="taxableAmount" />
              </mat-form-field>
              <mat-form-field class="narrow">
                <mat-label>GST %</mat-label>
                <input matInput type="number" min="0" step="any" formControlName="gstRate" />
              </mat-form-field>
              @if (lines.length > 1) {
                <button mat-button type="button" (click)="lines.removeAt($index)">Remove</button>
              }
            </div>
          }
          <button mat-button type="button" (click)="addLine()">Add line</button>
        </div>
      </form>
      @if (error()) {
        <p class="form-error" role="alert">{{ error() }}</p>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close type="button">Cancel</button>
      <button mat-flat-button type="button" [disabled]="saving()" (click)="save()">Create note</button>
    </mat-dialog-actions>
  `,
})
export class NoteDialog {
  readonly data = inject<NoteDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject<MatDialogRef<NoteDialog, InvoiceDetailResponse>>(MatDialogRef);
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);
  readonly lines = new FormArray<FormGroup>([]);
  readonly form = new FormGroup({
    category: new FormControl('CreditNote', { nonNullable: true }),
    reason: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    lines: this.lines,
  });

  constructor() {
    this.addLine();
  }

  addLine(): void {
    this.lines.push(
      new FormGroup({
        description: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
        taxableAmount: new FormControl<number | null>(null, [Validators.required, Validators.min(0.01)]),
        gstRate: new FormControl<number | null>(18, [Validators.required, Validators.min(0)]),
      }),
    );
  }

  save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.error.set('Fill in the reason and every line.');
      return;
    }
    this.saving.set(true);
    this.error.set(null);
    this.data.save(this.form.getRawValue()).subscribe({
      next: (result) => this.dialogRef.close(result),
      error: (e: unknown) => {
        this.saving.set(false);
        this.error.set(describeError(e));
      },
    });
  }
}

@Component({
  selector: 'app-invoice-detail',
  imports: [RouterLink, DatePipe, MatButtonModule, MatIconModule, MatMenuModule, MatTableModule, StatusChip, Loading, InrPipe, PeriodPipe, WordsPipe],
  template: `
    @if (invoice(); as d) {
      @let s = d.summary;
      <div class="page-header">
        <div>
          <a routerLink="/invoices" class="back-link">Invoices</a>
          <h1>{{ s.invoiceNumber }} <app-status [value]="s.invoiceStatus" /></h1>
          <p class="muted">{{ s.invoiceCategory | words }} · {{ s.billingYear | period: s.billingMonth }} · FY {{ d.financialYear }}</p>
        </div>
        <span class="spacer"></span>
        @if (s.hasPdf) {
          <button mat-stroked-button type="button" (click)="pdf(false)"><mat-icon svgIcon="picture_as_pdf" />View PDF</button>
          <button mat-stroked-button type="button" (click)="pdf(true)"><mat-icon svgIcon="download" />Download</button>
        }
        @if (canApprove && (s.invoiceStatus === 'Generated' || s.invoiceStatus === 'Draft')) {
          <button mat-flat-button type="button" (click)="act('approve')"><mat-icon svgIcon="check_circle" />Approve</button>
        }
        @if (canManage && !isVoid() && s.balanceAmount > 0 && s.invoiceCategory !== 'CreditNote') {
          <button mat-flat-button type="button" (click)="recordPayment(d)"><mat-icon svgIcon="payments" />Record payment</button>
        }
        @if ((canManage || canEmail) && !isVoid()) {
          <button mat-stroked-button type="button" [matMenuTriggerFor]="more">More actions</button>
          <mat-menu #more="matMenu">
            @if (canEmail) {
              <button mat-menu-item type="button" (click)="resend(d)">Email again</button>
            }
            @if (canManage) {
              <button mat-menu-item type="button" (click)="regeneratePdf()">Regenerate PDF</button>
              @if (s.invoiceCategory !== 'CreditNote' && s.invoiceCategory !== 'DebitNote') {
                <button mat-menu-item type="button" (click)="note(d)">Credit / debit note</button>
              }
              <button mat-menu-item type="button" (click)="voidInvoice(d, 'replace')">Cancel and replace</button>
              <button mat-menu-item type="button" (click)="voidInvoice(d, 'cancel')">Cancel invoice</button>
            }
          </mat-menu>
        }
      </div>

      @if (d.cancellationReason) {
        <p class="warning-banner">
          {{ s.invoiceStatus | words }} on {{ d.cancelledAt | date: 'dd-MMM-yyyy HH:mm' }} by {{ d.cancelledBy }}: {{ d.cancellationReason }}
          @if (d.replacedByInvoiceId) {
            · <a [routerLink]="['/invoices', d.replacedByInvoiceId]">View replacement</a>
          }
        </p>
      }
      @if (d.replacesInvoiceId) {
        <p class="info-banner">Replaces <a [routerLink]="['/invoices', d.replacesInvoiceId]">an earlier invoice</a>.</p>
      }
      @if (d.originalInvoiceId) {
        <p class="info-banner">Note against <a [routerLink]="['/invoices', d.originalInvoiceId]">the original invoice</a>.</p>
      }

      <div class="detail-grid">
        <section class="section-card">
          <h3>Bill to</h3>
          <p>
            <a [routerLink]="['/tenants', s.tenantId]">{{ s.tenantName }}</a><br />
            GSTIN {{ d.tenantGstNumber || 'Unregistered' }} · PAN {{ d.tenantPanNumber || '-' }}<br />
            Place of supply: {{ d.placeOfSupply }}
          </p>
        </section>
        <section class="section-card">
          <h3>From</h3>
          <p>
            <a [routerLink]="['/hotels', s.hotelId]">{{ s.hotelName }}</a><br />
            GSTIN {{ d.hotelGstNumber }} · PAN {{ d.hotelPanNumber }}<br />
            Agreement
            @if (s.rentalAgreementId) {
              <a [routerLink]="['/agreements', s.rentalAgreementId]">{{ s.agreementNumber }}</a>
            }
          </p>
        </section>
        <section class="section-card">
          <h3>Dates</h3>
          <dl class="kv">
            <dt>Invoice date</dt>
            <dd>{{ s.invoiceDate | date: 'dd-MMM-yyyy' }}</dd>
            <dt>Period</dt>
            <dd>{{ d.billingPeriodStart | date: 'dd-MMM-yyyy' }} to {{ d.billingPeriodEnd | date: 'dd-MMM-yyyy' }}</dd>
            <dt>Due date</dt>
            <dd>{{ s.dueDate | date: 'dd-MMM-yyyy' }}</dd>
            <dt>Emailed</dt>
            <dd>{{ (s.sentAt | date: 'dd-MMM-yyyy HH:mm') || 'Not yet' }}</dd>
            @if (d.approvedAt) {
              <dt>Approved</dt>
              <dd>{{ d.approvedAt | date: 'dd-MMM-yyyy HH:mm' }} by {{ d.approvedBy }}</dd>
            }
          </dl>
        </section>
      </div>

      <h2>Charges</h2>
      <div class="table-wrap">
        <table mat-table [dataSource]="d.lines">
          <ng-container matColumnDef="description">
            <th mat-header-cell *matHeaderCellDef>Description</th>
            <td mat-cell *matCellDef="let l">{{ l.description }}<br /><small class="muted">SAC {{ l.sacCode || '-' }}</small></td>
          </ng-container>
          <ng-container matColumnDef="quantity">
            <th mat-header-cell *matHeaderCellDef class="num">Qty × rate</th>
            <td mat-cell *matCellDef="let l" class="num">{{ l.quantity }} {{ l.unit }} × {{ l.rate | inr }}</td>
          </ng-container>
          <ng-container matColumnDef="taxable">
            <th mat-header-cell *matHeaderCellDef class="num">Taxable</th>
            <td mat-cell *matCellDef="let l" class="num">{{ l.taxableAmount | inr }}</td>
          </ng-container>
          <ng-container matColumnDef="tax">
            <th mat-header-cell *matHeaderCellDef class="num">GST</th>
            <td mat-cell *matCellDef="let l" class="num">
              @if (l.igstAmount) {
                IGST {{ l.igstRate }}%: {{ l.igstAmount | inr }}
              } @else {
                CGST {{ l.cgstRate }}%: {{ l.cgstAmount | inr }}<br />SGST {{ l.sgstRate }}%: {{ l.sgstAmount | inr }}
              }
            </td>
          </ng-container>
          <ng-container matColumnDef="total">
            <th mat-header-cell *matHeaderCellDef class="num">Total</th>
            <td mat-cell *matCellDef="let l" class="num">{{ l.totalAmount | inr }}</td>
          </ng-container>
          <tr mat-header-row *matHeaderRowDef="lineColumns"></tr>
          <tr mat-row *matRowDef="let row; columns: lineColumns"></tr>
        </table>
      </div>
      <div class="totals">
        <dl class="kv">
          <dt>Taxable value</dt>
          <dd>{{ s.taxableAmount | inr }}</dd>
          @if (d.igstAmount) {
            <dt>IGST</dt>
            <dd>{{ d.igstAmount | inr }}</dd>
          } @else {
            <dt>CGST</dt>
            <dd>{{ d.cgstAmount | inr }}</dd>
            <dt>SGST</dt>
            <dd>{{ d.sgstAmount | inr }}</dd>
          }
          @if (d.roundingAdjustment) {
            <dt>Rounding</dt>
            <dd>{{ d.roundingAdjustment | inr }}</dd>
          }
          <dt><strong>Invoice total</strong></dt>
          <dd><strong>{{ s.totalAmount | inr }}</strong></dd>
          @if (d.creditsApplied) {
            <dt>Credits applied</dt>
            <dd>{{ d.creditsApplied | inr }}</dd>
          }
          <dt>Paid</dt>
          <dd>{{ s.amountPaid | inr }}</dd>
          <dt><strong>Balance due</strong></dt>
          <dd><strong>{{ s.balanceAmount | inr }}</strong></dd>
        </dl>
        <p class="muted">{{ d.amountInWords }}</p>
      </div>

      <h2>Payments</h2>
      @if (d.payments.length) {
        <div class="table-wrap">
          <table mat-table [dataSource]="d.payments">
            <ng-container matColumnDef="date">
              <th mat-header-cell *matHeaderCellDef>Date</th>
              <td mat-cell *matCellDef="let p">{{ p.paymentDate | date: 'dd-MMM-yyyy' }}</td>
            </ng-container>
            <ng-container matColumnDef="mode">
              <th mat-header-cell *matHeaderCellDef>Mode</th>
              <td mat-cell *matCellDef="let p">{{ p.paymentMode | words }}</td>
            </ng-container>
            <ng-container matColumnDef="reference">
              <th mat-header-cell *matHeaderCellDef>Reference</th>
              <td mat-cell *matCellDef="let p">{{ p.reference }}<br /><small class="muted">{{ p.remarks }}</small></td>
            </ng-container>
            <ng-container matColumnDef="amount">
              <th mat-header-cell *matHeaderCellDef class="num">Amount</th>
              <td mat-cell *matCellDef="let p" class="num">{{ p.amount | inr }}</td>
            </ng-container>
            <ng-container matColumnDef="by">
              <th mat-header-cell *matHeaderCellDef>Recorded by</th>
              <td mat-cell *matCellDef="let p">{{ p.createdBy }}</td>
            </ng-container>
            <tr mat-header-row *matHeaderRowDef="paymentColumns"></tr>
            <tr mat-row *matRowDef="let row; columns: paymentColumns"></tr>
          </table>
        </div>
      } @else {
        <p class="muted">No payments recorded.</p>
      }

      @if (d.relatedNotes.length) {
        <h2>Credit and debit notes</h2>
        <ul>
          @for (n of d.relatedNotes; track n.id) {
            <li><a [routerLink]="['/invoices', n.id]">{{ n.invoiceNumber }}</a> · {{ n.invoiceCategory | words }} · {{ n.totalAmount | inr }} · {{ n.invoiceStatus | words }}</li>
          }
        </ul>
      }

      <h2>Email history</h2>
      @if (emails().length) {
        <div class="table-wrap">
          <table mat-table [dataSource]="emails()">
            <ng-container matColumnDef="created">
              <th mat-header-cell *matHeaderCellDef>Queued</th>
              <td mat-cell *matCellDef="let e">{{ e.createdAt | date: 'dd-MMM-yyyy HH:mm' }}{{ e.resendOfId ? ' (resend)' : '' }}</td>
            </ng-container>
            <ng-container matColumnDef="to">
              <th mat-header-cell *matHeaderCellDef>To</th>
              <td mat-cell *matCellDef="let e">{{ e.recipientEmail }}<br /><small class="muted">{{ e.ccAddresses }}</small></td>
            </ng-container>
            <ng-container matColumnDef="status">
              <th mat-header-cell *matHeaderCellDef>Status</th>
              <td mat-cell *matCellDef="let e"><app-status [value]="e.status" /> <small class="muted">{{ e.attemptCount }}/{{ e.maxAttempts }}</small></td>
            </ng-container>
            <ng-container matColumnDef="result">
              <th mat-header-cell *matHeaderCellDef>Result</th>
              <td mat-cell *matCellDef="let e">{{ e.sentAt ? 'Sent ' + (e.sentAt | date: 'dd-MMM-yyyy HH:mm') : e.sanitizedLastError }}</td>
            </ng-container>
            <tr mat-header-row *matHeaderRowDef="emailColumns"></tr>
            <tr mat-row *matRowDef="let row; columns: emailColumns" [class.clickable]="canViewEmail" (click)="openEmail(row)"></tr>
          </table>
        </div>
      } @else {
        <p class="muted">No emails queued for this invoice.</p>
      }
    } @else {
      <app-loading [active]="true" />
    }
  `,
})
export class InvoiceDetailPage implements OnInit {
  readonly id = input.required<string>();
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  private readonly dialogs = inject(Dialogs);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  private readonly auth = inject(AuthService);
  readonly canManage = this.auth.can(Permissions.InvoicesManage);
  readonly canApprove = this.auth.can(Permissions.InvoicesApprove);
  readonly canEmail = this.auth.can(Permissions.EmailManage);
  readonly canViewEmail = this.auth.can(Permissions.EmailView);
  readonly invoice = signal<InvoiceDetailResponse | null>(null);
  readonly emails = signal<EmailOutboxSummaryResponse[]>([]);
  readonly isVoid = computed(() => VOID_INVOICE_STATUSES.includes(this.invoice()?.summary.invoiceStatus ?? ''));
  readonly lineColumns = ['description', 'quantity', 'taxable', 'tax', 'total'];
  readonly paymentColumns = ['date', 'mode', 'reference', 'amount', 'by'];
  readonly emailColumns = ['created', 'to', 'status', 'result'];

  ngOnInit(): void {
    this.load();
  }

  pdf(download: boolean): void {
    const invoice = this.invoice()!.summary;
    this.api.file(`invoices/${invoice.id}/pdf`, { download }).subscribe({
      next: (file) => (download ? saveFile(file, `${invoice.invoiceNumber.replaceAll('/', '-')}.pdf`) : openFile(file)),
      error: (e: unknown) => this.notify.error(e, 'The PDF could not be opened.'),
    });
  }

  act(action: 'approve'): void {
    this.api.post<InvoiceDetailResponse>(`invoices/${this.id()}/${action}`).subscribe({
      next: (detail) => {
        this.invoice.set(detail);
        this.notify.success('Invoice approved.');
        this.loadEmails();
      },
      error: (e: unknown) => this.notify.error(e),
    });
  }

  recordPayment(detail: InvoiceDetailResponse): void {
    this.dialogs
      .form<InvoiceDetailResponse>(
        {
          title: `Record payment for ${detail.summary.invoiceNumber}`,
          fields: [
            { key: 'paymentDate', label: 'Payment date', type: 'date', required: true },
            { key: 'amount', label: 'Amount (₹)', type: 'number', required: true, min: 0.01, hint: `Balance due ${new InrPipe().transform(detail.summary.balanceAmount)}` },
            { key: 'paymentMode', label: 'Mode', type: 'select', required: true, options: PAYMENT_MODES },
            { key: 'reference', label: 'Reference (UTR / cheque no.)', maxLength: 100 },
            { key: 'remarks', label: 'Remarks', type: 'textarea', maxLength: 500 },
          ],
          value: { paymentDate: todayIso(), amount: detail.summary.balanceAmount, paymentMode: 'BankTransfer' },
          save: (value) => this.api.post(`invoices/${this.id()}/payments`, value),
        },
        '620px',
      )
      .subscribe((updated) => {
        if (updated) {
          this.invoice.set(updated);
          this.notify.success('Payment recorded.');
        }
      });
  }

  resend(detail: InvoiceDetailResponse): void {
    this.dialogs
      .confirm({ title: 'Email invoice again', message: `Queue ${detail.summary.invoiceNumber} to be emailed to the tenant again? The invoice itself does not change.`, confirmText: 'Queue email' })
      .subscribe((ok) => {
        if (ok) {
          this.api.post(`invoices/${this.id()}/resend`).subscribe({
            next: () => {
              this.notify.success('Email queued.');
              this.loadEmails();
            },
            error: (e: unknown) => this.notify.error(e),
          });
        }
      });
  }

  regeneratePdf(): void {
    this.api.post(`invoices/${this.id()}/pdf/regenerate`).subscribe({
      next: () => {
        this.notify.success('PDF regenerated from the stored invoice data.');
        this.load();
      },
      error: (e: unknown) => this.notify.error(e),
    });
  }

  note(detail: InvoiceDetailResponse): void {
    this.dialog
      .open<NoteDialog, NoteDialogData, InvoiceDetailResponse>(NoteDialog, {
        data: { invoice: detail.summary, save: (value) => this.api.post<InvoiceDetailResponse>(`invoices/${this.id()}/notes`, value) },
        width: '820px',
        maxWidth: '96vw',
      })
      .afterClosed()
      .subscribe((created) => created && void this.router.navigate(['/invoices', created.summary.id]));
  }

  voidInvoice(detail: InvoiceDetailResponse, action: 'cancel' | 'replace'): void {
    const replace = action === 'replace';
    this.dialogs
      .confirm({
        title: replace ? `Cancel and replace ${detail.summary.invoiceNumber}` : `Cancel ${detail.summary.invoiceNumber}`,
        message: replace
          ? 'The invoice is cancelled and a new invoice with a new number is generated from the current tenant and charge data. The cancelled number is never reused.'
          : 'The invoice is cancelled and will not be emailed. Its number is never reused. This cannot be undone.',
        reasonLabel: 'Reason (recorded in the audit log)',
        reasonRequired: true,
        confirmText: replace ? 'Cancel and replace' : 'Cancel invoice',
        danger: true,
      })
      .subscribe((result) => {
        if (result) {
          this.api.post<InvoiceDetailResponse>(`invoices/${this.id()}/${action}`, { reason: result.reason }).subscribe({
            next: (updated) => {
              this.notify.success(replace ? 'Replacement invoice created.' : 'Invoice cancelled.');
              if (replace && updated.summary.id !== this.id()) {
                void this.router.navigate(['/invoices', updated.summary.id]);
              } else {
                this.invoice.set(updated);
                this.loadEmails();
              }
            },
            error: (e: unknown) => this.notify.error(e),
          });
        }
      });
  }

  openEmail(email: EmailOutboxSummaryResponse): void {
    if (this.canViewEmail) {
      this.dialog.open(EmailDetailDialog, { data: email.id, width: '980px', maxWidth: '96vw' }).afterClosed().subscribe(() => this.loadEmails());
    }
  }

  private load(): void {
    this.api.get<InvoiceDetailResponse>(`invoices/${this.id()}`).subscribe({ next: (detail) => this.invoice.set(detail), error: (e: unknown) => this.notify.error(e) });
    this.loadEmails();
  }

  private loadEmails(): void {
    this.api.get<PagedResult<EmailOutboxSummaryResponse>>(`invoices/${this.id()}/emails`).subscribe({
      next: (result) => this.emails.set(result.items),
      error: () => this.emails.set([]),
    });
  }
}
