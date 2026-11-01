import { HttpClient, HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { vi } from 'vitest';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';
import { AuthResponse } from './models';

function authResponse(token: string, mustChangePassword = false): AuthResponse {
  return {
    accessToken: token,
    accessTokenExpiresAt: new Date(Date.now() + 900_000).toISOString(),
    user: { id: 'u1', email: 'accounts@hotel.test', displayName: 'Accounts', roles: ['AccountsUser'], permissions: ['Invoices.View'], mustChangePassword },
  };
}

/** The refresh call resolves through a promise (cross-tab lock), so let microtasks run. */
const settle = () => new Promise<void>((resolve) => setTimeout(resolve, 0));

describe('authInterceptor', () => {
  let http: HttpClient;
  let controller: HttpTestingController;
  let auth: AuthService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpClient);
    controller = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
  });

  afterEach(() => controller.verify());

  function signIn(token = 'token-1'): void {
    auth.login({ email: 'accounts@hotel.test', password: 'secret' }).subscribe();
    controller.expectOne('/api/v1/auth/login').flush(authResponse(token));
  }

  it('keeps the access token in memory and sends it only to the API', () => {
    signIn();
    http.get('/api/v1/invoices').subscribe();
    http.get('/assets/config.json').subscribe();

    expect(controller.expectOne('/api/v1/invoices').request.headers.get('Authorization')).toBe('Bearer token-1');
    expect(controller.expectOne('/assets/config.json').request.headers.has('Authorization')).toBe(false);
    expect(JSON.stringify({ ...localStorage, ...sessionStorage })).not.toContain('token-1');
  });

  it('sends the client header that the cookie endpoints require', () => {
    auth.refresh().subscribe({ error: () => undefined });
    const refresh = controller.expectOne('/api/v1/auth/refresh');
    expect(refresh.request.headers.get('X-HRMS-Client')).toBe('hrms-web');
    refresh.flush(null, { status: 401, statusText: 'Unauthorized' });
  });

  it('refreshes once after a 401 and retries the request with the new token', async () => {
    signIn('old-token');
    const results: unknown[] = [];
    http.get('/api/v1/invoices').subscribe((result) => results.push(result));
    http.get('/api/v1/tenants').subscribe((result) => results.push(result));

    controller.expectOne('/api/v1/invoices').flush(null, { status: 401, statusText: 'Unauthorized' });
    controller.expectOne('/api/v1/tenants').flush(null, { status: 401, statusText: 'Unauthorized' });
    await settle();
    controller.expectOne('/api/v1/auth/refresh').flush(authResponse('new-token'));
    await settle();

    const retries = [controller.expectOne('/api/v1/invoices'), controller.expectOne('/api/v1/tenants')];
    retries.forEach((retry) => {
      expect(retry.request.headers.get('Authorization')).toBe('Bearer new-token');
      retry.flush({ ok: true });
    });
    expect(results).toEqual([{ ok: true }, { ok: true }]);
  });

  it('ends the session and returns to sign-in when the refresh is rejected', async () => {
    signIn();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    let failure: HttpErrorResponse | undefined;
    http.get('/api/v1/invoices').subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    controller.expectOne('/api/v1/invoices').flush(null, { status: 401, statusText: 'Unauthorized' });
    await settle();
    controller.expectOne('/api/v1/auth/refresh').flush(null, { status: 401, statusText: 'Unauthorized' });
    await settle();

    expect(failure?.status).toBe(401);
    expect(auth.user()).toBeNull();
    expect(auth.token).toBeNull();
    expect(navigate).toHaveBeenCalledWith(['/login'], expect.objectContaining({ queryParams: expect.objectContaining({ expired: 1 }) }));
  });

  it('does not try to refresh after a failed sign-in', () => {
    let failure: HttpErrorResponse | undefined;
    auth.login({ email: 'x@hotel.test', password: 'wrong' }).subscribe({ error: (error: HttpErrorResponse) => (failure = error) });
    controller.expectOne('/api/v1/auth/login').flush({ title: 'Authentication failed', detail: 'Invalid email or password.' }, { status: 401, statusText: 'Unauthorized' });

    expect(failure?.status).toBe(401);
    controller.expectNone('/api/v1/auth/refresh');
  });

  it('sends users who must change their password to the change-password page', () => {
    signIn();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    http.get('/api/v1/hotels').subscribe({ error: () => undefined });
    controller
      .expectOne('/api/v1/hotels')
      .flush({ type: 'password-change-required', title: 'Password change required' }, { status: 403, statusText: 'Forbidden' });

    expect(navigate).toHaveBeenCalledWith(['/change-password']);
  });

  it('restores the session from the refresh cookie at start-up and tolerates no session', async () => {
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const restored = auth.restoreSession();
    await settle();
    controller.expectOne('/api/v1/auth/refresh').flush(authResponse('restored'));
    await restored;
    expect(auth.user()?.email).toBe('accounts@hotel.test');

    auth.logout();
    controller.expectOne('/api/v1/auth/logout').flush(null);
    const none = auth.restoreSession();
    await settle();
    controller.expectOne('/api/v1/auth/refresh').flush(null, { status: 401, statusText: 'Unauthorized' });
    await none;
    expect(auth.user()).toBeNull();
  });

  it('holds a lock shared by all browser tabs while refreshing', async () => {
    const held: string[] = [];
    const request = vi.fn(async (name: string, work: () => Promise<unknown>) => {
      held.push(name);
      return work();
    });
    Object.defineProperty(navigator, 'locks', { value: { request }, configurable: true });
    try {
      const restored = auth.restoreSession();
      await settle();
      controller.expectOne('/api/v1/auth/refresh').flush(authResponse('tab-token'));
      await restored;

      expect(held).toEqual(['hrms-session-refresh']);
      expect(auth.token).toBe('tab-token');
    } finally {
      Reflect.deleteProperty(navigator, 'locks');
    }
  });
});
