import { Component, OnDestroy, OnInit, inject, input, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { MatTabsModule } from '@angular/material/tabs';
import { Observable } from 'rxjs';
import { Api } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { Permissions } from '../../core/constants';
import { BankAccountResponse, HotelResponse } from '../../core/models';
import { Notify } from '../../core/notify';
import { Dialogs } from '../../shared/dialogs';
import { EntityForm } from '../../shared/entity-form';
import { PagedList, StatusChip } from '../../shared/list';
import { Loading, Pager } from '../../shared/pager';
import { BANK_ACCOUNT_FIELDS, HOTEL_FIELDS, NEW_HOTEL } from './fields';
import { todayIso } from '../../core/format';

@Component({
  selector: 'app-hotel-list',
  imports: [FormsModule, MatButtonModule, MatIconModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatTableModule, StatusChip, Pager, Loading],
  template: `
    <div class="page-header">
      <h1>Hotels</h1>
      <span class="spacer"></span>
      @if (canManage) {
        <button mat-flat-button type="button" (click)="create()"><mat-icon svgIcon="add" />New hotel</button>
      }
    </div>
    <div class="filters">
      <mat-form-field>
        <mat-label>Search</mat-label>
        <mat-icon matPrefix svgIcon="search" />
        <input matInput [(ngModel)]="filters.search" (keyup.enter)="list.search(filters)" placeholder="Code, name, city or GSTIN" />
      </mat-form-field>
      <mat-form-field>
        <mat-label>Status</mat-label>
        <mat-select [(ngModel)]="filters.isActive" (selectionChange)="list.search(filters)">
          <mat-option [value]="null">All</mat-option>
          <mat-option [value]="true">Active</mat-option>
          <mat-option [value]="false">Inactive</mat-option>
        </mat-select>
      </mat-form-field>
      <button mat-stroked-button type="button" (click)="list.search(filters)">Search</button>
    </div>
    <app-loading [active]="list.loading()" />
    <div class="table-wrap">
      <table mat-table [dataSource]="list.result().items">
        <ng-container matColumnDef="hotelCode">
          <th mat-header-cell *matHeaderCellDef>Code</th>
          <td mat-cell *matCellDef="let h">{{ h.hotelCode }}</td>
        </ng-container>
        <ng-container matColumnDef="displayName">
          <th mat-header-cell *matHeaderCellDef>Name</th>
          <td mat-cell *matCellDef="let h">
            {{ h.displayName }}<br /><small class="muted">{{ h.legalName }}</small>
          </td>
        </ng-container>
        <ng-container matColumnDef="city">
          <th mat-header-cell *matHeaderCellDef>City</th>
          <td mat-cell *matCellDef="let h">{{ h.city }}, {{ h.state }}</td>
        </ng-container>
        <ng-container matColumnDef="gstNumber">
          <th mat-header-cell *matHeaderCellDef>GSTIN</th>
          <td mat-cell *matCellDef="let h">{{ h.gstNumber }}</td>
        </ng-container>
        <ng-container matColumnDef="isActive">
          <th mat-header-cell *matHeaderCellDef>Status</th>
          <td mat-cell *matCellDef="let h"><app-status [value]="h.isActive ? 'Active' : 'Inactive'" /></td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns" class="clickable" (click)="open(row)"></tr>
        <tr class="mat-row" *matNoDataRow>
          <td class="mat-cell empty" [attr.colspan]="columns.length">No hotels found.</td>
        </tr>
      </table>
    </div>
    <app-pager [list]="list" />
  `,
})
export class HotelListPage implements OnInit {
  private readonly api = inject(Api);
  private readonly dialogs = inject(Dialogs);
  private readonly router = inject(Router);
  readonly canManage = inject(AuthService).can(Permissions.MasterDataManage);
  readonly list = new PagedList<HotelResponse>('hotels');
  readonly columns = ['hotelCode', 'displayName', 'city', 'gstNumber', 'isActive'];
  filters: { search: string; isActive: boolean | null } = { search: '', isActive: true };

  ngOnInit(): void {
    this.list.search(this.filters);
  }

  open(hotel: HotelResponse): void {
    void this.router.navigate(['/hotels', hotel.id]);
  }

  create(): void {
    this.dialogs
      .form<HotelResponse>({ title: 'New hotel', fields: HOTEL_FIELDS, value: NEW_HOTEL, save: (value) => this.api.post('hotels', value) })
      .subscribe((hotel) => hotel && this.open(hotel));
  }
}

@Component({
  selector: 'app-hotel-detail',
  imports: [RouterLink, MatButtonModule, MatIconModule, MatMenuModule, MatTableModule, MatTabsModule, EntityForm, StatusChip, Loading],
  template: `
    @if (hotel(); as h) {
      <div class="page-header">
        <div>
          <a routerLink="/hotels" class="back-link">Hotels</a>
          <h1>{{ h.displayName }} <app-status [value]="h.isActive ? 'Active' : 'Inactive'" /></h1>
          <p class="muted">{{ h.hotelCode }} · GSTIN {{ h.gstNumber }}</p>
        </div>
        <span class="spacer"></span>
        @if (canManage) {
          <button mat-stroked-button type="button" (click)="toggleActive(h)">{{ h.isActive ? 'Disable' : 'Enable' }}</button>
          <button mat-stroked-button type="button" class="danger-text" (click)="remove(h)">Delete</button>
        }
      </div>
      <mat-tab-group animationDuration="0ms">
        <mat-tab label="Details">
          <div class="tab-body">
            @for (version of [formVersion()]; track version) {
              <app-entity-form [fields]="fields" [value]="$any(h)" [readonly]="!canManage" (submitted)="save(h)" />
            }
            @if (canManage) {
              <div class="form-actions">
                <button mat-flat-button type="button" [disabled]="saving()" (click)="save(h)">Save changes</button>
              </div>
            }
          </div>
        </mat-tab>
        <mat-tab label="Bank accounts">
          <div class="tab-body">
            @if (canManage) {
              <div class="toolbar-row"><button mat-flat-button type="button" (click)="editAccount(null)"><mat-icon svgIcon="add" />Add bank account</button></div>
            }
            <div class="table-wrap">
              <table mat-table [dataSource]="accounts()">
                <ng-container matColumnDef="name">
                  <th mat-header-cell *matHeaderCellDef>Account</th>
                  <td mat-cell *matCellDef="let a">
                    {{ a.accountDisplayName }}
                    @if (a.isDefaultForInvoice) {
                      <app-status value="Approved" label="Default" />
                    }
                  </td>
                </ng-container>
                <ng-container matColumnDef="bank">
                  <th mat-header-cell *matHeaderCellDef>Bank</th>
                  <td mat-cell *matCellDef="let a">{{ a.bankName }}<br /><small class="muted">{{ a.ifscCode }} · {{ a.accountNumber }}</small></td>
                </ng-container>
                <ng-container matColumnDef="upi">
                  <th mat-header-cell *matHeaderCellDef>UPI</th>
                  <td mat-cell *matCellDef="let a">{{ a.upiId || '-' }}{{ a.includeUpiQrCodeOnInvoice ? ' (QR on invoice)' : '' }}</td>
                </ng-container>
                <ng-container matColumnDef="effective">
                  <th mat-header-cell *matHeaderCellDef>Effective</th>
                  <td mat-cell *matCellDef="let a">{{ a.effectiveFrom }} → {{ a.effectiveTo || 'open' }}</td>
                </ng-container>
                <ng-container matColumnDef="status">
                  <th mat-header-cell *matHeaderCellDef>Status</th>
                  <td mat-cell *matCellDef="let a"><app-status [value]="a.isActive ? 'Active' : 'Inactive'" /></td>
                </ng-container>
                <ng-container matColumnDef="actions">
                  <th mat-header-cell *matHeaderCellDef></th>
                  <td mat-cell *matCellDef="let a" class="actions-cell">
                    @if (canManage) {
                      <button mat-icon-button type="button" [matMenuTriggerFor]="menu" [attr.aria-label]="'Actions for ' + a.accountDisplayName">
                        <mat-icon svgIcon="more_vert" />
                      </button>
                      <mat-menu #menu="matMenu">
                        <button mat-menu-item type="button" (click)="editAccount(a)">Edit</button>
                        @if (!a.isDefaultForInvoice && a.isActive) {
                          <button mat-menu-item type="button" (click)="accountAction(a, 'set-default')">Make default</button>
                        }
                        <button mat-menu-item type="button" (click)="accountAction(a, a.isActive ? 'disable' : 'enable')">
                          {{ a.isActive ? 'Disable' : 'Enable' }}
                        </button>
                        <button mat-menu-item type="button" (click)="deleteAccount(a)">Delete</button>
                      </mat-menu>
                    }
                  </td>
                </ng-container>
                <tr mat-header-row *matHeaderRowDef="accountColumns"></tr>
                <tr mat-row *matRowDef="let row; columns: accountColumns"></tr>
                <tr class="mat-row" *matNoDataRow>
                  <td class="mat-cell empty" [attr.colspan]="accountColumns.length">No bank accounts. Invoices need a default account.</td>
                </tr>
              </table>
            </div>
          </div>
        </mat-tab>
        <mat-tab label="Logo and signature">
          <div class="tab-body image-grid">
            @for (kind of imageKinds; track kind.path) {
              <section class="image-card">
                <h3>{{ kind.label }}</h3>
                @if (images()[kind.path]; as url) {
                  <img [src]="url" [alt]="kind.label" />
                } @else {
                  <p class="muted">Not uploaded.</p>
                }
                @if (canManage) {
                  <input #file type="file" accept="image/png,image/jpeg" hidden (change)="upload(kind.path, file)" />
                  <button mat-stroked-button type="button" (click)="file.click()"><mat-icon svgIcon="upload" />Upload PNG or JPEG</button>
                }
              </section>
            }
          </div>
        </mat-tab>
      </mat-tab-group>
    } @else {
      <app-loading [active]="true" />
    }
  `,
})
export class HotelDetailPage implements OnInit, OnDestroy {
  readonly id = input.required<string>();
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  private readonly dialogs = inject(Dialogs);
  private readonly router = inject(Router);
  private readonly form = viewChild(EntityForm);
  readonly canManage = inject(AuthService).can(Permissions.MasterDataManage);
  readonly fields = HOTEL_FIELDS;
  readonly hotel = signal<HotelResponse | null>(null);
  readonly formVersion = signal(0);
  readonly accounts = signal<BankAccountResponse[]>([]);
  readonly images = signal<Record<string, string>>({});
  readonly saving = signal(false);
  readonly accountColumns = ['name', 'bank', 'upi', 'effective', 'status', 'actions'];
  readonly imageKinds = [
    { path: 'logo', label: 'Logo' },
    { path: 'signature', label: 'Authorised signature' },
  ];

  ngOnInit(): void {
    this.load();
    this.loadAccounts();
  }

  ngOnDestroy(): void {
    Object.values(this.images()).forEach((url) => URL.revokeObjectURL(url));
  }

  save(hotel: HotelResponse): void {
    const form = this.form();
    if (!form || !form.validate()) {
      return;
    }
    this.saving.set(true);
    this.api.put<HotelResponse>(`hotels/${hotel.id}`, { ...form.getValue(), rowVersion: hotel.rowVersion }).subscribe({
      next: (updated) => {
        this.saving.set(false);
        this.setHotel(updated);
        this.notify.success('Hotel saved.');
      },
      error: (error: unknown) => {
        this.saving.set(false);
        const message = form.applyServerError(error);
        if (message) {
          this.notify.error(error);
        }
      },
    });
  }

  toggleActive(hotel: HotelResponse): void {
    this.run(this.api.post<HotelResponse>(`hotels/${hotel.id}/${hotel.isActive ? 'disable' : 'enable'}`), (updated) => this.setHotel(updated));
  }

  remove(hotel: HotelResponse): void {
    this.dialogs
      .confirm({ title: 'Delete hotel', message: `Delete ${hotel.displayName}? Hotels with agreements or invoices cannot be deleted; disable them instead.`, confirmText: 'Delete', danger: true })
      .subscribe((confirmed) => {
        if (confirmed) {
          this.run(this.api.delete(`hotels/${hotel.id}`), () => void this.router.navigate(['/hotels']));
        }
      });
  }

  editAccount(account: BankAccountResponse | null): void {
    const base = `hotels/${this.id()}/bank-accounts`;
    this.dialogs
      .form<BankAccountResponse>({
        title: account ? 'Edit bank account' : 'Add bank account',
        fields: BANK_ACCOUNT_FIELDS,
        value: account ? { ...account } : { accountType: 'Current', includeBankDetailsOnInvoice: true, effectiveFrom: todayIso(), isDefaultForInvoice: this.accounts().length === 0 },
        save: (value) => (account ? this.api.put(`${base}/${account.id}`, { ...value, rowVersion: account.rowVersion }) : this.api.post(base, value)),
      })
      .subscribe((saved) => saved && this.loadAccounts());
  }

  accountAction(account: BankAccountResponse, action: string): void {
    this.run(this.api.post(`hotels/${this.id()}/bank-accounts/${account.id}/${action}`), () => this.loadAccounts());
  }

  deleteAccount(account: BankAccountResponse): void {
    this.dialogs.confirm({ title: 'Delete bank account', message: `Delete ${account.accountDisplayName}?`, confirmText: 'Delete', danger: true }).subscribe((confirmed) => {
      if (confirmed) {
        this.run(this.api.delete(`hotels/${this.id()}/bank-accounts/${account.id}`), () => this.loadAccounts());
      }
    });
  }

  upload(kind: string, input: HTMLInputElement): void {
    const file = input.files?.[0];
    input.value = '';
    if (!file) {
      return;
    }
    this.run(this.api.upload<HotelResponse>(`hotels/${this.id()}/${kind}`, file), (updated) => {
      this.hotel.set(updated);
      this.loadImage(kind);
    });
  }

  private load(): void {
    this.api.get<HotelResponse>(`hotels/${this.id()}`).subscribe({
      next: (hotel) => {
        this.setHotel(hotel);
        if (hotel.hasLogo) {
          this.loadImage('logo');
        }
        if (hotel.hasSignature) {
          this.loadImage('signature');
        }
      },
      error: (error: unknown) => this.notify.error(error),
    });
  }

  private setHotel(hotel: HotelResponse): void {
    this.hotel.set(hotel);
    this.formVersion.update((version) => version + 1);
  }

  private loadAccounts(): void {
    this.api.get<BankAccountResponse[]>(`hotels/${this.id()}/bank-accounts`).subscribe({
      next: (accounts) => this.accounts.set(accounts),
      error: (error: unknown) => this.notify.error(error),
    });
  }

  private loadImage(kind: string): void {
    this.api.file(`hotels/${this.id()}/${kind}`).subscribe({
      next: (file) => {
        const previous = this.images()[kind];
        if (previous) {
          URL.revokeObjectURL(previous);
        }
        this.images.update((images) => ({ ...images, [kind]: URL.createObjectURL(file.blob) }));
      },
      error: () => undefined,
    });
  }

  private run<T>(request: Observable<T>, done: (result: T) => void): void {
    request.subscribe({
      next: (result) => {
        done(result);
        this.notify.success('Done.');
      },
      error: (error: unknown) => this.notify.error(error),
    });
  }
}
