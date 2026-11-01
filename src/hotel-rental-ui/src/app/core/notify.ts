import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ProblemDetails } from './models';

/** Turns an API error (RFC 9457 problem details) into a message suitable for users. */
export function describeError(error: unknown, fallback = 'The request failed.'): string {
  if (!(error instanceof HttpErrorResponse)) {
    return fallback;
  }
  if (error.status === 0) {
    return 'Cannot reach the server. Check the network connection and that the API is running.';
  }
  const problem = error.error as ProblemDetails | null;
  if (problem && typeof problem === 'object' && !(problem instanceof Blob)) {
    const fieldMessages = Object.values(problem.errors ?? {}).flat();
    if (fieldMessages.length > 0) {
      return fieldMessages.join(' ');
    }
    if (problem.title === 'Concurrency conflict') {
      return 'Someone else changed this record. Reload it and try again.';
    }
    if (problem.detail) {
      return problem.detail;
    }
    if (problem.title) {
      return problem.title;
    }
  }
  switch (error.status) {
    case 403:
      return 'You do not have permission for this action.';
    case 404:
      return 'The record was not found.';
    case 429:
      return 'Too many attempts. Wait a minute and try again.';
    default:
      return fallback;
  }
}

@Injectable({ providedIn: 'root' })
export class Notify {
  private readonly snackBar = inject(MatSnackBar);

  success(message: string): void {
    this.snackBar.open(message, 'OK', { duration: 4000 });
  }

  warn(message: string): void {
    this.snackBar.open(message, 'OK', { duration: 7000, panelClass: 'snack-warn' });
  }

  error(error: unknown, fallback?: string): void {
    this.snackBar.open(describeError(error, fallback), 'Dismiss', { duration: 12000, panelClass: 'snack-error' });
  }
}
