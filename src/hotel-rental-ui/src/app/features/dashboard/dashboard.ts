import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { Observable, catchError, map, of } from 'rxjs';
import { Api } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { Permissions as P } from '../../core/constants';
import { PeriodPipe } from '../../core/format';
import { PagedResult, SchedulerStatusResponse } from '../../core/models';
import { StatusChip } from '../../shared/list';

interface Kpi {
  label: string;
  icon: string;
  value: number | null;
  link: string;
  query: Record<string, unknown>;
  tone: 'neutral' | 'warning' | 'danger';
}

const QUICK_LINKS = [
  { path: '/invoices', label: 'Invoices', hint: 'Search, download and record payments', icon: 'receipt_long', permission: P.InvoicesView },
  { path: '/electricity', label: 'Electricity entry', hint: 'Meter readings for this month', icon: 'bolt', permission: P.ElectricityEnter },
  { path: '/tenants', label: 'Tenants', hint: 'Tenants, agreements and balances', icon: 'storefront', permission: P.MasterDataView },
  { path: '/email/outbox', label: 'Email outbox', hint: 'Delivery status and retries', icon: 'outgoing_mail', permission: P.EmailView },
  { path: '/executions', label: 'Billing history', hint: 'Past billing runs and results', icon: 'history', permission: P.SchedulerView },
];

@Component({
  selector: 'app-dashboard',
  imports: [RouterLink, DatePipe, MatButtonModule, MatIconModule, StatusChip, PeriodPipe],
  template: `
    <div class="page-header">
      <div>
        <h1>{{ greeting }}, {{ firstName() }}</h1>
        <p class="muted">{{ today | date: 'EEEE, d MMMM y' }} · billing month {{ year | period: month }}</p>
      </div>
      <span class="spacer"></span>
      @if (can(P.ElectricityEnter)) {
        <a mat-stroked-button routerLink="/electricity"><mat-icon svgIcon="bolt" />Enter electricity</a>
      }
      @if (can(P.BillingRun)) {
        <a mat-flat-button routerLink="/billing-run"><mat-icon svgIcon="play_circle" />Run billing</a>
      }
    </div>

    @if (kpis().length) {
      <div class="kpi-grid">
        @for (kpi of kpis(); track kpi.label) {
          <a [class]="'kpi kpi-' + (kpi.value ? kpi.tone : 'neutral')" [routerLink]="kpi.link" [queryParams]="kpi.query">
            <span class="kpi-icon"><mat-icon [svgIcon]="kpi.icon" /></span>
            <span class="kpi-value">{{ kpi.value ?? '–' }}</span>
            <span class="kpi-label">{{ kpi.label }}</span>
          </a>
        }
      </div>
    }

    <div class="dashboard-grid">
      @if (status(); as s) {
        <section class="section-card">
          <div class="card-head">
            <h3>Scheduler</h3>
            <app-status [value]="s.workerOnline ? 'Online' : 'Offline'" [label]="s.workerOnline ? 'Worker online' : 'Worker offline'" />
          </div>
          <dl class="kv">
            <dt>Last heartbeat</dt>
            <dd>{{ (s.lastHeartbeatAt | date: 'dd-MMM-yyyy HH:mm') || 'Never' }} {{ s.workerMachine ? '(' + s.workerMachine + ')' : '' }}</dd>
            <dt>Next monthly billing</dt>
            <dd>{{ (s.nextMonthlyRunAt | date: 'dd-MMM-yyyy HH:mm') || 'Not scheduled' }}</dd>
            <dt>This month's billing</dt>
            <dd>
              @if (s.currentMonthExecutionId) {
                <a [routerLink]="['/executions', s.currentMonthExecutionId]"><app-status [value]="s.currentMonthBillingStatus" /></a>
              } @else {
                {{ s.currentMonthBillingStatus || 'Not run yet' }}
              }
            </dd>
          </dl>
          @for (warning of s.warnings; track warning) {
            <p class="warning-banner">{{ warning }}</p>
          }
        </section>
      }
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
  `,
})
export class DashboardPage implements OnInit {
  readonly auth = inject(AuthService);
  private readonly api = inject(Api);
  readonly P = P;
  readonly today = new Date();
  readonly year = this.today.getFullYear();
  readonly month = this.today.getMonth() + 1;
  readonly greeting = this.today.getHours() < 12 ? 'Good morning' : this.today.getHours() < 17 ? 'Good afternoon' : 'Good evening';
  readonly firstName = computed(() => this.auth.user()?.displayName.split(/\s+/)[0] ?? '');
  readonly quickLinks = computed(() => (this.auth.user(), QUICK_LINKS.filter((link) => this.can(link.permission))));
  readonly kpis = signal<Kpi[]>([]);
  readonly status = signal<SchedulerStatusResponse | null>(null);

  can(permission: string): boolean {
    return this.auth.can(permission);
  }

  ngOnInit(): void {
    const kpis: (Kpi & { source: Observable<number | null> })[] = [];
    const add = (label: string, icon: string, link: string, path: string, query: Record<string, unknown>, tone: Kpi['tone']) =>
      kpis.push({ label, icon, link, query, tone, value: null, source: this.count(path, query) });
    if (this.can(P.InvoicesView)) {
      add('Invoices this month', 'receipt_long', '/invoices', 'invoices', { billingYear: this.year, billingMonth: this.month }, 'neutral');
      add('Unpaid invoices', 'pending_actions', '/invoices', 'invoices', { outstandingOnly: true }, 'warning');
      add('Overdue invoices', 'warning', '/invoices', 'invoices', { invoiceStatus: 'Overdue' }, 'danger');
      add('Invoice emails failed', 'mark_email_unread', '/invoices', 'invoices', { invoiceStatus: 'EmailFailed' }, 'danger');
    }
    if (this.can(P.EmailView)) {
      add('Emails awaiting retry', 'schedule_send', '/email/outbox', 'email-outbox', { status: 'Failed' }, 'warning');
      add('Emails needing attention', 'error', '/email/outbox', 'email-outbox', { status: 'DeadLetter' }, 'danger');
    }
    this.kpis.set(kpis.map(({ source, ...kpi }) => kpi));
    kpis.forEach((kpi, index) =>
      kpi.source.subscribe((value) => this.kpis.update((list) => list.map((item, i) => (i === index ? { ...item, value } : item)))),
    );
    if (this.can(P.SchedulerView)) {
      this.api.get<SchedulerStatusResponse>('scheduler/status').subscribe({ next: (status) => this.status.set(status), error: () => undefined });
    }
  }

  private count(path: string, query: Record<string, unknown>): Observable<number | null> {
    return this.api.get<PagedResult<unknown>>(path, { ...query, pageSize: 1 }).pipe(
      map((result) => result.totalCount),
      catchError(() => of(null)),
    );
  }
}
