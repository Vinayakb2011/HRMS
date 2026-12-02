import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Api } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { Permissions as P } from '../../core/constants';
import { InrPipe, PeriodPipe } from '../../core/format';
import { DashboardResponse } from '../../core/models';
import { Notify } from '../../core/notify';
import { StatusChip } from '../../shared/list';
import { Loading } from '../../shared/pager';
import { TrendChart } from '../../shared/trend-chart';

interface Tile {
  label: string;
  icon: string;
  value: number;
  hint?: string;
  link: string | null;
  query?: Record<string, unknown>;
  tone: 'neutral' | 'success' | 'warning' | 'danger';
}

const QUICK_LINKS = [
  { path: '/invoices', label: 'Invoices', hint: 'Search, download and record payments', icon: 'receipt_long', permission: P.InvoicesView },
  { path: '/electricity', label: 'Electricity entry', hint: 'Meter readings for this month', icon: 'bolt', permission: P.ElectricityEnter },
  { path: '/reports', label: 'Reports', hint: 'GST, ageing, statements and exports', icon: 'bar_chart', permission: P.ReportsView },
  { path: '/tenants', label: 'Tenants', hint: 'Tenants, agreements and balances', icon: 'storefront', permission: P.MasterDataView },
  { path: '/email/outbox', label: 'Email outbox', hint: 'Delivery status and retries', icon: 'outgoing_mail', permission: P.EmailView },
];

@Component({
  selector: 'app-dashboard',
  imports: [RouterLink, DatePipe, MatButtonModule, MatIconModule, MatTooltipModule, StatusChip, InrPipe, PeriodPipe, Loading, TrendChart],
  template: `
    <div class="page-header">
      <div>
        <h1>{{ greeting }}, {{ firstName() }}</h1>
        <p class="muted">{{ today | date: 'EEEE, d MMMM y' }}</p>
      </div>
      <span class="spacer"></span>
      <div class="month-switch" role="group" aria-label="Billing month">
        <button mat-icon-button type="button" (click)="shift(-1)" matTooltip="Previous month" aria-label="Previous month"><mat-icon svgIcon="chevron_left" /></button>
        <strong>{{ year() | period: month() }}</strong>
        <button mat-icon-button type="button" (click)="shift(1)" [disabled]="isCurrent()" matTooltip="Next month" aria-label="Next month">
          <mat-icon svgIcon="chevron_right" />
        </button>
      </div>
      @if (can(P.ElectricityEnter)) {
        <a mat-stroked-button routerLink="/electricity"><mat-icon svgIcon="bolt" />Enter electricity</a>
      }
      @if (can(P.BillingRun)) {
        <a mat-flat-button routerLink="/billing-run"><mat-icon svgIcon="play_circle" />Run billing</a>
      }
    </div>

    <app-loading [active]="loading()" />
    @if (data(); as d) {
      <div class="kpi-grid money-grid">
        @for (tile of moneyTiles(); track tile.label) {
          @if (tile.link) {
            <a [class]="'kpi kpi-' + (tile.value ? tile.tone : 'neutral')" [routerLink]="tile.link" [queryParams]="tile.query">
              <span class="kpi-icon"><mat-icon [svgIcon]="tile.icon" /></span>
              <span class="kpi-value">{{ tile.value | inr }}</span>
              <span class="kpi-label">{{ tile.label }}</span>
              @if (tile.hint) {
                <small class="kpi-hint">{{ tile.hint }}</small>
              }
            </a>
          } @else {
            <div [class]="'kpi kpi-' + (tile.value ? tile.tone : 'neutral')">
              <span class="kpi-icon"><mat-icon [svgIcon]="tile.icon" /></span>
              <span class="kpi-value">{{ tile.value | inr }}</span>
              <span class="kpi-label">{{ tile.label }}</span>
              @if (tile.hint) {
                <small class="kpi-hint">{{ tile.hint }}</small>
              }
            </div>
          }
        }
      </div>

      <div class="kpi-grid count-grid">
        @for (tile of countTiles(); track tile.label) {
          @if (tile.link) {
            <a [class]="'kpi kpi-compact kpi-' + (tile.value ? tile.tone : 'neutral')" [routerLink]="tile.link" [queryParams]="tile.query">
              <span class="kpi-icon"><mat-icon [svgIcon]="tile.icon" /></span>
              <span><span class="kpi-value">{{ tile.value }}</span><span class="kpi-label">{{ tile.label }}</span></span>
            </a>
          } @else {
            <div [class]="'kpi kpi-compact kpi-' + (tile.value ? tile.tone : 'neutral')">
              <span class="kpi-icon"><mat-icon [svgIcon]="tile.icon" /></span>
              <span><span class="kpi-value">{{ tile.value }}</span><span class="kpi-label">{{ tile.label }}</span></span>
            </div>
          }
        }
      </div>

      <div class="dashboard-grid">
        <section class="section-card">
          <div class="card-head">
            <h3>Invoiced vs collected</h3>
            <span class="muted">last {{ d.trend.length }} months</span>
          </div>
          <app-trend-chart [points]="d.trend" />
        </section>

        <section class="section-card">
          <div class="card-head">
            <h3>Scheduler</h3>
            <app-status [value]="d.workerOnline ? 'Online' : 'Offline'" [label]="d.workerOnline ? 'Worker online' : 'Worker offline'" />
          </div>
          <dl class="kv">
            <dt>Next monthly billing</dt>
            <dd>{{ (d.nextScheduledRun | date: 'dd-MMM-yyyy HH:mm') || 'Not scheduled' }}</dd>
            <dt>Last billing run</dt>
            <dd>
              @if (d.lastExecution; as last) {
                @if (can(P.SchedulerView)) {
                  <a [routerLink]="['/executions', last.id]"><app-status [value]="last.status" /></a>
                } @else {
                  <app-status [value]="last.status" />
                }
                <span class="muted"> {{ last.billingYear | period: last.billingMonth }} · {{ last.totalInvoices }} invoices · {{ last.startedAt | date: 'dd-MMM HH:mm' }}</span>
              } @else {
                Not run yet
              }
            </dd>
          </dl>
          @for (warning of d.warnings; track warning) {
            <p class="warning-banner">{{ warning }}</p>
          }
        </section>

        @if (quickLinks().length) {
          <section class="section-card">
            <div class="card-head"><h3>Quick actions</h3></div>
            <nav class="quick-links" aria-label="Quick actions">
              @for (link of quickLinks(); track link.path) {
                <a class="quick-link" [routerLink]="link.path">
                  <span class="kpi-icon"><mat-icon [svgIcon]="link.icon" /></span>
                  <span class="quick-text"><strong>{{ link.label }}</strong><small class="muted">{{ link.hint }}</small></span>
                  <mat-icon svgIcon="chevron_right" class="quick-chevron" />
                </a>
              }
            </nav>
          </section>
        }
      </div>
    }
  `,
})
export class DashboardPage implements OnInit {
  readonly auth = inject(AuthService);
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  readonly P = P;
  readonly today = new Date();
  readonly greeting = this.today.getHours() < 12 ? 'Good morning' : this.today.getHours() < 17 ? 'Good afternoon' : 'Good evening';
  readonly firstName = computed(() => this.auth.user()?.displayName.split(/\s+/)[0] ?? '');
  readonly quickLinks = computed(() => (this.auth.user(), QUICK_LINKS.filter((link) => this.can(link.permission))));
  readonly year = signal(this.today.getFullYear());
  readonly month = signal(this.today.getMonth() + 1);
  readonly isCurrent = computed(() => this.year() === this.today.getFullYear() && this.month() === this.today.getMonth() + 1);
  readonly data = signal<DashboardResponse | null>(null);
  readonly loading = signal(false);

  readonly moneyTiles = computed<Tile[]>(() => {
    const d = this.data();
    if (!d) {
      return [];
    }
    const reports = this.can(P.ReportsView);
    const invoices = this.can(P.InvoicesView);
    const period = { billingYear: d.billingYear, billingMonth: d.billingMonth };
    return [
      {
        label: 'Billed this month',
        icon: 'receipt_long',
        value: d.monthlyInvoiceTotal,
        hint: `Taxable ${this.inr(d.monthlyTaxableAmount)} + GST ${this.inr(d.monthlyTaxAmount)}`,
        link: reports ? '/reports/invoice-register' : invoices ? '/invoices' : null,
        query: reports ? undefined : period,
        tone: 'neutral',
      },
      {
        label: 'Collected this month',
        icon: 'savings',
        value: d.collectedThisMonth,
        link: reports ? '/reports/collections' : null,
        tone: 'success',
      },
      {
        label: 'Outstanding',
        icon: 'account_balance_wallet',
        value: d.outstandingAmount,
        hint: `${d.outstandingCount} unpaid ${d.outstandingCount === 1 ? 'invoice' : 'invoices'}`,
        link: reports ? '/reports/outstanding-ageing' : invoices ? '/invoices' : null,
        query: reports ? undefined : { outstandingOnly: true },
        tone: 'warning',
      },
      {
        label: 'Overdue',
        icon: 'hourglass_top',
        value: d.overdueAmount,
        hint: `${d.overdueCount} past due date`,
        link: invoices ? '/invoices' : null,
        query: { invoiceStatus: 'Overdue' },
        tone: 'danger',
      },
    ];
  });

  readonly countTiles = computed<Tile[]>(() => {
    const d = this.data();
    if (!d) {
      return [];
    }
    const invoices = this.can(P.InvoicesView) ? '/invoices' : null;
    const masters = this.can(P.MasterDataView);
    const period = { billingYear: d.billingYear, billingMonth: d.billingMonth };
    return [
      { label: 'Invoices this month', icon: 'description', value: d.invoiceCount, link: invoices, query: period, tone: 'neutral' },
      { label: 'Awaiting email', icon: 'schedule_send', value: d.awaitingEmailCount, link: invoices, query: period, tone: 'warning' },
      { label: 'Emailed', icon: 'outgoing_mail', value: d.sentCount, link: invoices, query: { ...period, invoiceStatus: 'Sent' }, tone: 'success' },
      { label: 'Electricity pending', icon: 'bolt', value: d.pendingElectricity, link: masters ? '/electricity' : null, tone: 'warning' },
      {
        label: 'Failed emails',
        icon: 'mark_email_unread',
        value: d.failedEmails,
        link: this.can(P.ReportsView) ? '/reports/failed-emails' : this.can(P.EmailView) ? '/email/outbox' : null,
        tone: 'danger',
      },
      { label: 'Active hotels', icon: 'domain', value: d.activeHotels, link: masters ? '/hotels' : null, tone: 'neutral' },
      { label: 'Active tenants', icon: 'group', value: d.activeTenants, link: masters ? '/tenants' : null, tone: 'neutral' },
      { label: 'Running agreements', icon: 'event_upcoming', value: d.activeAgreements, link: masters ? '/agreements' : null, tone: 'neutral' },
    ];
  });

  can(permission: string): boolean {
    return this.auth.can(permission);
  }

  ngOnInit(): void {
    this.load();
  }

  shift(delta: number): void {
    const date = new Date(this.year(), this.month() - 1 + delta, 1);
    this.year.set(date.getFullYear());
    this.month.set(date.getMonth() + 1);
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.api.get<DashboardResponse>('dashboard', { year: this.year(), month: this.month() }).subscribe({
      next: (data) => {
        this.data.set(data);
        this.loading.set(false);
      },
      error: (e: unknown) => {
        this.loading.set(false);
        this.notify.error(e, 'The dashboard could not be loaded.');
      },
    });
  }

  private inr(value: number): string {
    return new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', maximumFractionDigits: 0 }).format(value);
  }
}
