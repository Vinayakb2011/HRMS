import { Component, OnInit, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { Api } from '../../core/api';
import { EXECUTION_STATUSES, FieldOption, JOB_NAMES, MONTH_OPTIONS } from '../../core/constants';
import { InrPipe, PeriodPipe, WordsPipe } from '../../core/format';
import { Lookups } from '../../core/lookups';
import { BillingPreviewResponse, ExecutionResponse } from '../../core/models';
import { Notify } from '../../core/notify';
import { Dialogs } from '../../shared/dialogs';
import { PagedList, StatusChip } from '../../shared/list';
import { Loading, Pager } from '../../shared/pager';

const BASE = [FormsModule, MatButtonModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatTableModule, StatusChip, Loading, PeriodPipe, WordsPipe];

@Component({
  selector: 'app-billing-run',
  imports: [...BASE, InrPipe, MatIconModule],
  template: `
    <div class="page-header"><h1>Run billing</h1></div>
    <p class="muted">
      Preview first: nothing is saved until you generate. Invoices that already exist for the month are never duplicated, so it is safe to run again after fixing
      problems.
    </p>
    <div class="filters">
      <mat-form-field class="narrow">
        <mat-label>Month</mat-label>
        <mat-select [(ngModel)]="request.billingMonth" (selectionChange)="preview.set(null)">
          @for (option of months; track option.value) {
            <mat-option [value]="option.value">{{ option.label }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field class="narrow">
        <mat-label>Year</mat-label>
        <input matInput type="number" [(ngModel)]="request.billingYear" (change)="preview.set(null)" />
      </mat-form-field>
      <mat-form-field>
        <mat-label>Hotel</mat-label>
        <mat-select [(ngModel)]="request.hotelId" (selectionChange)="preview.set(null)">
          <mat-option [value]="null">All hotels</mat-option>
          @for (hotel of hotels(); track hotel.value) {
            <mat-option [value]="hotel.value">{{ hotel.label }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field>
        <mat-label>Tenant</mat-label>
        <mat-select [(ngModel)]="request.tenantId" (selectionChange)="preview.set(null)">
          <mat-option [value]="null">All tenants</mat-option>
          @for (tenant of tenants(); track tenant.value) {
            <mat-option [value]="tenant.value">{{ tenant.label }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <button mat-stroked-button type="button" [disabled]="busy()" (click)="runPreview()"><mat-icon svgIcon="visibility" />Preview</button>
      @if (preview(); as p) {
        <button mat-flat-button type="button" [disabled]="busy() || !p.readyCount" (click)="generate(p)"><mat-icon svgIcon="play_circle" />Generate {{ p.readyCount }} invoices</button>
      }
    </div>
    <app-loading [active]="busy()" />
    @if (preview(); as p) {
      <div class="kpi-grid">
        <div class="kpi kpi-neutral"><span class="kpi-value">{{ p.readyCount }}</span><span class="kpi-label">Ready to invoice</span></div>
        <div class="kpi kpi-neutral"><span class="kpi-value">{{ p.alreadyInvoicedCount }}</span><span class="kpi-label">Already invoiced</span></div>
        <div [class]="'kpi ' + (p.skippedCount ? 'kpi-warning' : 'kpi-neutral')"><span class="kpi-value">{{ p.skippedCount }}</span><span class="kpi-label">Skipped</span></div>
        <div [class]="'kpi ' + (p.heldCount ? 'kpi-warning' : 'kpi-neutral')"><span class="kpi-value">{{ p.heldCount }}</span><span class="kpi-label">Held</span></div>
        <div [class]="'kpi ' + (p.errorCount ? 'kpi-danger' : 'kpi-neutral')"><span class="kpi-value">{{ p.errorCount }}</span><span class="kpi-label">Errors</span></div>
        <div class="kpi kpi-neutral"><span class="kpi-value">{{ p.totalAmount | inr }}</span><span class="kpi-label">Total incl. GST {{ p.totalTaxAmount | inr }}</span></div>
      </div>
      @for (warning of p.warnings; track warning) {
        <p class="warning-banner">{{ warning }}</p>
      }
      <div class="table-wrap">
        <table mat-table [dataSource]="p.items">
          <ng-container matColumnDef="tenant">
            <th mat-header-cell *matHeaderCellDef>Tenant</th>
            <td mat-cell *matCellDef="let i">{{ i.tenantName }}<br /><small class="muted">{{ i.hotelName }} · {{ i.agreementNumber }}</small></td>
          </ng-container>
          <ng-container matColumnDef="charge">
            <th mat-header-cell *matHeaderCellDef>Invoice</th>
            <td mat-cell *matCellDef="let i">{{ i.invoiceCategory | words }}<br /><small class="muted">{{ i.chargeDescription }}</small></td>
          </ng-container>
          <ng-container matColumnDef="status">
            <th mat-header-cell *matHeaderCellDef>Status</th>
            <td mat-cell *matCellDef="let i">
              <app-status [value]="i.status" />
              @if (i.existingInvoiceNumber) {
                <br /><small class="muted">{{ i.existingInvoiceNumber }}</small>
              }
              @if (i.message) {
                <br /><small class="muted">{{ i.message }}</small>
              }
            </td>
          </ng-container>
          <ng-container matColumnDef="taxable">
            <th mat-header-cell *matHeaderCellDef class="num">Taxable</th>
            <td mat-cell *matCellDef="let i" class="num">{{ i.taxableAmount | inr }}</td>
          </ng-container>
          <ng-container matColumnDef="tax">
            <th mat-header-cell *matHeaderCellDef class="num">GST</th>
            <td mat-cell *matCellDef="let i" class="num">{{ i.taxAmount | inr }}<br /><small class="muted">{{ i.taxMode | words }}</small></td>
          </ng-container>
          <ng-container matColumnDef="total">
            <th mat-header-cell *matHeaderCellDef class="num">Total</th>
            <td mat-cell *matCellDef="let i" class="num">{{ i.totalAmount | inr }}</td>
          </ng-container>
          <tr mat-header-row *matHeaderRowDef="columns"></tr>
          <tr mat-row *matRowDef="let row; columns: columns"></tr>
          <tr class="mat-row" *matNoDataRow>
            <td class="mat-cell empty" [attr.colspan]="columns.length">Nothing to bill for {{ p.billingYear | period: p.billingMonth }}.</td>
          </tr>
        </table>
      </div>
    }
  `,
})
export class BillingRunPage implements OnInit {
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  private readonly dialogs = inject(Dialogs);
  private readonly lookups = inject(Lookups);
  private readonly router = inject(Router);
  readonly months = MONTH_OPTIONS;
  readonly hotels = signal<FieldOption[]>([]);
  readonly tenants = signal<FieldOption[]>([]);
  readonly preview = signal<BillingPreviewResponse | null>(null);
  readonly busy = signal(false);
  readonly columns = ['tenant', 'charge', 'status', 'taxable', 'tax', 'total'];
  request: { billingYear: number; billingMonth: number; hotelId: string | null; tenantId: string | null } = {
    billingYear: new Date().getFullYear(),
    billingMonth: new Date().getMonth() + 1,
    hotelId: null,
    tenantId: null,
  };

  ngOnInit(): void {
    this.lookups.hotels().subscribe((hotels) => this.hotels.set(hotels));
    this.lookups.tenants().subscribe((tenants) => this.tenants.set(tenants));
  }

  runPreview(): void {
    this.busy.set(true);
    this.api.post<BillingPreviewResponse>('scheduler/run/preview', this.request).subscribe({
      next: (preview) => {
        this.preview.set(preview);
        this.busy.set(false);
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.notify.error(e);
      },
    });
  }

  generate(preview: BillingPreviewResponse): void {
    this.dialogs
      .confirm({
        title: 'Generate invoices',
        message: `Generate ${preview.readyCount} invoices for a total of ${new InrPipe().transform(preview.totalAmount)}? Invoice numbers are allocated permanently and the invoices are queued for email.`,
        confirmText: 'Generate',
      })
      .subscribe((ok) => {
        if (!ok) {
          return;
        }
        this.busy.set(true);
        this.api.post<ExecutionResponse>('scheduler/run', this.request).subscribe({
          next: (execution) => {
            this.notify.success(`Billing ${execution.status.toLowerCase()}: ${execution.totalInvoices} invoices generated.`);
            void this.router.navigate(['/executions', execution.id]);
          },
          error: (e: unknown) => {
            this.busy.set(false);
            this.notify.error(e);
          },
        });
      });
  }
}

@Component({
  selector: 'app-execution-list',
  imports: [...BASE, DatePipe, Pager],
  template: `
    <div class="page-header"><h1>Billing history</h1></div>
    <div class="filters">
      <mat-form-field>
        <mat-label>Job</mat-label>
        <mat-select [(ngModel)]="filters.jobName" (selectionChange)="list.search(filters)">
          <mat-option [value]="null">All jobs</mat-option>
          @for (job of jobs; track job) {
            <mat-option [value]="job">{{ job | words }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field>
        <mat-label>Status</mat-label>
        <mat-select [(ngModel)]="filters.status" (selectionChange)="list.search(filters)">
          <mat-option [value]="null">All</mat-option>
          @for (status of statuses; track status) {
            <mat-option [value]="status">{{ status | words }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field class="narrow">
        <mat-label>Month</mat-label>
        <mat-select [(ngModel)]="filters.billingMonth" (selectionChange)="list.search(filters)">
          <mat-option [value]="null">Any</mat-option>
          @for (option of months; track option.value) {
            <mat-option [value]="option.value">{{ option.label }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field class="narrow">
        <mat-label>Year</mat-label>
        <input matInput type="number" [(ngModel)]="filters.billingYear" (change)="list.search(filters)" />
      </mat-form-field>
    </div>
    <app-loading [active]="list.loading()" />
    <div class="table-wrap">
      <table mat-table [dataSource]="list.result().items">
        <ng-container matColumnDef="started">
          <th mat-header-cell *matHeaderCellDef>Started</th>
          <td mat-cell *matCellDef="let e">{{ e.actualStartTime | date: 'dd-MMM-yyyy HH:mm' }}</td>
        </ng-container>
        <ng-container matColumnDef="job">
          <th mat-header-cell *matHeaderCellDef>Job</th>
          <td mat-cell *matCellDef="let e">{{ e.jobName | words }}<br /><small class="muted">{{ e.billingYear | period: e.billingMonth }}</small></td>
        </ng-container>
        <ng-container matColumnDef="trigger">
          <th mat-header-cell *matHeaderCellDef>Triggered by</th>
          <td mat-cell *matCellDef="let e">{{ e.triggeredBy }}{{ e.triggeredByUserName ? ' · ' + e.triggeredByUserName : '' }}</td>
        </ng-container>
        <ng-container matColumnDef="status">
          <th mat-header-cell *matHeaderCellDef>Status</th>
          <td mat-cell *matCellDef="let e"><app-status [value]="e.status" /></td>
        </ng-container>
        <ng-container matColumnDef="counts">
          <th mat-header-cell *matHeaderCellDef class="num">Tenants ok / failed / skipped</th>
          <td mat-cell *matCellDef="let e" class="num">{{ e.successfulTenants }} / {{ e.failedTenants }} / {{ e.skippedTenants }}</td>
        </ng-container>
        <ng-container matColumnDef="invoices">
          <th mat-header-cell *matHeaderCellDef class="num">Invoices / emails</th>
          <td mat-cell *matCellDef="let e" class="num">{{ e.totalInvoices }} / {{ e.totalEmails }}</td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns" class="clickable" (click)="open(row)"></tr>
        <tr class="mat-row" *matNoDataRow>
          <td class="mat-cell empty" [attr.colspan]="columns.length">No runs found.</td>
        </tr>
      </table>
    </div>
    <app-pager [list]="list" />
  `,
})
export class ExecutionListPage implements OnInit {
  private readonly router = inject(Router);
  readonly jobs = JOB_NAMES;
  readonly statuses = EXECUTION_STATUSES;
  readonly months = MONTH_OPTIONS;
  readonly list = new PagedList<ExecutionResponse>('scheduler/executions');
  readonly columns = ['started', 'job', 'trigger', 'status', 'counts', 'invoices'];
  filters: { jobName: string | null; status: string | null; billingYear: number | null; billingMonth: number | null } = {
    jobName: 'MonthlyInvoiceGeneration',
    status: null,
    billingYear: null,
    billingMonth: null,
  };

  ngOnInit(): void {
    this.list.search(this.filters);
  }

  open(execution: ExecutionResponse): void {
    void this.router.navigate(['/executions', execution.id]);
  }
}

@Component({
  selector: 'app-execution-detail',
  imports: [...BASE, RouterLink, DatePipe, MatIconModule],
  template: `
    @if (execution(); as e) {
      <div class="page-header">
        <div>
          <a routerLink="/executions" class="back-link">Billing history</a>
          <h1>{{ e.jobName | words }} <app-status [value]="e.status" /></h1>
          <p class="muted">
            {{ e.billingYear | period: e.billingMonth }} · {{ e.triggeredBy }}{{ e.triggeredByUserName ? ' by ' + e.triggeredByUserName : '' }} · started
            {{ e.actualStartTime | date: 'dd-MMM-yyyy HH:mm:ss' }}{{ e.completionTime ? ', finished ' + (e.completionTime | date: 'HH:mm:ss') : '' }}
          </p>
        </div>
        <span class="spacer"></span>
        @if (e.totalInvoices) {
          <a mat-stroked-button routerLink="/invoices" [queryParams]="{ schedulerExecutionId: e.id }"><mat-icon svgIcon="receipt_long" />View {{ e.totalInvoices }} invoices</a>
        }
      </div>
      @if (e.errorSummary) {
        <p class="warning-banner pre-line">{{ e.errorSummary }}</p>
      }
      <div class="kpi-grid">
        <div class="kpi kpi-neutral"><span class="kpi-value">{{ e.totalTenants }}</span><span class="kpi-label">Tenants</span></div>
        <div class="kpi kpi-neutral"><span class="kpi-value">{{ e.successfulTenants }}</span><span class="kpi-label">Succeeded</span></div>
        <div [class]="'kpi ' + (e.failedTenants ? 'kpi-danger' : 'kpi-neutral')"><span class="kpi-value">{{ e.failedTenants }}</span><span class="kpi-label">Failed</span></div>
        <div [class]="'kpi ' + (e.skippedTenants ? 'kpi-warning' : 'kpi-neutral')"><span class="kpi-value">{{ e.skippedTenants }}</span><span class="kpi-label">Skipped</span></div>
        <div class="kpi kpi-neutral"><span class="kpi-value">{{ e.totalInvoices }}</span><span class="kpi-label">Invoices</span></div>
        <div class="kpi kpi-neutral"><span class="kpi-value">{{ e.totalEmails }}</span><span class="kpi-label">Emails</span></div>
      </div>
      <div class="table-wrap">
        <table mat-table [dataSource]="e.items ?? []">
          <ng-container matColumnDef="tenant">
            <th mat-header-cell *matHeaderCellDef>Tenant</th>
            <td mat-cell *matCellDef="let i">{{ i.tenantName }}<br /><small class="muted">{{ i.agreementNumber }}</small></td>
          </ng-container>
          <ng-container matColumnDef="charge">
            <th mat-header-cell *matHeaderCellDef>Charge</th>
            <td mat-cell *matCellDef="let i">{{ i.chargeDescription }}</td>
          </ng-container>
          <ng-container matColumnDef="status">
            <th mat-header-cell *matHeaderCellDef>Result</th>
            <td mat-cell *matCellDef="let i"><app-status [value]="i.status" /></td>
          </ng-container>
          <ng-container matColumnDef="invoice">
            <th mat-header-cell *matHeaderCellDef>Invoice</th>
            <td mat-cell *matCellDef="let i">
              @if (i.invoiceId) {
                <a [routerLink]="['/invoices', i.invoiceId]">{{ i.invoiceNumber }}</a>
              }
            </td>
          </ng-container>
          <ng-container matColumnDef="message">
            <th mat-header-cell *matHeaderCellDef>Message</th>
            <td mat-cell *matCellDef="let i">{{ i.message }}</td>
          </ng-container>
          <tr mat-header-row *matHeaderRowDef="columns"></tr>
          <tr mat-row *matRowDef="let row; columns: columns"></tr>
          <tr class="mat-row" *matNoDataRow>
            <td class="mat-cell empty" [attr.colspan]="columns.length">No items recorded.</td>
          </tr>
        </table>
      </div>
    } @else {
      <app-loading [active]="true" />
    }
  `,
})
export class ExecutionDetailPage implements OnInit {
  readonly id = input.required<string>();
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  readonly execution = signal<ExecutionResponse | null>(null);
  readonly columns = ['tenant', 'charge', 'status', 'invoice', 'message'];

  ngOnInit(): void {
    this.api.get<ExecutionResponse>(`scheduler/executions/${this.id()}`).subscribe({ next: (e) => this.execution.set(e), error: (e: unknown) => this.notify.error(e) });
  }
}
