import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, switchMap, throwError } from 'rxjs';
import { AUTH_BASE, AuthService } from './auth.service';
import { ProblemDetails } from './models';

/** The API requires this header on refresh/logout as a CSRF guard for the cookie-based endpoints. */
export const CLIENT_HEADER = 'X-HRMS-Client';
const NO_RETRY = ['login', 'refresh', 'logout', 'forgot-password', 'reset-password', 'change-password'].map((path) => AUTH_BASE + path);

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  if (!request.url.startsWith('/api/')) {
    return next(request);
  }

  const auth = inject(AuthService);
  const router = inject(Router);
  const prepare = (original: HttpRequest<unknown>) => {
    let headers = original.headers;
    if (original.url.startsWith(AUTH_BASE)) {
      headers = headers.set(CLIENT_HEADER, 'hrms-web');
    }
    const token = auth.token;
    if (token) {
      headers = headers.set('Authorization', `Bearer ${token}`);
    }
    return original.clone({ headers });
  };

  return next(prepare(request)).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse)) {
        return throwError(() => error);
      }
      if (error.status === 401 && auth.isSignedIn() && !NO_RETRY.includes(request.url)) {
        return auth.refresh().pipe(
          catchError(() => {
            auth.sessionExpired();
            return throwError(() => error);
          }),
          switchMap(() => next(prepare(request))),
        );
      }
      if (error.status === 403 && (error.error as ProblemDetails | null)?.type === 'password-change-required') {
        void router.navigate(['/change-password']);
      }
      return throwError(() => error);
    }),
  );
};
