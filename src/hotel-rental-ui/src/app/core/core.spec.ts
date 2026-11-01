import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { safeReturnUrl } from '../features/auth/auth-pages';
import { AuthService } from './auth.service';
import { describeError } from './notify';
import { formatInr, periodLabel } from './format';
import { splitWords } from './constants';
import { authGuard } from './guards';
import { HttpErrorResponse } from '@angular/common/http';

describe('authGuard', () => {
  let auth: AuthService;
  let router: Router;
  const state = { url: '/invoices?status=Overdue' } as RouterStateSnapshot;
  const route = (permission?: string) => ({ data: permission ? { permission } : {} }) as unknown as ActivatedRouteSnapshot;
  const run = (permission?: string) => TestBed.runInInjectionContext(() => authGuard(route(permission), state)) as boolean | UrlTree;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    auth = TestBed.inject(AuthService);
    router = TestBed.inject(Router);
  });

  function signInAs(permissions: string[], mustChangePassword = false): void {
    auth.user.set({ id: 'u1', email: 'a@hotel.test', displayName: 'A', roles: [], permissions, mustChangePassword });
  }

  it('sends anonymous users to sign-in and remembers where they were going', () => {
    expect(router.serializeUrl(run() as UrlTree)).toBe('/login?returnUrl=%2Finvoices%3Fstatus%3DOverdue');
  });

  it('forces a password change before anything else', () => {
    signInAs(['Invoices.View'], true);
    expect(router.serializeUrl(run('Invoices.View') as UrlTree)).toBe('/change-password');
  });

  it('checks the route permission', () => {
    signInAs(['Invoices.View']);
    expect(run('Invoices.View')).toBe(true);
    expect(router.serializeUrl(run('Users.Manage') as UrlTree)).toBe('/dashboard');
  });
});

describe('safeReturnUrl', () => {
  it('only allows paths inside the application', () => {
    expect(safeReturnUrl('/invoices/1')).toBe('/invoices/1');
    expect(safeReturnUrl('https://evil.example')).toBe('/dashboard');
    expect(safeReturnUrl('//evil.example')).toBe('/dashboard');
    expect(safeReturnUrl('/\\evil.example')).toBe('/dashboard');
    expect(safeReturnUrl(null)).toBe('/dashboard');
  });
});

describe('formatting', () => {
  it('uses Indian digit grouping for rupees', () => {
    expect(formatInr(826000)).toBe('₹8,26,000.00');
    expect(formatInr(12345678.5)).toBe('₹1,23,45,678.50');
    expect(formatInr(null)).toBe('');
  });

  it('labels billing months and enum values', () => {
    expect(periodLabel(2026, 11)).toBe('November 2026');
    expect(splitWords('QueuedForEmail')).toBe('Queued For Email');
  });
});

describe('describeError', () => {
  it('prefers field messages, then the problem detail', () => {
    const fields = new HttpErrorResponse({ status: 400, error: { title: 'One or more validation errors occurred.', errors: { GstNumber: ['GSTIN checksum is invalid.'] } } });
    const business = new HttpErrorResponse({ status: 422, error: { title: 'Business rule violation', detail: 'The invoice is already paid.' } });
    expect(describeError(fields)).toBe('GSTIN checksum is invalid.');
    expect(describeError(business)).toBe('The invoice is already paid.');
  });

  it('explains concurrency conflicts and unreachable servers', () => {
    expect(describeError(new HttpErrorResponse({ status: 409, error: { title: 'Concurrency conflict' } }))).toContain('Reload');
    expect(describeError(new HttpErrorResponse({ status: 0 }))).toContain('Cannot reach the server');
  });
});
