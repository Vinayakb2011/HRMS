import { ChangeDetectorRef, Component, OnInit, inject, input, output } from '@angular/core';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidatorFn, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { FieldOption, enumOptions } from '../core/constants';
import { ProblemDetails } from '../core/models';
import { describeError } from '../core/notify';

export type FieldType = 'text' | 'email' | 'password' | 'number' | 'date' | 'time' | 'select' | 'multiselect' | 'checkbox' | 'textarea';

export interface FieldDef {
  key: string;
  label: string;
  type?: FieldType;
  required?: boolean;
  /** Plain strings are shown with spaces between words ("SeparateInvoice" -> "Separate Invoice"). */
  options?: readonly (string | FieldOption)[];
  hint?: string;
  pattern?: string;
  patternMessage?: string;
  maxLength?: number;
  min?: number;
  max?: number;
  /** Span the full row. */
  wide?: boolean;
  uppercase?: boolean;
  disabled?: boolean;
  /** Heading rendered before this field. */
  section?: string;
  onChange?: (value: unknown, form: FormGroup) => void;
}

export type FormValue = Record<string, unknown>;

/** Renders a responsive Material form from field definitions and maps API validation errors back onto fields. */
@Component({
  selector: 'app-entity-form',
  imports: [ReactiveFormsModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatCheckboxModule],
  template: `
    <form [formGroup]="form" class="form-grid" (ngSubmit)="submitted.emit()" novalidate>
      @for (field of fields(); track field.key) {
        @if (field.section) {
          <h3 class="form-section">{{ field.section }}</h3>
        }
        @switch (field.type ?? 'text') {
          @case ('checkbox') {
            <mat-checkbox class="form-check" [formControlName]="field.key">{{ field.label }}</mat-checkbox>
          }
          @case ('select') {
            <mat-form-field [class.wide]="field.wide">
              <mat-label>{{ field.label }}</mat-label>
              <mat-select [formControlName]="field.key">
                @if (!field.required) {
                  <mat-option [value]="null">-</mat-option>
                }
                @for (option of optionsOf(field); track option.value) {
                  <mat-option [value]="option.value">{{ option.label }}</mat-option>
                }
              </mat-select>
              @if (field.hint) {
                <mat-hint>{{ field.hint }}</mat-hint>
              }
              <mat-error>{{ errorOf(field) }}</mat-error>
            </mat-form-field>
          }
          @case ('multiselect') {
            <mat-form-field [class.wide]="field.wide">
              <mat-label>{{ field.label }}</mat-label>
              <mat-select [formControlName]="field.key" multiple>
                @for (option of optionsOf(field); track option.value) {
                  <mat-option [value]="option.value">{{ option.label }}</mat-option>
                }
              </mat-select>
              <mat-error>{{ errorOf(field) }}</mat-error>
            </mat-form-field>
          }
          @case ('textarea') {
            <mat-form-field class="wide">
              <mat-label>{{ field.label }}</mat-label>
              <textarea matInput rows="3" [formControlName]="field.key" [attr.maxlength]="field.maxLength ?? null"></textarea>
              @if (field.hint) {
                <mat-hint>{{ field.hint }}</mat-hint>
              }
              <mat-error>{{ errorOf(field) }}</mat-error>
            </mat-form-field>
          }
          @case ('number') {
            <mat-form-field [class.wide]="field.wide">
              <mat-label>{{ field.label }}</mat-label>
              <input matInput type="number" step="any" [formControlName]="field.key" [attr.min]="field.min ?? null" [attr.max]="field.max ?? null" />
              @if (field.hint) {
                <mat-hint>{{ field.hint }}</mat-hint>
              }
              <mat-error>{{ errorOf(field) }}</mat-error>
            </mat-form-field>
          }
          @default {
            <mat-form-field [class.wide]="field.wide">
              <mat-label>{{ field.label }}</mat-label>
              <input
                matInput
                [type]="field.type ?? 'text'"
                [formControlName]="field.key"
                [class.uppercase]="field.uppercase"
                [attr.maxlength]="field.maxLength ?? null"
                [attr.autocomplete]="field.type === 'password' ? 'new-password' : 'off'"
              />
              @if (field.hint) {
                <mat-hint>{{ field.hint }}</mat-hint>
              }
              <mat-error>{{ errorOf(field) }}</mat-error>
            </mat-form-field>
          }
        }
      }
      <button type="submit" hidden aria-hidden="true" tabindex="-1"></button>
    </form>
  `,
})
export class EntityForm implements OnInit {
  private readonly changeDetector = inject(ChangeDetectorRef);
  readonly fields = input.required<FieldDef[]>();
  readonly value = input<FormValue | null>(null);
  readonly readonly = input(false);
  readonly submitted = output<void>();
  readonly form = new FormGroup<Record<string, AbstractControl>>({});

  ngOnInit(): void {
    const initial = this.value() ?? {};
    for (const field of this.fields()) {
      const control = new FormControl(toControlValue(field, initial[field.key]), { validators: validatorsFor(field) });
      if (field.disabled || this.readonly()) {
        control.disable();
      }
      if (field.onChange) {
        const handler = field.onChange;
        control.valueChanges.subscribe((value) => handler(value, this.form));
      }
      this.form.addControl(field.key, control);
    }
  }

  optionsOf(field: FieldDef): FieldOption[] {
    return (field.options ?? []).map((option) => (typeof option === 'string' ? enumOptions([option])[0] : option));
  }

  errorOf(field: FieldDef): string {
    const errors = this.form.get(field.key)?.errors;
    if (!errors) {
      return '';
    }
    if (errors['server']) {
      return errors['server'] as string;
    }
    if (errors['required']) {
      return `${field.label} is required.`;
    }
    if (errors['pattern']) {
      return field.patternMessage ?? 'The format is not valid.';
    }
    if (errors['email']) {
      return 'Enter a valid email address.';
    }
    if (errors['min']) {
      return `Must be at least ${field.min}.`;
    }
    if (errors['max']) {
      return `Must be at most ${field.max}.`;
    }
    if (errors['maxlength']) {
      return `At most ${field.maxLength} characters.`;
    }
    return 'Invalid value.';
  }

  /** Marks every field touched and reports whether the form can be submitted. */
  validate(): boolean {
    this.form.markAllAsTouched();
    this.changeDetector.markForCheck();
    return this.form.valid;
  }

  /** Returns the request payload: trimmed text, null for blanks, upper-cased codes, disabled fields included. */
  getValue(): FormValue {
    const raw = this.form.getRawValue() as FormValue;
    const result: FormValue = {};
    for (const field of this.fields()) {
      let value = raw[field.key];
      if (typeof value === 'string') {
        value = value.trim();
        if (field.uppercase) {
          value = (value as string).toUpperCase();
        }
        if (value === '') {
          value = null;
        }
        if (field.type === 'time' && typeof value === 'string' && value.length === 5) {
          value = `${value}:00`;
        }
      }
      result[field.key] = value ?? (field.type === 'checkbox' ? false : null);
    }
    return result;
  }

  /** Shows field errors from a 400 response next to the fields; returns any message that belongs to the whole form. */
  applyServerError(error: unknown): string | null {
    const problem = error instanceof HttpErrorResponse ? (error.error as ProblemDetails | null) : null;
    const unmatched: string[] = [];
    for (const [key, messages] of Object.entries(problem?.errors ?? {})) {
      const control = this.form.get(key.charAt(0).toLowerCase() + key.slice(1));
      if (control) {
        control.setErrors({ server: messages.join(' ') });
        control.markAsTouched();
      } else {
        unmatched.push(...messages);
      }
    }
    this.changeDetector.markForCheck();
    if (problem?.errors && unmatched.length === 0) {
      return null;
    }
    return unmatched.length > 0 ? unmatched.join(' ') : describeError(error);
  }
}

function toControlValue(field: FieldDef, value: unknown): unknown {
  if (field.type === 'checkbox') {
    return value === true;
  }
  if (field.type === 'multiselect') {
    return Array.isArray(value) ? value : [];
  }
  if (field.type === 'time' && typeof value === 'string') {
    return value.slice(0, 5);
  }
  return value ?? (field.type === 'select' || field.type === 'number' ? null : '');
}

function validatorsFor(field: FieldDef): ValidatorFn[] {
  const validators: ValidatorFn[] = [];
  if (field.required) {
    validators.push(field.type === 'checkbox' ? Validators.requiredTrue : Validators.required);
  }
  if (field.pattern) {
    const pattern = new RegExp(field.pattern);
    validators.push((control) => {
      const value = typeof control.value === 'string' ? control.value.trim() : '';
      if (!value) {
        return null;
      }
      return pattern.test(field.uppercase ? value.toUpperCase() : value) ? null : { pattern: true };
    });
  }
  if (field.type === 'email') {
    validators.push(Validators.email);
  }
  if (field.min !== undefined) {
    validators.push(Validators.min(field.min));
  }
  if (field.max !== undefined) {
    validators.push(Validators.max(field.max));
  }
  if (field.maxLength !== undefined) {
    validators.push(Validators.maxLength(field.maxLength));
  }
  return validators;
}
