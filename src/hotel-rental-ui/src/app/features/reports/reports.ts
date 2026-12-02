import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { formatDate } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Api, saveFile } from '../../core/api';
import { FieldOption, MONTH_OPTIONS, splitWords } from '../../core/constants';
import { formatInr, todayIso } from '../../core/format';
import { Lookups } from '../../core/lookups';
import { ReportColumn, ReportDefinition, ReportResult } from '../../core/models';
import { Notify } from '../../core/notify';
import { StatusChip } from '../../shared/list';
import { Loading } from '../../shared/pager';

const CATEGORY_ICONS: Record<string, string> = {
  Billing: 'receipt_long',
  GST: 'account_balance',
  Receivables: 'account_balance_wallet',
  Operations: 'monitoring',
  Masters: 'storefront',
  Audit: 'fact_check',
};
const CATEGORY_ORDER = ['Billing', 'GST', 'Receivables', 'Operations', 'Masters', 'Audit'];
const numberFormat = new Intl.NumberFormat('en-IN', { maximumFractionDigits: 3 });

interface ReportFilterState {
  hotelId: string | null;
  tenantId: string | null;
  fromDate: string;
  toDate: string;
  billingYear: number;
  billingMonth: number;
  asOfDate: string;
  status: string | null;
  includeCancelled: boolean;
}

function monthBounds(): { from: string; to: string } {
  const now = new Date();
  const pad = (value: number) => String(value).padStart(2, '0');
  const last = new Date(now.getFullYear(), now.getMonth() + 1, 0).getDate();
  return { from: `${now.getFullYear()}-${pad(now.getMonth() + 1)}-01`, to: `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(last)}` };
}

@Component({
  selector: 'app-report-viewer',
  imports: [
    FormsModule,
    RouterLink,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    MatTooltipModule,
    StatusChip,
    Loading,
  ],
  template: `
    @if (definition(); as d) {
      @if (!embedded()) {
        <div class="page-header">
          <div>
            <a routerLink="/reports" class="back-link">Reports</a>
            <h1>{{ d.title }}</h1>
            <p class="muted">{{ d.description }}</p>
          </div>
        </div>
      }
      <div class="filters">
        @if (has('month')) {
          <mat-form-field class="narrow">
            <mat-label>Month</mat-label>
            <mat-select [(ngModel)]="filters.billingMonth">
              @for (option of months; track option.value) {
                <mat-option [value]="option.value">{{ option.label }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
          <mat-form-field class="narrow">
            <mat-label>Year</mat-label>
            <input matInput type="number" [(ngModel)]="filters.billingYear" />
          </mat-form-field>
        }
        @if (has('dateRange')) {
          <mat-form-field class="narrow">
            <mat-label>From</mat-label>
            <input matInput type="date" [(ngModel)]="filters.fromDate" />
          </mat-form-field>
          <mat-form-field class="narrow">
            <mat-label>To</mat-label>
            <input matInput type="date" [(ngModel)]="filters.toDate" />
          </mat-form-field>
        }
        @if (has('asOf')) {
          <mat-form-field class="narrow">
            <mat-label>As of</mat-label>
            <input matInput type="date" [(ngModel)]="filters.asOfDate" />
          </mat-form-field>
        }
        @if (has('hotel')) {
          <mat-form-field>
            <mat-label>Hotel</mat-label>
            <mat-select [(ngModel)]="filters.hotelId">
              <mat-option [value]="null">All hotels</mat-option>
              @for (hotel of hotels(); track hotel.value) {
                <mat-option [value]="hotel.value">{{ hotel.label }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
        }
        @if ((has('tenant') || has('tenantRequired')) && !tenantId()) {
          <mat-form-field>
            <mat-label>{{ has('tenantRequired') ? 'Tenant (required)' : 'Tenant' }}</mat-label>
            <mat-select [(ngModel)]="filters.tenantId">
              @if (!has('tenantRequired')) {
                <mat-option [value]="null">All tenants</mat-option>
              }
              @for (tenant of tenants(); track tenant.value) {
                <mat-option [value]="tenant.value">{{ tenant.label }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
        }
        @if (has('status')) {
          <mat-form-field>
            <mat-label>{{ d.code === 'collections' ? 'Payment mode' : 'Status' }}</mat-label>
            <mat-select [(ngModel)]="filters.status">
              <mat-option [value]="null">All</mat-option>
              @for (status of d.statusOptions; track status) {
                <mat-option [value]="status">{{ words(status) }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
        }
        @if (has('includeCancelled')) {
          <mat-checkbox [(ngModel)]="filters.includeCancelled">Include cancelled</mat-checkbox>
        }
        <button mat-flat-button type="button" [disabled]="busy() || !ready()" (click)="run()"><mat-icon svgIcon="play_circle" />Run report</button>
        <span class="spacer"></span>
        <div class="export-buttons" role="group" aria-label="Download">
          @for (format of formats; track format.key) {
            <button
              mat-stroked-button
              type="button"
              [disabled]="!result() || !!exporting()"
              (click)="download(format.key)"
              [matTooltip]="'Download as ' + format.label"
            >
              <mat-icon [svgIcon]="format.icon" />{{ exporting() === format.key ? 'Preparing…' : format.label }}
            </button>
          }
        </div>
      </div>
    }

    <app-loading [active]="busy()" />
    @if (!ready() && definition()) {
      <p class="info-banner">Choose a tenant to prepare the statement.</p>
    }
    @if (result(); as r) {
      <div class="report-meta">
        <strong>{{ r.subtitle }}</strong>
        <span class="muted">{{ r.rowCount }} {{ r.rowCount === 1 ? 'row' : 'rows' }} · generated {{ generated(r) }}</span>
      </div>
      @if (r.truncated) {
        <p class="warning-banner">Only the first {{ r.rowCount }} rows are shown. Narrow the filters to see everything.</p>
      }
      <div class="table-wrap report-table">
        <table class="grid-table">
          <thead>
            <tr>
              @for (column of r.columns; track column.key) {
                <th
                  [class.num]="numeric(column)"
                  class="sortable"
                  tabindex="0"
                  [attr.aria-sort]="ariaSort(column)"
                  (click)="toggleSort(column)"
                  (keydown.enter)="toggleSort(column)"
                >
                  {{ column.title }}<span class="sort-mark" aria-hidden="true">{{ sortMark(column) }}</span>
                </th>
              }
            </tr>
          </thead>
          <tbody>
            @for (row of rows(); track $index) {
              <tr>
                @for (column of r.columns; track column.key) {
                  <td [class.num]="numeric(column)" [class.negative]="isNegative(row[column.key])">
                    @if (column.type === 'Status' && row[column.key]) {
                      <app-status [value]="$any(row[column.key])" />
                    } @else {
                      {{ display(row[column.key], column) }}
                    }
                  </td>
                }
              </tr>
            } @empty {
              <tr>
                <td [attr.colspan]="r.columns.length" class="empty">No rows match these filters.</td>
              </tr>
            }
          </tbody>
          @if (hasTotals(r) && r.rows.length) {
            <tfoot>
              <tr class="totals-row">
                @for (column of r.columns; track column.key; let first = $first) {
                  <td [class.num]="numeric(column)">
                    {{ r.totals[column.key] !== undefined ? display(r.totals[column.key], column) : first ? 'Total' : '' }}
                  </td>
                }
              </tr>
            </tfoot>
          }
        </table>
      </div>
    }
  `,
})
export class ReportViewer implements OnInit {
  readonly code = input.required<string>();
  readonly tenantId = input<string | null>(null);
  readonly embedded = input(false);
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  private readonly lookups = inject(Lookups);
  readonly months = MONTH_OPTIONS;
  readonly formats = [
    { key: 'csv', label: 'CSV', icon: 'csv' },
    { key: 'xlsx', label: 'Excel', icon: 'table_view' },
    { key: 'pdf', label: 'PDF', icon: 'picture_as_pdf' },
  ];
  readonly definition = signal<ReportDefinition | null>(null);
  readonly result = signal<ReportResult | null>(null);
  readonly busy = signal(false);
  readonly exporting = signal<string | null>(null);
  readonly hotels = signal<FieldOption[]>([]);
  readonly tenants = signal<FieldOption[]>([]);
  private readonly sort = signal<{ key: string; direction: 1 | -1 } | null>(null);
  filters: ReportFilterState = (() => {
    const bounds = monthBounds();
    const now = new Date();
    return {
      hotelId: null,
      tenantId: null,
      fromDate: bounds.from,
      toDate: bounds.to,
      billingYear: now.getFullYear(),
      billingMonth: now.getMonth() + 1,
      asOfDate: todayIso(),
      status: null,
      includeCancelled: false,
    };
  })();

  ready(): boolean {
    return !this.has('tenantRequired') || !!(this.tenantId() ?? this.filters.tenantId);
  }

  readonly rows = computed(() => {
    const result = this.result();
    const sort = this.sort();
    if (!result || !sort) {
      return result?.rows ?? [];
    }
    return [...result.rows].sort((a, b) => compare(a[sort.key], b[sort.key]) * sort.direction);
  });

  ngOnInit(): void {
    this.api.get<ReportDefinition[]>('reports').subscribe({
      next: (definitions) => {
        const definition = definitions.find((d) => d.code === this.code()) ?? null;
        if (!definition) {
          this.notify.warn('That report is not available to you.');
          return;
        }
        this.definition.set(definition);
        if (definition.filters.includes('hotel')) {
          this.lookups.hotels(false).subscribe((hotels) => this.hotels.set(hotels));
        }
        if ((definition.filters.includes('tenant') || definition.filters.includes('tenantRequired')) && !this.tenantId()) {
          this.lookups.tenants(false).subscribe((tenants) => this.tenants.set(tenants));
        }
        if (this.embedded() && definition.filters.includes('dateRange')) {
          this.filters.fromDate = financialYearStart();
        }
        if (this.ready()) {
          this.run();
        }
      },
      error: (e: unknown) => this.notify.error(e),
    });
  }

  has(filter: string): boolean {
    return this.definition()?.filters.includes(filter) ?? false;
  }

  run(): void {
    if (!this.ready()) {
      return;
    }
    this.busy.set(true);
    this.api.get<ReportResult>(`reports/${this.code()}`, this.query()).subscribe({
      next: (result) => {
        this.sort.set(null);
        this.result.set(result);
        this.busy.set(false);
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.notify.error(e, 'The report could not be prepared.');
      },
    });
  }

  download(format: string): void {
    this.exporting.set(format);
    this.api.file(`reports/${this.code()}/export`, { ...this.query(), format }).subscribe({
      next: (file) => {
        this.exporting.set(null);
        saveFile(file, `${this.code()}.${format}`);
      },
      error: (e: unknown) => {
        this.exporting.set(null);
        this.notify.error(e, 'The export failed.');
      },
    });
  }

  toggleSort(column: ReportColumn): void {
    const current = this.sort();
    this.sort.set(current?.key === column.key ? (current.direction === 1 ? { key: column.key, direction: -1 } : null) : { key: column.key, direction: 1 });
  }

  sortMark(column: ReportColumn): string {
    const sort = this.sort();
    return sort?.key === column.key ? (sort.direction === 1 ? ' ▲' : ' ▼') : '';
  }

  ariaSort(column: ReportColumn): string | null {
    const sort = this.sort();
    return sort?.key === column.key ? (sort.direction === 1 ? 'ascending' : 'descending') : null;
  }

  numeric(column: ReportColumn): boolean {
    return column.type === 'Money' || column.type === 'Number';
  }

  isNegative(value: unknown): boolean {
    return typeof value === 'number' && value < 0;
  }

  hasTotals(result: ReportResult): boolean {
    return Object.keys(result.totals).length > 0;
  }

  words(value: string): string {
    return splitWords(value);
  }

  generated(result: ReportResult): string {
    return formatDate(result.generatedAt, 'dd-MMM-yyyy HH:mm', 'en-US');
  }

  display(value: unknown, column: ReportColumn): string {
    if (value === null || value === undefined || value === '') {
      return '';
    }
    switch (column.type) {
      case 'Money':
        return formatInr(value as number);
      case 'Number':
        return numberFormat.format(value as number);
      case 'Date':
        return formatDate(value as string, 'dd-MMM-yyyy', 'en-US');
      case 'DateTime':
        return formatDate(value as string, 'dd-MMM-yyyy HH:mm', 'en-US');
      default:
        return typeof value === 'boolean' ? (value ? 'Yes' : 'No') : String(value);
    }
  }

  private query(): Record<string, unknown> {
    const f = this.filters;
    const query: Record<string, unknown> = {};
    if (this.has('month')) {
      Object.assign(query, { billingYear: f.billingYear, billingMonth: f.billingMonth });
    }
    if (this.has('dateRange')) {
      Object.assign(query, { fromDate: f.fromDate, toDate: f.toDate });
    }
    if (this.has('asOf')) {
      query['asOfDate'] = f.asOfDate;
    }
    if (this.has('hotel')) {
      query['hotelId'] = f.hotelId;
    }
    if (this.has('tenant') || this.has('tenantRequired')) {
      query['tenantId'] = this.tenantId() ?? f.tenantId;
    }
    if (this.has('status')) {
      query['status'] = f.status;
    }
    if (this.has('includeCancelled') && f.includeCancelled) {
      query['includeCancelled'] = true;
    }
    return query;
  }
}

/** 1 April of the current Indian financial year. */
function financialYearStart(): string {
  const now = new Date();
  return `${now.getMonth() >= 3 ? now.getFullYear() : now.getFullYear() - 1}-04-01`;
}

function compare(a: unknown, b: unknown): number {
  if (a === b) {
    return 0;
  }
  if (a === null || a === undefined || a === '') {
    return 1;
  }
  if (b === null || b === undefined || b === '') {
    return -1;
  }
  if (typeof a === 'number' && typeof b === 'number') {
    return a - b;
  }
  return String(a).localeCompare(String(b), 'en-IN', { numeric: true, sensitivity: 'base' });
}

@Component({
  selector: 'app-report-catalog',
  imports: [RouterLink, MatIconModule, Loading],
  template: `
    <div class="page-header">
      <div>
        <h1>Reports</h1>
        <p class="muted">Run a report on screen, then download it as CSV, Excel or PDF. Every download is recorded in the audit log.</p>
      </div>
    </div>
    <app-loading [active]="loading()" />
    @for (group of groups(); track group.category) {
      <h2 class="report-group"><mat-icon [svgIcon]="group.icon" />{{ group.category }}</h2>
      <div class="report-grid">
        @for (report of group.reports; track report.code) {
          <a class="report-card" [routerLink]="['/reports', report.code]">
            <strong>{{ report.title }}</strong>
            <span class="muted">{{ report.description }}</span>
          </a>
        }
      </div>
    }
  `,
})
export class ReportCatalogPage implements OnInit {
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  readonly loading = signal(true);
  private readonly definitions = signal<ReportDefinition[]>([]);
  readonly groups = computed(() =>
    CATEGORY_ORDER.map((category) => ({
      category,
      icon: CATEGORY_ICONS[category] ?? 'summarize',
      reports: this.definitions().filter((d) => d.category === category),
    })).filter((group) => group.reports.length > 0),
  );

  ngOnInit(): void {
    this.api.get<ReportDefinition[]>('reports').subscribe({
      next: (definitions) => {
        this.definitions.set(definitions);
        this.loading.set(false);
      },
      error: (e: unknown) => {
        this.loading.set(false);
        this.notify.error(e);
      },
    });
  }
}

@Component({
  selector: 'app-report-page',
  imports: [ReportViewer],
  template: `
    @for (current of [code()]; track current) {
      <app-report-viewer [code]="current" />
    }
  `,
})
export class ReportPage {
  readonly code = input.required<string>();
}
