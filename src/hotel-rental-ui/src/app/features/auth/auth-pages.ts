import { Component, inject, signal } from '@angular/core';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { AuthService } from '../../core/auth.service';
import { PASSWORD_HINT } from '../../core/constants';
import { Notify, describeError } from '../../core/notify';
import { Brand } from '../../shared/brand';

const AUTH_IMPORTS = [ReactiveFormsModule, RouterLink, MatCardModule, MatFormFieldModule, MatInputModule, MatButtonModule, MatProgressBarModule, Brand];

/** Only same-application paths are accepted, preventing open redirects through ?returnUrl=. */
export function safeReturnUrl(url: string | null): string {
  return url && url.startsWith('/') && !url.startsWith('//') && !url.startsWith('/\\') ? url : '/dashboard';
}

function passwordsMatch(group: AbstractControl): ValidationErrors | null {
  const value = group.value as { newPassword: string; confirmPassword: string };
  return value.newPassword === value.confirmPassword ? null : { mismatch: true };
}

@Component({
  selector: 'app-login',
  imports: AUTH_IMPORTS,
  template: `
    <div class="auth-page">
      <mat-card class="auth-card">
        <app-brand class="auth-brand" [compact]="true" />
        <mat-card-header>
          <mat-card-title>Welcome back</mat-card-title>
          <mat-card-subtitle>Sign in to Hotel Rental Invoice Management</mat-card-subtitle>
        </mat-card-header>
        <div class="loading-slot">
          @if (busy()) {
            <mat-progress-bar mode="indeterminate" />
          }
        </div>
        <mat-card-content>
          @if (notice) {
            <p class="info-banner">{{ notice }}</p>
          }
          <form [formGroup]="form" (ngSubmit)="submit()">
            <mat-form-field class="full">
              <mat-label>Email</mat-label>
              <input matInput type="email" formControlName="email" autocomplete="username" />
            </mat-form-field>
            <mat-form-field class="full">
              <mat-label>Password</mat-label>
              <input matInput type="password" formControlName="password" autocomplete="current-password" />
            </mat-form-field>
            @if (error()) {
              <p class="form-error" role="alert">{{ error() }}</p>
            }
            <button mat-flat-button class="full" type="submit" [disabled]="busy()">Sign in</button>
          </form>
          <p class="auth-links"><a routerLink="/forgot-password">Forgot password?</a></p>
        </mat-card-content>
      </mat-card>
    </div>
  `,
})
export class LoginPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly params = inject(ActivatedRoute).snapshot.queryParamMap;
  readonly form = new FormGroup({
    email: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.email] }),
    password: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
  });
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly notice = this.params.get('expired')
    ? 'Your session has expired. Sign in again.'
    : this.params.get('reset')
      ? 'Your password was changed. Sign in with the new password.'
      : null;

  submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    this.auth.login(this.form.getRawValue()).subscribe({
      next: (response) =>
        void this.router.navigateByUrl(response.user.mustChangePassword ? '/change-password' : safeReturnUrl(this.params.get('returnUrl'))),
      error: (error: unknown) => {
        this.busy.set(false);
        this.form.controls.password.reset();
        this.error.set(describeError(error, 'Sign-in failed.'));
      },
    });
  }
}

@Component({
  selector: 'app-forgot-password',
  imports: AUTH_IMPORTS,
  template: `
    <div class="auth-page">
      <mat-card class="auth-card">
        <app-brand class="auth-brand" [compact]="true" />
        <mat-card-header><mat-card-title>Reset your password</mat-card-title></mat-card-header>
        <mat-card-content>
          @if (sent()) {
            <p class="info-banner">If an active account uses that email address, a reset link has been sent. The link is valid for 2 hours.</p>
          } @else {
            <p class="muted">Enter your account email. We will email you a link to choose a new password.</p>
            <form (ngSubmit)="submit()">
              <mat-form-field class="full">
                <mat-label>Email</mat-label>
                <input matInput type="email" [formControl]="email" autocomplete="username" />
              </mat-form-field>
              @if (error()) {
                <p class="form-error" role="alert">{{ error() }}</p>
              }
              <button mat-flat-button class="full" type="submit" [disabled]="busy()">Send reset link</button>
            </form>
          }
          <p class="auth-links"><a routerLink="/login">Back to sign in</a></p>
        </mat-card-content>
      </mat-card>
    </div>
  `,
})
export class ForgotPasswordPage {
  private readonly auth = inject(AuthService);
  readonly email = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.email] });
  readonly busy = signal(false);
  readonly sent = signal(false);
  readonly error = signal<string | null>(null);

  submit(): void {
    if (this.email.invalid) {
      this.email.markAsTouched();
      return;
    }
    this.busy.set(true);
    this.auth.forgotPassword(this.email.value.trim()).subscribe({
      next: () => this.sent.set(true),
      error: (error: unknown) => {
        this.busy.set(false);
        this.error.set(describeError(error));
      },
    });
  }
}

@Component({
  selector: 'app-reset-password',
  imports: AUTH_IMPORTS,
  template: `
    <div class="auth-page">
      <mat-card class="auth-card">
        <app-brand class="auth-brand" [compact]="true" />
        <mat-card-header><mat-card-title>Choose a new password</mat-card-title></mat-card-header>
        <mat-card-content>
          @if (!email || !token) {
            <p class="form-error">This reset link is incomplete. Request a new link.</p>
          } @else {
            <p class="muted">Account: {{ email }}</p>
            <form [formGroup]="form" (ngSubmit)="submit()">
              <mat-form-field class="full">
                <mat-label>New password</mat-label>
                <input matInput type="password" formControlName="newPassword" autocomplete="new-password" />
                <mat-hint>{{ hint }}</mat-hint>
              </mat-form-field>
              <mat-form-field class="full">
                <mat-label>Confirm new password</mat-label>
                <input matInput type="password" formControlName="confirmPassword" autocomplete="new-password" />
              </mat-form-field>
              @if (form.hasError('mismatch') && form.controls.confirmPassword.touched) {
                <p class="form-error">The passwords do not match.</p>
              }
              @if (error()) {
                <p class="form-error" role="alert">{{ error() }}</p>
              }
              <button mat-flat-button class="full" type="submit" [disabled]="busy()">Set password</button>
            </form>
          }
          <p class="auth-links"><a routerLink="/forgot-password">Request a new link</a> · <a routerLink="/login">Sign in</a></p>
        </mat-card-content>
      </mat-card>
    </div>
  `,
})
export class ResetPasswordPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly params = inject(ActivatedRoute).snapshot.queryParamMap;
  readonly email = this.params.get('email');
  readonly token = this.params.get('token');
  readonly hint = PASSWORD_HINT;
  readonly form = new FormGroup(
    {
      newPassword: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.minLength(12)] }),
      confirmPassword: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    },
    { validators: passwordsMatch },
  );
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  submit(): void {
    if (this.form.invalid || !this.email || !this.token) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    this.auth.resetPassword({ email: this.email, token: this.token, newPassword: this.form.controls.newPassword.value }).subscribe({
      next: () => void this.router.navigate(['/login'], { queryParams: { reset: 1 } }),
      error: (error: unknown) => {
        this.busy.set(false);
        this.error.set(describeError(error));
      },
    });
  }
}

@Component({
  selector: 'app-change-password',
  imports: AUTH_IMPORTS,
  template: `
    <div class="auth-page">
      <mat-card class="auth-card">
        <app-brand class="auth-brand" [compact]="true" />
        <mat-card-header><mat-card-title>Change password</mat-card-title></mat-card-header>
        <mat-card-content>
          @if (auth.user()?.mustChangePassword) {
            <p class="info-banner">You must choose a new password before using the application.</p>
          }
          <form [formGroup]="form" (ngSubmit)="submit()">
            <mat-form-field class="full">
              <mat-label>Current password</mat-label>
              <input matInput type="password" formControlName="currentPassword" autocomplete="current-password" />
            </mat-form-field>
            <mat-form-field class="full">
              <mat-label>New password</mat-label>
              <input matInput type="password" formControlName="newPassword" autocomplete="new-password" />
              <mat-hint>{{ hint }}</mat-hint>
            </mat-form-field>
            <mat-form-field class="full">
              <mat-label>Confirm new password</mat-label>
              <input matInput type="password" formControlName="confirmPassword" autocomplete="new-password" />
            </mat-form-field>
            @if (form.hasError('mismatch') && form.controls.confirmPassword.touched) {
              <p class="form-error">The passwords do not match.</p>
            }
            @if (error()) {
              <p class="form-error" role="alert">{{ error() }}</p>
            }
            <button mat-flat-button class="full" type="submit" [disabled]="busy()">Change password</button>
          </form>
          <p class="auth-links">
            @if (!auth.user()?.mustChangePassword) {
              <a routerLink="/dashboard">Back to the application</a> ·
            }
            <a href="" (click)="$event.preventDefault(); auth.logout()">Sign out</a>
          </p>
        </mat-card-content>
      </mat-card>
    </div>
  `,
})
export class ChangePasswordPage {
  readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly notify = inject(Notify);
  readonly hint = PASSWORD_HINT;
  readonly form = new FormGroup(
    {
      currentPassword: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
      newPassword: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.minLength(12)] }),
      confirmPassword: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    },
    { validators: passwordsMatch },
  );
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    const { currentPassword, newPassword } = this.form.getRawValue();
    this.auth.changePassword({ currentPassword, newPassword }).subscribe({
      next: () => {
        this.notify.success('Password changed.');
        void this.router.navigate(['/dashboard']);
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.error.set(describeError(error));
      },
    });
  }
}
