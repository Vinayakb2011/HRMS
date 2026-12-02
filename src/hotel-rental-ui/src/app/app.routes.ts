import { Routes } from '@angular/router';
import { Permissions as P } from './core/constants';
import { anonymousGuard, authGuard, signedInGuard } from './core/guards';

const authPages = () => import('./features/auth/auth-pages');
const masters = () => import('./features/masters/tenants');
const invoices = () => import('./features/billing/invoices');
const billing = () => import('./features/billing/billing-run');
const email = () => import('./features/operations/email');
const admin = () => import('./features/admin/admin');
const reports = () => import('./features/reports/reports');

export const routes: Routes = [
  { path: 'login', title: 'Sign in', canActivate: [anonymousGuard], loadComponent: () => authPages().then((m) => m.LoginPage) },
  { path: 'forgot-password', title: 'Forgot password', canActivate: [anonymousGuard], loadComponent: () => authPages().then((m) => m.ForgotPasswordPage) },
  { path: 'reset-password', title: 'Reset password', canActivate: [anonymousGuard], loadComponent: () => authPages().then((m) => m.ResetPasswordPage) },
  { path: 'change-password', title: 'Change password', canActivate: [signedInGuard], loadComponent: () => authPages().then((m) => m.ChangePasswordPage) },
  {
    path: '',
    loadComponent: () => import('./layout/shell').then((m) => m.Shell),
    canActivate: [authGuard],
    canActivateChild: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      { path: 'dashboard', title: 'Dashboard', loadComponent: () => import('./features/dashboard/dashboard').then((m) => m.DashboardPage) },
      { path: 'hotels', title: 'Hotels', data: { permission: P.MasterDataView }, loadComponent: () => import('./features/masters/hotels').then((m) => m.HotelListPage) },
      { path: 'hotels/:id', title: 'Hotel', data: { permission: P.MasterDataView }, loadComponent: () => import('./features/masters/hotels').then((m) => m.HotelDetailPage) },
      { path: 'tenants', title: 'Tenants', data: { permission: P.MasterDataView }, loadComponent: () => masters().then((m) => m.TenantListPage) },
      { path: 'tenants/:id', title: 'Tenant', data: { permission: P.MasterDataView }, loadComponent: () => masters().then((m) => m.TenantDetailPage) },
      { path: 'agreements', title: 'Rental agreements', data: { permission: P.MasterDataView }, loadComponent: () => masters().then((m) => m.AgreementListPage) },
      { path: 'agreements/:id', title: 'Rental agreement', data: { permission: P.MasterDataView }, loadComponent: () => masters().then((m) => m.AgreementDetailPage) },
      { path: 'charge-types', title: 'Charge types', data: { permission: P.MasterDataView }, loadComponent: () => import('./features/masters/charge-types').then((m) => m.ChargeTypesPage) },
      { path: 'electricity', title: 'Electricity entry', data: { permission: P.MasterDataView }, loadComponent: () => import('./features/billing/electricity').then((m) => m.ElectricityPage) },
      { path: 'invoices', title: 'Invoices', data: { permission: P.InvoicesView }, loadComponent: () => invoices().then((m) => m.InvoiceListPage) },
      { path: 'invoices/:id', title: 'Invoice', data: { permission: P.InvoicesView }, loadComponent: () => invoices().then((m) => m.InvoiceDetailPage) },
      { path: 'billing-run', title: 'Run billing', data: { permission: P.BillingRun }, loadComponent: () => billing().then((m) => m.BillingRunPage) },
      { path: 'executions', title: 'Billing history', data: { permission: P.SchedulerView }, loadComponent: () => billing().then((m) => m.ExecutionListPage) },
      { path: 'executions/:id', title: 'Billing run', data: { permission: P.SchedulerView }, loadComponent: () => billing().then((m) => m.ExecutionDetailPage) },
      { path: 'reports', title: 'Reports', data: { permission: P.ReportsView }, loadComponent: () => reports().then((m) => m.ReportCatalogPage) },
      { path: 'reports/:code', title: 'Report', data: { permission: P.ReportsView }, loadComponent: () => reports().then((m) => m.ReportPage) },
      { path: 'scheduler', title: 'Scheduler', data: { permission: P.SchedulerView }, loadComponent: () => import('./features/operations/scheduler').then((m) => m.SchedulerPage) },
      { path: 'email/outbox', title: 'Email outbox', data: { permission: P.EmailView }, loadComponent: () => email().then((m) => m.EmailOutboxPage) },
      { path: 'email/templates', title: 'Email templates', data: { permission: P.ConfigurationManage }, loadComponent: () => email().then((m) => m.EmailTemplatesPage) },
      { path: 'email/settings', title: 'Email settings', data: { permission: P.ConfigurationManage }, loadComponent: () => email().then((m) => m.EmailSettingsPage) },
      { path: 'admin/users', title: 'Users', data: { permission: P.UsersManage }, loadComponent: () => admin().then((m) => m.UsersPage) },
      { path: 'admin/audit', title: 'Audit log', data: { permission: P.AuditView }, loadComponent: () => admin().then((m) => m.AuditLogPage) },
      { path: 'admin/settings', title: 'Billing settings', data: { permission: P.ConfigurationManage }, loadComponent: () => admin().then((m) => m.SettingsPage) },
      { path: 'admin/sequences', title: 'Invoice numbering', data: { permission: P.ConfigurationManage }, loadComponent: () => admin().then((m) => m.InvoiceSequencesPage) },
    ],
  },
  { path: '**', redirectTo: '' },
];
