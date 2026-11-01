import { Component, Injectable, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Observable } from 'rxjs';
import { EntityForm, FieldDef, FormValue } from './entity-form';

export interface FormDialogData<T> {
  title: string;
  fields: FieldDef[];
  value?: FormValue | null;
  submitLabel?: string;
  intro?: string;
  save: (value: FormValue) => Observable<T>;
}

/** Create/edit dialog: validates, calls `save`, shows API errors in place and closes with the saved result. */
@Component({
  selector: 'app-form-dialog',
  imports: [MatDialogModule, MatButtonModule, EntityForm],
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    <mat-dialog-content>
      @if (data.intro) {
        <p class="muted">{{ data.intro }}</p>
      }
      <app-entity-form [fields]="data.fields" [value]="data.value ?? null" (submitted)="save()" />
      @if (error()) {
        <p class="form-error" role="alert">{{ error() }}</p>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close type="button" [disabled]="saving()">Cancel</button>
      <button mat-flat-button type="button" (click)="save()" [disabled]="saving()">{{ data.submitLabel ?? 'Save' }}</button>
    </mat-dialog-actions>
  `,
})
export class FormDialog<T> {
  readonly data = inject<FormDialogData<T>>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject<MatDialogRef<FormDialog<T>, T>>(MatDialogRef);
  private readonly form = viewChild.required(EntityForm);
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);

  save(): void {
    const form = this.form();
    if (this.saving() || !form.validate()) {
      return;
    }
    this.saving.set(true);
    this.error.set(null);
    this.data.save(form.getValue()).subscribe({
      next: (result) => this.dialogRef.close(result),
      error: (error: unknown) => {
        this.saving.set(false);
        this.error.set(form.applyServerError(error));
      },
    });
  }
}

export interface ConfirmData {
  title: string;
  message: string;
  confirmText?: string;
  danger?: boolean;
  /** Ask for a reason (required when `reasonRequired`). */
  reasonLabel?: string;
  reasonRequired?: boolean;
  /** Read-only key/value details; with `infoOnly` the dialog only has a Close button. */
  details?: { label: string; value: string }[];
  infoOnly?: boolean;
}

export interface ConfirmResult {
  reason: string;
}

@Component({
  selector: 'app-confirm-dialog',
  imports: [MatDialogModule, MatButtonModule, MatFormFieldModule, MatInputModule, FormsModule],
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    <mat-dialog-content>
      <p class="pre-line">{{ data.message }}</p>
      @if (data.details?.length) {
        <dl class="kv">
          @for (item of data.details; track item.label) {
            <dt>{{ item.label }}</dt>
            <dd>{{ item.value }}</dd>
          }
        </dl>
      }
      @if (data.reasonLabel) {
        <mat-form-field class="full">
          <mat-label>{{ data.reasonLabel }}</mat-label>
          <textarea matInput rows="3" [(ngModel)]="reason" maxlength="500" cdkFocusInitial></textarea>
        </mat-form-field>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      @if (data.infoOnly) {
        <button mat-flat-button mat-dialog-close type="button">Close</button>
      } @else {
        <button mat-button mat-dialog-close type="button">Cancel</button>
        <button
          mat-flat-button
          type="button"
          [class.danger]="data.danger"
          [disabled]="data.reasonRequired && !reason.trim()"
          (click)="confirm()"
        >
          {{ data.confirmText ?? 'Confirm' }}
        </button>
      }
    </mat-dialog-actions>
  `,
})
export class ConfirmDialog {
  readonly data = inject<ConfirmData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject<MatDialogRef<ConfirmDialog, ConfirmResult>>(MatDialogRef);
  reason = '';

  confirm(): void {
    this.dialogRef.close({ reason: this.reason.trim() });
  }
}

@Injectable({ providedIn: 'root' })
export class Dialogs {
  private readonly dialog = inject(MatDialog);

  form<T>(data: FormDialogData<T>, width = '820px'): Observable<T | undefined> {
    return this.dialog
      .open<FormDialog<T>, FormDialogData<T>, T>(FormDialog, { data, width, maxWidth: '96vw', autoFocus: 'first-tabbable' })
      .afterClosed();
  }

  confirm(data: ConfirmData): Observable<ConfirmResult | undefined> {
    return this.dialog.open<ConfirmDialog, ConfirmData, ConfirmResult>(ConfirmDialog, { data, width: '520px', maxWidth: '96vw' }).afterClosed();
  }

  info(title: string, details: { label: string; value: string }[], message = ''): void {
    this.dialog.open(ConfirmDialog, { data: { title, message, details, infoOnly: true } satisfies ConfirmData, width: '520px' });
  }
}
