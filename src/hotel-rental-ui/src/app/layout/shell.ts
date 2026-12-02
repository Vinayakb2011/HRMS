import { Component, computed, effect, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { BreakpointObserver } from '@angular/cdk/layout';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatDividerModule } from '@angular/material/divider';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatTooltipModule } from '@angular/material/tooltip';
import { filter, map } from 'rxjs';
import { AuthService } from '../core/auth.service';
import { Permissions as P, splitWords } from '../core/constants';
import { AppIcons } from '../core/icons';
import { ThemeService } from '../core/theme';
import { Brand } from '../shared/brand';

interface NavItem {
  path: string;
  label: string;
  icon: string;
  permission?: string;
}

const NAVIGATION: { title: string; items: NavItem[] }[] = [
  { title: 'Overview', items: [{ path: '/dashboard', label: 'Dashboard', icon: 'dashboard' }] },
  {
    title: 'Masters',
    items: [
      { path: '/hotels', label: 'Hotels', icon: 'apartment', permission: P.MasterDataView },
      { path: '/tenants', label: 'Tenants', icon: 'storefront', permission: P.MasterDataView },
      { path: '/agreements', label: 'Rental agreements', icon: 'contract', permission: P.MasterDataView },
      { path: '/charge-types', label: 'Charge types', icon: 'sell', permission: P.MasterDataView },
    ],
  },
  {
    title: 'Billing',
    items: [
      { path: '/electricity', label: 'Electricity entry', icon: 'bolt', permission: P.MasterDataView },
      { path: '/invoices', label: 'Invoices', icon: 'receipt_long', permission: P.InvoicesView },
      { path: '/billing-run', label: 'Run billing', icon: 'play_circle', permission: P.BillingRun },
      { path: '/executions', label: 'Billing history', icon: 'history', permission: P.SchedulerView },
      { path: '/reports', label: 'Reports', icon: 'bar_chart', permission: P.ReportsView },
    ],
  },
  {
    title: 'Operations',
    items: [
      { path: '/scheduler', label: 'Scheduler', icon: 'schedule', permission: P.SchedulerView },
      { path: '/email/outbox', label: 'Email outbox', icon: 'outgoing_mail', permission: P.EmailView },
    ],
  },
  {
    title: 'Administration',
    items: [
      { path: '/admin/users', label: 'Users', icon: 'manage_accounts', permission: P.UsersManage },
      { path: '/admin/audit', label: 'Audit log', icon: 'fact_check', permission: P.AuditView },
      { path: '/admin/settings', label: 'Billing settings', icon: 'tune', permission: P.ConfigurationManage },
      { path: '/admin/sequences', label: 'Invoice numbering', icon: 'pin', permission: P.ConfigurationManage },
      { path: '/email/templates', label: 'Email templates', icon: 'edit_note', permission: P.ConfigurationManage },
      { path: '/email/settings', label: 'Email settings', icon: 'alternate_email', permission: P.ConfigurationManage },
    ],
  },
];

@Component({
  selector: 'app-shell',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatSidenavModule,
    MatButtonModule,
    MatIconModule,
    MatMenuModule,
    MatTooltipModule,
    MatDividerModule,
    Brand,
  ],
  template: `
    <mat-sidenav-container class="shell">
      <mat-sidenav class="shell-nav" [mode]="handset() ? 'over' : 'side'" [opened]="navOpen()" (openedChange)="navOpen.set($event)">
        <div class="shell-nav-header"><app-brand /></div>
        <nav aria-label="Main" class="shell-nav-body">
          @for (group of groups(); track group.title) {
            <h3 class="nav-group">{{ group.title }}</h3>
            @for (item of group.items; track item.path) {
              <a class="nav-item" [routerLink]="item.path" routerLinkActive="active">
                <mat-icon [svgIcon]="item.icon" />
                <span>{{ item.label }}</span>
              </a>
            }
          }
        </nav>
      </mat-sidenav>
      <mat-sidenav-content class="shell-content">
        <header class="shell-toolbar">
          <button mat-icon-button type="button" (click)="navOpen.set(!navOpen())" [attr.aria-label]="navOpen() ? 'Hide menu' : 'Show menu'">
            <mat-icon svgIcon="menu" />
          </button>
          <nav class="breadcrumb" aria-label="Breadcrumb">
            @if (crumb(); as c) {
              <span class="muted">{{ c.group }}</span>
              <mat-icon svgIcon="chevron_right" class="crumb-sep" />
              @if (c.detail) {
                <a [routerLink]="c.path">{{ c.label }}</a>
                <mat-icon svgIcon="chevron_right" class="crumb-sep" />
                <span>Details</span>
              } @else {
                <span>{{ c.label }}</span>
              }
            }
          </nav>
          <span class="spacer"></span>
          <button
            mat-icon-button
            type="button"
            (click)="theme.toggle()"
            [matTooltip]="theme.mode() === 'dark' ? 'Switch to light theme' : 'Switch to dark theme'"
            [attr.aria-label]="theme.mode() === 'dark' ? 'Switch to light theme' : 'Switch to dark theme'"
          >
            <mat-icon [svgIcon]="theme.mode() === 'dark' ? 'light_mode' : 'dark_mode'" />
          </button>
          <button class="user-button" type="button" [matMenuTriggerFor]="account" aria-label="Account menu">
            <span class="avatar">{{ initials() }}</span>
            <span class="user-text">
              <strong>{{ user()?.displayName }}</strong>
              <small>{{ primaryRole() }}</small>
            </span>
          </button>
          <mat-menu #account="matMenu" xPosition="before">
            <div class="menu-caption">
              <strong>{{ user()?.displayName }}</strong><br />{{ user()?.email }}
            </div>
            <mat-divider />
            <a mat-menu-item routerLink="/change-password"><mat-icon svgIcon="lock_reset" />Change password</a>
            <button mat-menu-item type="button" (click)="logout()"><mat-icon svgIcon="logout" />Sign out</button>
          </mat-menu>
        </header>
        <main class="page">
          <router-outlet />
        </main>
      </mat-sidenav-content>
    </mat-sidenav-container>
  `,
})
export class Shell {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly theme = inject(ThemeService);
  readonly user = this.auth.user;
  readonly handset = toSignal(inject(BreakpointObserver).observe('(max-width: 1023.98px)').pipe(map((state) => state.matches)), {
    initialValue: false,
  });
  readonly navOpen = signal(true);
  private readonly url = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map((event) => event.urlAfterRedirects),
    ),
    { initialValue: this.router.url },
  );

  readonly groups = computed(() => {
    this.user();
    return NAVIGATION.map((group) => ({
      title: group.title,
      items: group.items.filter((item) => !item.permission || this.auth.can(item.permission)),
    })).filter((group) => group.items.length > 0);
  });

  readonly crumb = computed(() => {
    const path = this.url().split('?')[0];
    for (const group of NAVIGATION) {
      const item = group.items.find((candidate) => path === candidate.path || path.startsWith(`${candidate.path}/`));
      if (item) {
        return { group: group.title, label: item.label, path: item.path, detail: path !== item.path };
      }
    }
    return null;
  });

  readonly initials = computed(() =>
    (this.user()?.displayName ?? '?')
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((part) => part[0].toUpperCase())
      .join(''),
  );

  readonly primaryRole = computed(() => splitWords(this.user()?.roles[0] ?? ''));

  constructor() {
    inject(AppIcons);
    effect(() => this.navOpen.set(!this.handset()));
    this.router.events.pipe(filter((event) => event instanceof NavigationEnd)).subscribe(() => {
      if (this.handset()) {
        this.navOpen.set(false);
      }
    });
  }

  logout(): void {
    this.auth.logout();
  }
}
