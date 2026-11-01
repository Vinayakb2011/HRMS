import { Component, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { EntityForm, FieldDef } from './entity-form';

const FIELDS: FieldDef[] = [
  { key: 'hotelCode', label: 'Hotel code', required: true, uppercase: true },
  { key: 'gstNumber', label: 'GSTIN', uppercase: true, pattern: '^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$', patternMessage: 'Bad GSTIN' },
  { key: 'notes', label: 'Notes', type: 'textarea' },
  { key: 'rate', label: 'Rate', type: 'number', min: 0, max: 50 },
  { key: 'currency', label: 'Currency', disabled: true },
  { key: 'runAt', label: 'Run at', type: 'time' },
  { key: 'enabled', label: 'Enabled', type: 'checkbox' },
];

@Component({
  imports: [EntityForm],
  template: `<app-entity-form [fields]="fields" [value]="value" />`,
})
class Host {
  fields = FIELDS;
  value: Record<string, unknown> = { hotelCode: 'gp01', currency: 'INR', runAt: '08:00:00', rate: 9 };
  readonly form = viewChild.required(EntityForm);
}

describe('EntityForm', () => {
  function create(): EntityForm {
    const fixture = TestBed.createComponent(Host);
    fixture.detectChanges();
    return fixture.componentInstance.form();
  }

  it('produces a clean request payload', () => {
    const form = create();
    form.form.patchValue({ hotelCode: '  gp01 ', gstNumber: '27aapfu0939f1zv', notes: '   ' });

    expect(form.validate()).toBe(true);
    expect(form.getValue()).toEqual({
      hotelCode: 'GP01',
      gstNumber: '27AAPFU0939F1ZV',
      notes: null,
      rate: 9,
      currency: 'INR',
      runAt: '08:00:00',
      enabled: false,
    });
  });

  it('validates required fields, patterns and ranges with readable messages', () => {
    const form = create();
    form.form.patchValue({ hotelCode: '', gstNumber: 'NOT-A-GSTIN', rate: 75 });

    expect(form.validate()).toBe(false);
    expect(form.errorOf(FIELDS[0])).toBe('Hotel code is required.');
    expect(form.errorOf(FIELDS[1])).toBe('Bad GSTIN');
    expect(form.errorOf(FIELDS[3])).toBe('Must be at most 50.');
  });

  it('shows API validation errors on the matching fields', () => {
    const form = create();
    const error = new HttpErrorResponse({ status: 400, error: { errors: { GstNumber: ['GSTIN checksum is invalid.'] } } });

    expect(form.applyServerError(error)).toBeNull();
    expect(form.errorOf(FIELDS[1])).toBe('GSTIN checksum is invalid.');
  });

  it('returns messages that do not belong to a field', () => {
    const form = create();
    const unmatched = new HttpErrorResponse({ status: 400, error: { errors: { 'Lines[0].Description': ['Description is required.'] } } });
    const conflict = new HttpErrorResponse({ status: 409, error: { title: 'Duplicate record', detail: 'Hotel code GP01 already exists.' } });

    expect(form.applyServerError(unmatched)).toBe('Description is required.');
    expect(form.applyServerError(conflict)).toBe('Hotel code GP01 already exists.');
  });
});
