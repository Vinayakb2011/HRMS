import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Api, openFile, saveFile } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { FieldOption, MONTH_OPTIONS, Permissions } from '../../core/constants';
import { InrPipe, PeriodPipe } from '../../core/format';
import { Lookups } from '../../core/lookups';
import { ElectricityEntryResponse, ElectricityWorkspaceResponse, ElectricityWorkspaceRow } from '../../core/models';
import { Notify } from '../../core/notify';
import { Dialogs } from '../../shared/dialogs';
import { StatusChip } from '../../shared/list';
import { Loading } from '../../shared/pager';

interface Draft {
  previousMeterReading: number | null;
  currentMeterReading: number | null;
  unitsConsumed: number | null;
  ratePerUnit: number | null;
  fixedCharge: number | null;
  manualTaxableAmount: number | null;
  sourceBillNumber: string;
  sourceBillDate: string;
  remarks: string;
}

interface EditableRow {
  row: ElectricityWorkspaceRow;
  draft: Draft;
  dirty: boolean;
  selected: boolean;
}

const LOCKED = new Set(['IncludedInInvoice']);

function draftOf(row: ElectricityWorkspaceRow): Draft {
  const entry = row.entry && row.entry.entryStatus !== 'Cancelled' ? row.entry : null;
  return {
    previousMeterReading: entry?.previousMeterReading ?? row.lastMonthReading,
    currentMeterReading: entry?.currentMeterReading ?? null,
    unitsConsumed: entry?.currentMeterReading === null || entry?.currentMeterReading === undefined ? (entry?.unitsConsumed ?? null) : null,
    ratePerUnit: entry?.ratePerUnit ?? null,
    fixedCharge: entry?.fixedCharge ?? null,
    manualTaxableAmount: entry && entry.ratePerUnit === null ? entry.manualTaxableAmount : null,
    sourceBillNumber: entry?.sourceBillNumber ?? '',
    sourceBillDate: entry?.sourceBillDate ?? '',
    remarks: entry?.remarks ?? '',
  };
}

@Component({
  selector: 'app-electricity',
  imports: [FormsModule, DatePipe, MatButtonModule, MatIconModule, MatCheckboxModule, MatFormFieldModule, MatInputModule, MatSelectModule, StatusChip, Loading, InrPipe, PeriodPipe],
  template: `
    <div class="page-header">
      <h1>Electricity entry</h1>
      <span class="spacer"></span>
      @if (canEnter && dirtyCount()) {
        <button mat-flat-button type="button" [disabled]="busy()" (click)="saveAll()"><mat-icon svgIcon="check_circle" />Save {{ dirtyCount() }} changed</button>
      }
      @if (canApprove && hasEntered()) {
        <button mat-stroked-button type="button" [disabled]="busy() || !selectedIds().length" (click)="approve(selectedIds())"><mat-icon svgIcon="fact_check" />Approve selected ({{ selectedIds().length }})</button>
      }
    </div>
    <p class="muted">
      Enter meter readings and the rate per unit, or a taxable amount, for each tenant with a monthly electricity charge. Entries must be approved before billing
      when approval is required.
    </p>
    <div class="filters">
      <mat-form-field>
        <mat-label>Hotel</mat-label>
        <mat-select [(ngModel)]="hotelId" (selectionChange)="load()">
          @for (hotel of hotels(); track hotel.value) {
            <mat-option [value]="hotel.value">{{ hotel.label }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field class="narrow">
        <mat-label>Month</mat-label>
        <mat-select [(ngModel)]="month" (selectionChange)="load()">
          @for (option of months; track option.value) {
            <mat-option [value]="option.value">{{ option.label }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field class="narrow">
        <mat-label>Year</mat-label>
        <input matInput type="number" [(ngModel)]="year" (change)="load()" />
      </mat-form-field>
    </div>
    <app-loading [active]="busy()" />
    @if (workspace(); as w) {
      <div class="summary-row">
        <span>{{ w.billingYear | period: w.billingMonth }}</span>
        <app-status value="Neutral" [label]="'Required ' + w.summary.required" />
        <app-status value="Pending" [label]="'Pending ' + w.summary.pending" />
        <app-status value="Entered" [label]="'Entered ' + w.summary.entered" />
        <app-status value="Approved" [label]="'Approved ' + w.summary.approved" />
        <app-status value="Skipped" [label]="'Skipped ' + w.summary.skipped" />
        @if (w.summary.invalid) {
          <app-status value="Error" [label]="'Needs setup ' + w.summary.invalid" />
        }
      </div>
      <div class="table-wrap">
        <table class="grid-table">
          <thead>
            <tr>
              <th><span class="visually-hidden">Select</span></th>
              <th>Tenant / unit</th>
              <th>Status</th>
              <th class="num">Previous</th>
              <th class="num">Current</th>
              <th class="num">Units</th>
              <th class="num">Rate / unit</th>
              <th class="num">Fixed ₹</th>
              <th class="num">or Taxable ₹</th>
              <th>Bill no. / date</th>
              <th class="num">Amount</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            @for (r of rows(); track r.row.rentalAgreementId + r.row.chargeTypeId) {
              <tr [class.dirty-row]="r.dirty">
                <td>
                  @if (r.row.entry?.entryStatus === 'Entered' && canApprove) {
                    <mat-checkbox [(ngModel)]="r.selected" (ngModelChange)="touch()" [aria-label]="'Select ' + r.row.tenantName" />
                  }
                </td>
                <td>
                  <strong>{{ r.row.tenantName }}</strong><br />
                  <small class="muted">{{ r.row.shopOrUnitNumber }} · {{ r.row.agreementNumber }} · {{ r.row.chargeTypeName }}</small>
                  @if (r.row.configurationIssue) {
                    <br /><small class="danger-text">{{ r.row.configurationIssue }}</small>
                  }
                  @if (r.row.entry?.skipReason) {
                    <br /><small class="muted">Skipped: {{ r.row.entry?.skipReason }}</small>
                  }
                </td>
                <td><app-status [value]="r.row.status" /></td>
                @if (editable(r)) {
                  <td><input class="cell-input" type="number" min="0" step="any" [(ngModel)]="r.draft.previousMeterReading" (ngModelChange)="mark(r)" aria-label="Previous reading" /></td>
                  <td><input class="cell-input" type="number" min="0" step="any" [(ngModel)]="r.draft.currentMeterReading" (ngModelChange)="mark(r)" aria-label="Current reading" /></td>
                  <td class="num">
                    @if (r.draft.currentMeterReading !== null && r.draft.previousMeterReading !== null) {
                      {{ r.draft.currentMeterReading - r.draft.previousMeterReading }}
                    } @else {
                      <input class="cell-input" type="number" min="0" step="any" [(ngModel)]="r.draft.unitsConsumed" (ngModelChange)="mark(r)" aria-label="Units consumed" />
                    }
                  </td>
                  <td><input class="cell-input" type="number" min="0" step="any" [(ngModel)]="r.draft.ratePerUnit" (ngModelChange)="mark(r)" aria-label="Rate per unit" /></td>
                  <td><input class="cell-input" type="number" min="0" step="any" [(ngModel)]="r.draft.fixedCharge" (ngModelChange)="mark(r)" aria-label="Fixed charge" /></td>
                  <td><input class="cell-input" type="number" min="0" step="any" [(ngModel)]="r.draft.manualTaxableAmount" (ngModelChange)="mark(r)" aria-label="Taxable amount" /></td>
                  <td>
                    <input class="cell-input wide-cell" [(ngModel)]="r.draft.sourceBillNumber" (ngModelChange)="mark(r)" maxlength="50" aria-label="Bill number" placeholder="Bill no." />
                    <input class="cell-input wide-cell" type="date" [(ngModel)]="r.draft.sourceBillDate" (ngModelChange)="mark(r)" aria-label="Bill date" />
                  </td>
                } @else {
                  <td class="num">{{ r.row.entry?.previousMeterReading }}</td>
                  <td class="num">{{ r.row.entry?.currentMeterReading }}</td>
                  <td class="num">{{ r.row.entry?.unitsConsumed }}</td>
                  <td class="num">{{ r.row.entry?.ratePerUnit }}</td>
                  <td class="num">{{ r.row.entry?.fixedCharge }}</td>
                  <td class="num"></td>
                  <td>{{ r.row.entry?.sourceBillNumber }} {{ r.row.entry?.sourceBillDate | date: 'dd-MMM-yyyy' }}</td>
                }
                <td class="num">{{ r.row.entry && r.row.entry.entryStatus !== 'Skipped' ? (r.row.entry.manualTaxableAmount | inr) : '' }}</td>
                <td class="actions-cell">
                  @if (editable(r) && r.dirty) {
                    <button mat-button type="button" (click)="save(r)">Save</button>
                  }
                  @if (canEnter && !locked(r) && r.row.status !== 'Skipped') {
                    <button mat-button type="button" (click)="skip(r)">Skip</button>
                  }
                  @if (r.row.entry; as entry) {
                    @if (canEnter && !locked(r) && entry.entryStatus !== 'Cancelled') {
                      <button mat-button type="button" (click)="cancel(entry)">Cancel</button>
                      <input #bill type="file" accept="application/pdf,image/png,image/jpeg" hidden (change)="upload(entry, bill)" />
                      <button mat-button type="button" (click)="bill.click()">Attach bill</button>
                    }
                    @if (entry.hasSourceDocument) {
                      <button mat-button type="button" (click)="viewBill(entry)">View bill</button>
                    }
                  }
                </td>
              </tr>
            } @empty {
              <tr>
                <td colspan="12" class="empty">No tenants need an electricity entry for this month.</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    }
  `,
})
export class ElectricityPage implements OnInit {
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  private readonly dialogs = inject(Dialogs);
  private readonly lookups = inject(Lookups);
  private readonly auth = inject(AuthService);
  readonly canEnter = this.auth.can(Permissions.ElectricityEnter);
  readonly canApprove = this.auth.can(Permissions.ElectricityApprove);
  readonly months = MONTH_OPTIONS;
  readonly hotels = signal<FieldOption[]>([]);
  readonly workspace = signal<ElectricityWorkspaceResponse | null>(null);
  readonly rows = signal<EditableRow[]>([]);
  readonly busy = signal(false);
  private readonly version = signal(0);
  readonly dirtyCount = computed(() => (this.version(), this.rows().filter((row) => row.dirty).length));
  readonly selectedIds = computed(() => (this.version(), this.rows().filter((row) => row.selected && row.row.entry).map((row) => row.row.entry!.id)));
  readonly hasEntered = computed(() => this.rows().some((row) => row.row.entry?.entryStatus === 'Entered'));
  hotelId: string | null = null;
  year = new Date().getFullYear();
  month = new Date().getMonth() + 1;

  ngOnInit(): void {
    this.lookups.hotels().subscribe((hotels) => {
      this.hotels.set(hotels);
      if (hotels.length > 0) {
        this.hotelId = hotels[0].value as string;
        this.load();
      }
    });
  }

  editable(row: EditableRow): boolean {
    return this.canEnter && !this.locked(row) && !row.row.configurationIssue;
  }

  locked(row: EditableRow): boolean {
    return LOCKED.has(row.row.entry?.entryStatus ?? '');
  }

  mark(row: EditableRow): void {
    row.dirty = true;
    this.touch();
  }

  touch(): void {
    this.version.update((value) => value + 1);
  }

  load(): void {
    if (!this.hotelId || !this.year || !this.month) {
      return;
    }
    this.busy.set(true);
    this.api.get<ElectricityWorkspaceResponse>('electricity-entries/workspace', { hotelId: this.hotelId, year: this.year, month: this.month }).subscribe({
      next: (workspace) => {
        this.workspace.set(workspace);
        this.rows.set(workspace.rows.map((row) => ({ row, draft: draftOf(row), dirty: false, selected: false })));
        this.busy.set(false);
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.notify.error(e);
      },
    });
  }

  save(row: EditableRow): void {
    this.busy.set(true);
    this.api.put<ElectricityEntryResponse>('electricity-entries', this.request(row)).subscribe({
      next: () => {
        this.notify.success(`Saved ${row.row.tenantName}.`);
        this.load();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.notify.error(e);
      },
    });
  }

  saveAll(): void {
    const entries = this.rows().filter((row) => row.dirty).map((row) => this.request(row));
    this.busy.set(true);
    this.api.put<ElectricityEntryResponse[]>('electricity-entries/bulk', { entries }).subscribe({
      next: (saved) => {
        this.notify.success(`Saved ${saved.length} entries.`);
        this.load();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.notify.error(e, 'Nothing was saved. Fix the highlighted problem and try again.');
      },
    });
  }

  approve(entryIds: string[]): void {
    this.busy.set(true);
    this.api.post<ElectricityEntryResponse[]>('electricity-entries/approve', { entryIds }).subscribe({
      next: (approved) => {
        this.notify.success(`Approved ${approved.length} entries.`);
        this.load();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.notify.error(e);
      },
    });
  }

  skip(row: EditableRow): void {
    this.dialogs
      .confirm({
        title: `Skip electricity for ${row.row.tenantName}`,
        message: 'No electricity charge will be billed to this tenant for the month.',
        reasonLabel: 'Reason',
        reasonRequired: true,
        confirmText: 'Skip',
      })
      .subscribe((result) => {
        if (result) {
          this.api
            .post('electricity-entries/skip', {
              rentalAgreementId: row.row.rentalAgreementId,
              chargeTypeId: row.row.chargeTypeId,
              billingYear: this.year,
              billingMonth: this.month,
              reason: result.reason,
            })
            .subscribe({ next: () => this.load(), error: (e: unknown) => this.notify.error(e) });
        }
      });
  }

  cancel(entry: ElectricityEntryResponse): void {
    this.dialogs.confirm({ title: 'Cancel entry', message: `Cancel the electricity entry for ${entry.tenantName}?`, confirmText: 'Cancel entry', danger: true }).subscribe((ok) => {
      if (ok) {
        this.api.post(`electricity-entries/${entry.id}/cancel`).subscribe({ next: () => this.load(), error: (e: unknown) => this.notify.error(e) });
      }
    });
  }

  upload(entry: ElectricityEntryResponse, input: HTMLInputElement): void {
    const file = input.files?.[0];
    input.value = '';
    if (file) {
      this.api.upload(`electricity-entries/${entry.id}/document`, file).subscribe({
        next: () => {
          this.notify.success('Bill attached.');
          this.load();
        },
        error: (e: unknown) => this.notify.error(e),
      });
    }
  }

  viewBill(entry: ElectricityEntryResponse): void {
    this.api.file(`electricity-entries/${entry.id}/document`).subscribe({
      next: (file) => (file.blob.type === 'application/pdf' ? openFile(file) : saveFile(file, 'electricity-bill')),
      error: (e: unknown) => this.notify.error(e),
    });
  }

  private request(row: EditableRow): Record<string, unknown> {
    const d = row.draft;
    const blank = (value: string) => (value.trim() === '' ? null : value.trim());
    return {
      rentalAgreementId: row.row.rentalAgreementId,
      chargeTypeId: row.row.chargeTypeId,
      billingYear: this.year,
      billingMonth: this.month,
      previousMeterReading: d.previousMeterReading,
      currentMeterReading: d.currentMeterReading,
      unitsConsumed: d.currentMeterReading !== null && d.previousMeterReading !== null ? null : d.unitsConsumed,
      ratePerUnit: d.ratePerUnit,
      fixedCharge: d.fixedCharge,
      manualTaxableAmount: d.ratePerUnit === null ? d.manualTaxableAmount : null,
      sourceBillNumber: blank(d.sourceBillNumber),
      sourceBillDate: blank(d.sourceBillDate),
      remarks: blank(d.remarks),
    };
  }
}
