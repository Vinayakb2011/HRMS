import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { Api } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { CHARGE_INVOICE_CATEGORIES, FieldOption, PASSWORD_HINT, ROLES } from '../../core/constants';
import { WordsPipe } from '../../core/format';
import { Lookups } from '../../core/lookups';
import { AuditLogResponse, InvoiceSequenceResponse, SettingResponse, UserResponse } from '../../core/models';
import { Notify } from '../../core/notify';
import { Dialogs } from '../../shared/dialogs';
import { PagedList, StatusChip } from '../../shared/list';
import { Loading, Pager } from '../../shared/pager';

const ROLE_OPTIONS: FieldOption[] = ROLES.map((role) => ({ value: role, label: role.replace(/([a-z])([A-Z])/g, '$1 $2') }));
const BASE = [FormsModule, MatButtonModule, MatIconModule, MatFormFieldModule, MatInputModule, MatMenuModule, MatSelectModule, MatTableModule, WordsPipe];

@Component({
  selector: 'app-users',
  imports: [...BASE, DatePipe, StatusChip, Loading, Pager],
  template: `
    <div class="page-header">
      <h1>Users</h1>
      <span class="spacer"></span>
      <button mat-flat-button type="button" (click)="create()"><mat-icon svgIcon="add" />New user</button>
    </div>
    <div class="filters">
      <mat-form-field>
        <mat-label>Search</mat-label>
        <mat-icon matPrefix svgIcon="search" />
        <input matInput [(ngModel)]="filters.search" (keyup.enter)="list.search(filters)" />
      </mat-form-field>
      <mat-form-field>
        <mat-label>Status</mat-label>
        <mat-select [(ngModel)]="filters.isActive" (selectionChange)="list.search(filters)">
          <mat-option [value]="null">All</mat-option>
          <mat-option [value]="true">Active</mat-option>
          <mat-option [value]="false">Disabled</mat-option>
        </mat-select>
      </mat-form-field>
    </div>
    <app-loading [active]="list.loading()" />
    <div class="table-wrap">
      <table mat-table [dataSource]="list.result().items">
        <ng-container matColumnDef="user">
          <th mat-header-cell *matHeaderCellDef>User</th>
          <td mat-cell *matCellDef="let u">{{ u.displayName }}<br /><small class="muted">{{ u.email }}</small></td>
        </ng-container>
        <ng-container matColumnDef="roles">
          <th mat-header-cell *matHeaderCellDef>Roles</th>
          <td mat-cell *matCellDef="let u">
            @for (role of u.roles; track role) {
              <span class="tag">{{ role | words }}</span>
            }
          </td>
        </ng-container>
        <ng-container matColumnDef="status">
          <th mat-header-cell *matHeaderCellDef>Status</th>
          <td mat-cell *matCellDef="let u">
            <app-status [value]="u.isActive ? 'Active' : 'Inactive'" [label]="u.isActive ? 'Active' : 'Disabled'" />
            @if (u.isLockedOut) {
              <app-status value="Locked" label="Locked out" />
            }
            @if (u.mustChangePassword) {
              <app-status value="Pending" label="Must change password" />
            }
          </td>
        </ng-container>
        <ng-container matColumnDef="lastLogin">
          <th mat-header-cell *matHeaderCellDef>Last sign-in</th>
          <td mat-cell *matCellDef="let u">{{ (u.lastLoginAt | date: 'dd-MMM-yyyy HH:mm') || 'Never' }}</td>
        </ng-container>
        <ng-container matColumnDef="actions">
          <th mat-header-cell *matHeaderCellDef></th>
          <td mat-cell *matCellDef="let u" class="actions-cell">
            <button mat-icon-button type="button" [matMenuTriggerFor]="menu" [attr.aria-label]="'Actions for ' + u.displayName">
              <mat-icon svgIcon="more_vert" />
            </button>
            <mat-menu #menu="matMenu">
              <button mat-menu-item type="button" (click)="editRoles(u)">Change roles</button>
              <button mat-menu-item type="button" (click)="resetPassword(u)">Set temporary password</button>
              @if (u.isLockedOut) {
                <button mat-menu-item type="button" (click)="action(u, 'unlock')">Unlock</button>
              }
              @if (u.id !== currentUserId) {
                <button mat-menu-item type="button" (click)="action(u, u.isActive ? 'disable' : 'enable')">{{ u.isActive ? 'Disable' : 'Enable' }}</button>
              }
            </mat-menu>
          </td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns"></tr>
      </table>
    </div>
    <app-pager [list]="list" />
  `,
})
export class UsersPage implements OnInit {
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  private readonly dialogs = inject(Dialogs);
  readonly currentUserId = inject(AuthService).user()?.id;
  readonly list = new PagedList<UserResponse>('users');
  readonly columns = ['user', 'roles', 'status', 'lastLogin', 'actions'];
  filters: { search: string; isActive: boolean | null } = { search: '', isActive: true };

  ngOnInit(): void {
    this.list.search(this.filters);
  }

  create(): void {
    this.dialogs
      .form<UserResponse>(
        {
          title: 'New user',
          intro: 'The user must change the temporary password at first sign-in. Share it through a separate channel.',
          fields: [
            { key: 'email', label: 'Email', type: 'email', required: true },
            { key: 'displayName', label: 'Name', required: true, maxLength: 100 },
            { key: 'roles', label: 'Roles', type: 'multiselect', required: true, options: ROLE_OPTIONS, wide: true },
            { key: 'temporaryPassword', label: 'Temporary password', type: 'password', required: true, hint: PASSWORD_HINT, wide: true },
          ],
          save: (value) => this.api.post('users', value),
        },
        '640px',
      )
      .subscribe((user) => {
        if (user) {
          this.notify.success(`User ${user.email} created.`);
          this.list.load();
        }
      });
  }

  editRoles(user: UserResponse): void {
    this.dialogs
      .form<UserResponse>(
        {
          title: `Roles for ${user.displayName}`,
          fields: [{ key: 'roles', label: 'Roles', type: 'multiselect', required: true, options: ROLE_OPTIONS, wide: true }],
          value: { roles: user.roles },
          save: (value) => this.api.put(`users/${user.id}/roles`, value),
        },
        '520px',
      )
      .subscribe((saved) => saved && this.list.load());
  }

  resetPassword(user: UserResponse): void {
    this.dialogs
      .form<UserResponse>(
        {
          title: `Temporary password for ${user.displayName}`,
          intro: 'Signs the user out everywhere. They must choose a new password at next sign-in.',
          fields: [{ key: 'temporaryPassword', label: 'Temporary password', type: 'password', required: true, hint: PASSWORD_HINT, wide: true }],
          save: (value) => this.api.post(`users/${user.id}/reset-password`, value),
        },
        '520px',
      )
      .subscribe((saved) => saved && this.notify.success('Temporary password set.'));
  }

  action(user: UserResponse, action: 'enable' | 'disable' | 'unlock'): void {
    this.api.post(`users/${user.id}/${action}`).subscribe({ next: () => this.list.load(), error: (e: unknown) => this.notify.error(e) });
  }
}

@Component({
  selector: 'app-audit-log',
  imports: [...BASE, DatePipe, Loading, Pager],
  template: `
    <div class="page-header"><h1>Audit log</h1></div>
    <p class="muted">Every change and sensitive action is recorded here and cannot be edited or deleted.</p>
    <div class="filters">
      <mat-form-field>
        <mat-label>User</mat-label>
        <input matInput [(ngModel)]="filters.userName" (keyup.enter)="search()" />
      </mat-form-field>
      <mat-form-field>
        <mat-label>Record type</mat-label>
        <input matInput [(ngModel)]="filters.entityType" (keyup.enter)="search()" placeholder="Invoice, Tenant, ..." />
      </mat-form-field>
      <mat-form-field>
        <mat-label>Record id</mat-label>
        <input matInput [(ngModel)]="filters.entityId" (keyup.enter)="search()" />
      </mat-form-field>
      <mat-form-field>
        <mat-label>Action</mat-label>
        <input matInput [(ngModel)]="filters.action" (keyup.enter)="search()" placeholder="Create, Update, Login, ..." />
      </mat-form-field>
      <mat-form-field class="narrow">
        <mat-label>From</mat-label>
        <input matInput type="date" [(ngModel)]="from" />
      </mat-form-field>
      <mat-form-field class="narrow">
        <mat-label>To</mat-label>
        <input matInput type="date" [(ngModel)]="to" />
      </mat-form-field>
      <button mat-stroked-button type="button" (click)="search()">Search</button>
    </div>
    <app-loading [active]="list.loading()" />
    <div class="table-wrap">
      <table mat-table [dataSource]="list.result().items" multiTemplateDataRows>
        <ng-container matColumnDef="time">
          <th mat-header-cell *matHeaderCellDef>When</th>
          <td mat-cell *matCellDef="let a">{{ a.timestampUtc | date: 'dd-MMM-yyyy HH:mm:ss' }}</td>
        </ng-container>
        <ng-container matColumnDef="user">
          <th mat-header-cell *matHeaderCellDef>User</th>
          <td mat-cell *matCellDef="let a">{{ a.userName || a.source }}<br /><small class="muted">{{ a.ipAddress }}</small></td>
        </ng-container>
        <ng-container matColumnDef="action">
          <th mat-header-cell *matHeaderCellDef>Action</th>
          <td mat-cell *matCellDef="let a">{{ a.action | words }}</td>
        </ng-container>
        <ng-container matColumnDef="entity">
          <th mat-header-cell *matHeaderCellDef>Record</th>
          <td mat-cell *matCellDef="let a">{{ a.entityType }}<br /><small class="muted">{{ a.entityId }}</small></td>
        </ng-container>
        <ng-container matColumnDef="reason">
          <th mat-header-cell *matHeaderCellDef>Reason</th>
          <td mat-cell *matCellDef="let a">{{ a.reason }}</td>
        </ng-container>
        <ng-container matColumnDef="details">
          <td mat-cell *matCellDef="let a" [attr.colspan]="columns.length" class="audit-details">
            @if (expanded() === a.id) {
              <div class="json-grid">
                @if (a.changedFieldsJson) {
                  <div><h4>Changed fields</h4><pre>{{ pretty(a.changedFieldsJson) }}</pre></div>
                }
                @if (a.oldValuesJson) {
                  <div><h4>Before</h4><pre>{{ pretty(a.oldValuesJson) }}</pre></div>
                }
                @if (a.newValuesJson) {
                  <div><h4>After</h4><pre>{{ pretty(a.newValuesJson) }}</pre></div>
                }
                <p class="muted">Source {{ a.source }} · correlation {{ a.correlationId || '-' }}</p>
              </div>
            }
          </td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns" class="clickable" (click)="toggle(row)"></tr>
        <tr mat-row *matRowDef="let row; columns: ['details']" class="detail-row"></tr>
      </table>
    </div>
    <app-pager [list]="list" />
  `,
})
export class AuditLogPage implements OnInit {
  readonly list = new PagedList<AuditLogResponse>('audit-logs');
  readonly columns = ['time', 'user', 'action', 'entity', 'reason'];
  readonly expanded = signal<string | null>(null);
  filters: { userName: string; entityType: string; entityId: string; action: string } = { userName: '', entityType: '', entityId: '', action: '' };
  from = '';
  to = '';

  ngOnInit(): void {
    this.search();
  }

  search(): void {
    this.list.search({
      ...this.filters,
      fromUtc: this.from ? new Date(`${this.from}T00:00:00`).toISOString() : null,
      toUtc: this.to ? new Date(`${this.to}T23:59:59.999`).toISOString() : null,
    });
  }

  toggle(entry: AuditLogResponse): void {
    this.expanded.update((current) => (current === entry.id ? null : entry.id));
  }

  pretty(json: string): string {
    try {
      return JSON.stringify(JSON.parse(json), null, 2);
    } catch {
      return json;
    }
  }
}

@Component({
  selector: 'app-settings',
  imports: [...BASE, DatePipe, Loading],
  template: `
    <div class="page-header"><h1>Billing settings</h1></div>
    <app-loading [active]="busy()" />
    <div class="table-wrap">
      <table mat-table [dataSource]="settings()">
        <ng-container matColumnDef="setting">
          <th mat-header-cell *matHeaderCellDef>Setting</th>
          <td mat-cell *matCellDef="let s">
            <strong>{{ s.key }}</strong><br /><small class="muted">{{ s.description }}</small>
          </td>
        </ng-container>
        <ng-container matColumnDef="value">
          <th mat-header-cell *matHeaderCellDef>Value</th>
          <td mat-cell *matCellDef="let s">
            @if (s.allowedValues?.length) {
              <mat-form-field class="cell-field">
                <mat-select [(ngModel)]="values[s.key]" [aria-label]="s.key">
                  @for (option of s.allowedValues; track option) {
                    <mat-option [value]="option">{{ option | words }}</mat-option>
                  }
                </mat-select>
              </mat-form-field>
            } @else {
              <mat-form-field class="cell-field">
                <input matInput [(ngModel)]="values[s.key]" [attr.aria-label]="s.key" />
              </mat-form-field>
            }
          </td>
        </ng-container>
        <ng-container matColumnDef="updated">
          <th mat-header-cell *matHeaderCellDef>Last changed</th>
          <td mat-cell *matCellDef="let s">{{ (s.updatedAt | date: 'dd-MMM-yyyy HH:mm') || 'Default' }} {{ s.updatedBy }}</td>
        </ng-container>
        <ng-container matColumnDef="actions">
          <th mat-header-cell *matHeaderCellDef></th>
          <td mat-cell *matCellDef="let s" class="actions-cell">
            @if (values[s.key] !== s.value) {
              <button mat-flat-button type="button" (click)="save(s)">Save</button>
            }
          </td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns"></tr>
      </table>
    </div>
  `,
})
export class SettingsPage implements OnInit {
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  readonly settings = signal<SettingResponse[]>([]);
  readonly busy = signal(false);
  readonly columns = ['setting', 'value', 'updated', 'actions'];
  values: Record<string, string> = {};

  ngOnInit(): void {
    this.load();
  }

  save(setting: SettingResponse): void {
    this.api.put<SettingResponse>(`settings/${encodeURIComponent(setting.key)}`, { value: this.values[setting.key] ?? '' }).subscribe({
      next: () => {
        this.notify.success('Setting saved.');
        this.load();
      },
      error: (e: unknown) => this.notify.error(e),
    });
  }

  private load(): void {
    this.busy.set(true);
    this.api.get<SettingResponse[]>('settings').subscribe({
      next: (settings) => {
        this.values = Object.fromEntries(settings.map((s) => [s.key, s.value]));
        this.settings.set(settings);
        this.busy.set(false);
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.notify.error(e);
      },
    });
  }
}

@Component({
  selector: 'app-invoice-sequences',
  imports: BASE,
  template: `
    <div class="page-header">
      <h1>Invoice numbering</h1>
      <span class="spacer"></span>
      @if (hotelId) {
        <button mat-flat-button type="button" (click)="edit(null)"><mat-icon svgIcon="add" />Add sequence</button>
      }
    </div>
    <p class="muted">
      Each hotel numbers every invoice category separately per financial year, without gaps. A number is never reused, even when an invoice is cancelled. Change
      the next number only when migrating from another system.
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
    </div>
    <div class="table-wrap">
      <table mat-table [dataSource]="sequences()">
        <ng-container matColumnDef="category">
          <th mat-header-cell *matHeaderCellDef>Category</th>
          <td mat-cell *matCellDef="let s">{{ s.invoiceCategory | words }}</td>
        </ng-container>
        <ng-container matColumnDef="year">
          <th mat-header-cell *matHeaderCellDef>Financial year</th>
          <td mat-cell *matCellDef="let s">{{ s.financialYear }}</td>
        </ng-container>
        <ng-container matColumnDef="next">
          <th mat-header-cell *matHeaderCellDef>Next number</th>
          <td mat-cell *matCellDef="let s"><code>{{ s.nextInvoiceNumberPreview }}</code></td>
        </ng-container>
        <ng-container matColumnDef="actions">
          <th mat-header-cell *matHeaderCellDef></th>
          <td mat-cell *matCellDef="let s" class="actions-cell"><button mat-button type="button" (click)="edit(s)">Edit</button></td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns"></tr>
        <tr class="mat-row" *matNoDataRow>
          <td class="mat-cell empty" [attr.colspan]="columns.length">No sequences yet. They are created automatically with default prefixes on first use.</td>
        </tr>
      </table>
    </div>
  `,
})
export class InvoiceSequencesPage implements OnInit {
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  private readonly dialogs = inject(Dialogs);
  private readonly lookups = inject(Lookups);
  readonly hotels = signal<FieldOption[]>([]);
  readonly sequences = signal<InvoiceSequenceResponse[]>([]);
  readonly columns = ['category', 'year', 'next', 'actions'];
  hotelId: string | null = null;

  ngOnInit(): void {
    this.lookups.hotels(false).subscribe((hotels) => {
      this.hotels.set(hotels);
      this.hotelId = (hotels[0]?.value as string | undefined) ?? null;
      this.load();
    });
  }

  load(): void {
    if (!this.hotelId) {
      return;
    }
    this.api.get<InvoiceSequenceResponse[]>('invoice-sequences', { hotelId: this.hotelId }).subscribe({
      next: (sequences) => this.sequences.set(sequences),
      error: (e: unknown) => this.notify.error(e),
    });
  }

  edit(sequence: InvoiceSequenceResponse | null): void {
    this.dialogs
      .form<InvoiceSequenceResponse>(
        {
          title: sequence ? `Numbering: ${sequence.invoiceCategory} ${sequence.financialYear}` : 'Add numbering sequence',
          fields: [
            { key: 'invoiceCategory', label: 'Category', type: 'select', required: true, options: [...CHARGE_INVOICE_CATEGORIES, 'Consolidated', 'CreditNote', 'DebitNote'], disabled: !!sequence },
            { key: 'financialYear', label: 'Financial year', required: true, pattern: '^\\d{4}(-\\d{2})?$', patternMessage: 'For example 2026-27', disabled: !!sequence },
            { key: 'prefix', label: 'Prefix', required: true, maxLength: 20, uppercase: true },
            { key: 'separator', label: 'Separator', required: true, pattern: '^[/-]{1,3}$', patternMessage: 'Use / or -' },
            { key: 'nextNumber', label: 'Next number', type: 'number', required: true, min: 1 },
            { key: 'paddingLength', label: 'Digits', type: 'number', required: true, min: 1, max: 10 },
          ],
          value: sequence ? { ...sequence } : { separator: '/', nextNumber: 1, paddingLength: 6 },
          save: (value) => this.api.put('invoice-sequences', { ...value, hotelId: this.hotelId, rowVersion: sequence?.rowVersion ?? 0 }),
        },
        '600px',
      )
      .subscribe((saved) => {
        if (saved) {
          this.notify.success(`Next number: ${saved.nextInvoiceNumberPreview}`);
          this.load();
        }
      });
  }
}
