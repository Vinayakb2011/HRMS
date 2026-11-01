import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/** Requires a signed-in user whose password is current, plus the route's optional `permission`. */
export const authGuard: CanActivateFn = (route, state) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const user = auth.user();
  if (!user) {
    return router.createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
  }
  if (user.mustChangePassword) {
    return router.createUrlTree(['/change-password']);
  }
  const permission = route.data['permission'] as string | undefined;
  if (permission && !auth.can(permission)) {
    // The navigation menu only shows permitted pages, so this is reached through typed or stale links.
    return router.createUrlTree(['/dashboard']);
  }
  return true;
};

/** Allows any signed-in user, including one who must change the password. */
export const signedInGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.isSignedIn() ? true : inject(Router).createUrlTree(['/login']);
};

/** Keeps signed-in users away from the login and password-reset pages. */
export const anonymousGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.isSignedIn() ? inject(Router).createUrlTree(['/dashboard']) : true;
};
