import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, defer, finalize, firstValueFrom, from, shareReplay, tap } from 'rxjs';
import { AuthResponse, CurrentUser } from './models';

export const AUTH_BASE = '/api/v1/auth/';
export const REFRESH_LOCK = 'hrms-session-refresh';

/**
 * Runs `work` while holding a lock shared by every tab of this site. Refresh tokens rotate on use and a
 * replayed token revokes the whole session, so two tabs must never refresh with the same cookie at once.
 * Browsers without the Web Locks API fall back to running immediately.
 */
export function withCrossTabLock<T>(work: () => Promise<T>): Promise<T> {
  const locks = (globalThis.navigator as Navigator | undefined)?.locks;
  return locks ? locks.request(REFRESH_LOCK, work) : work();
}

/**
 * Holds the session. The access token lives only in memory; the refresh token is an
 * HttpOnly cookie scoped to /api/v1/auth that JavaScript can never read.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private accessToken: string | null = null;
  private refreshInFlight: Observable<AuthResponse> | null = null;

  readonly user = signal<CurrentUser | null>(null);
  readonly isSignedIn = computed(() => this.user() !== null);

  get token(): string | null {
    return this.accessToken;
  }

  can(permission: string): boolean {
    return this.user()?.permissions.includes(permission) ?? false;
  }

  login(request: { email: string; password: string }): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${AUTH_BASE}login`, request).pipe(tap((response) => this.apply(response)));
  }

  /** Rotates the refresh cookie; concurrent callers in this tab share one request, other tabs wait their turn. */
  refresh(): Observable<AuthResponse> {
    this.refreshInFlight ??= defer(() =>
      from(withCrossTabLock(() => firstValueFrom(this.http.post<AuthResponse>(`${AUTH_BASE}refresh`, {})))),
    ).pipe(
      tap({ next: (response) => this.apply(response), error: () => this.clear() }),
      finalize(() => (this.refreshInFlight = null)),
      shareReplay(1),
    );
    return this.refreshInFlight;
  }

  /** Called once at start-up so a page reload keeps the session when the refresh cookie is valid. */
  async restoreSession(): Promise<void> {
    try {
      await firstValueFrom(this.refresh());
    } catch {
      // No active session; the guards send the user to the login page.
    }
  }

  changePassword(request: { currentPassword: string; newPassword: string }): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${AUTH_BASE}change-password`, request).pipe(tap((response) => this.apply(response)));
  }

  forgotPassword(email: string): Observable<unknown> {
    return this.http.post(`${AUTH_BASE}forgot-password`, { email });
  }

  resetPassword(request: { email: string; token: string; newPassword: string }): Observable<void> {
    return this.http.post<void>(`${AUTH_BASE}reset-password`, request);
  }

  logout(): void {
    this.http.post(`${AUTH_BASE}logout`, {}).subscribe({ error: () => undefined });
    this.clear();
    void this.router.navigate(['/login']);
  }

  sessionExpired(): void {
    const returnUrl = this.router.url;
    this.clear();
    void this.router.navigate(['/login'], { queryParams: { expired: 1, returnUrl } });
  }

  private apply(response: AuthResponse): void {
    this.accessToken = response.accessToken;
    this.user.set(response.user);
  }

  private clear(): void {
    this.accessToken = null;
    this.user.set(null);
  }
}
