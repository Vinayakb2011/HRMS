import { Component, Injectable, OnInit, inject, input, signal, viewChild } from '@angular/core';
import { DatePipe } from '@angular/common';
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
import { Observable, forkJoin, switchMap } from 'rxjs';
import { Api, openFile, saveFile } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { AGREEMENT_STATUSES, FieldOption, Permissions, TENANT_TYPES } from '../../core/constants';
import { InrPipe, todayIso } from '../../core/format';
import { Lookups } from '../../core/lookups';
import {
  ChargeConfigurationResponse,
  ChargePreviewResponse,
  ChargeTypeResponse,
  OpeningBalanceResponse,
  RentalAgreementResponse,
  TenantResponse,
} from '../../core/models';
import { Notify } from '../../core/notify';
import { Dialogs } from '../../shared/dialogs';
import { EntityForm, FormValue } from '../../shared/entity-form';
import { PagedList, StatusChip } from '../../shared/list';
import { Loading, Pager } from '../../shared/pager';
import { NEW_AGREEMENT, NEW_TENANT, OPENING_BALANCE_FIELDS, TENANT_FIELDS, agreementFields, chargeConfigurationFields } from './fields';
import { TenantAudit, TenantEmails, TenantInvoices } from './tenant-history';
import { ReportViewer } from '../reports/reports';

const BASE = [FormsModule, MatButtonModule, MatIconModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatTableModule, MatMenuModule, StatusChip, Loading];
const DETAIL = [...BASE, RouterLink, DatePipe, InrPipe, MatTabsModule, EntityForm];

export function agreementState(agreement: RentalAgreementResponse): string {
  if (agreement.terminationDate) {
    return 'Terminated';
  }
  if (agreement.agreementEndDate && agreement.agreementEndDate < todayIso()) {
    return 'Expired';
  }
  return agreement.isActive ? 'Current' : 'Inactive';
}

/** Opens the create-agreement dialog with hotel and tenant choices loaded. */
@Injectable({ providedIn: 'root' })
export class AgreementEditor {
  private readonly api = inject(Api);
  private readonly lookups = inject(Lookups);
  private readonly dialogs = inject(Dialogs);

  create(defaults: FormValue = {}): Observable<RentalAgreementResponse | undefined> {
    return forkJoin([this.lookups.hotels(), this.lookups.tenants()]).pipe(
      switchMap(([hotels, tenants]) =>
        this.dialogs.form<RentalAgreementResponse>({
          title: 'New rental agreement',
          fields: agreementFields(hotels, tenants, false),
          value: { ...NEW_AGREEMENT, agreementStartDate: todayIso(), billingStartDate: todayIso(), ...defaults },
          save: (value) => this.api.post('rental-agreements', value),
        }),
      ),
    );
  }
}

@Component({
  selector: 'app-tenant-list',
  imports: [...BASE, Pager],
  template: `
    <div class="page-header">
      <h1>Tenants</h1>
      <span class="spacer"></span>
      @if (canManage) {
        <button mat-flat-button type="button" (click)="create()"><mat-icon svgIcon="add" />New tenant</button>
      }
    </div>
    <div class="filters">
      <mat-form-field>
        <mat-label>Search</mat-label>
        <mat-icon matPrefix svgIcon="search" />
        <input matInput [(ngModel)]="filters.search" (keyup.enter)="list.search(filters)" placeholder="Code, name, GSTIN or email" />
      </mat-form-field>
      <mat-form-field>
        <mat-label>Type</mat-label>
        <mat-select [(ngModel)]="filters.tenantType" (selectionChange)="list.search(filters)">
          <mat-option [value]="null">All</mat-option>
          @for (type of tenantTypes; track type) {
            <mat-option [value]="type">{{ type }}</mat-option>
          }
        </mat-select>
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
        <ng-container matColumnDef="tenantCode">
          <th mat-header-cell *matHeaderCellDef>Code</th>
          <td mat-cell *matCellDef="let t">{{ t.tenantCode }}</td>
        </ng-container>
        <ng-container matColumnDef="displayName">
          <th mat-header-cell *matHeaderCellDef>Name</th>
          <td mat-cell *matCellDef="let t">{{ t.displayName }}<br /><small class="muted">{{ t.legalName }}</small></td>
        </ng-container>
        <ng-container matColumnDef="gst">
          <th mat-header-cell *matHeaderCellDef>GSTIN / registration</th>
          <td mat-cell *matCellDef="let t">{{ t.gstNumber || '-' }}<br /><small class="muted">{{ t.taxRegistrationStatus }}{{ t.isIgstApplicable ? ' · IGST' : '' }}</small></td>
        </ng-container>
        <ng-container matColumnDef="primaryEmail">
          <th mat-header-cell *matHeaderCellDef>Invoice email</th>
          <td mat-cell *matCellDef="let t">{{ t.primaryEmail }}</td>
        </ng-container>
        <ng-container matColumnDef="agreements">
          <th mat-header-cell *matHeaderCellDef class="num">Agreements</th>
          <td mat-cell *matCellDef="let t" class="num">{{ t.activeAgreementCount }}</td>
        </ng-container>
        <ng-container matColumnDef="isActive">
          <th mat-header-cell *matHeaderCellDef>Status</th>
          <td mat-cell *matCellDef="let t"><app-status [value]="t.isActive ? 'Active' : 'Inactive'" /></td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns" class="clickable" (click)="open(row.id)"></tr>
        <tr class="mat-row" *matNoDataRow>
          <td class="mat-cell empty" [attr.colspan]="columns.length">No tenants found.</td>
        </tr>
      </table>
    </div>
    <app-pager [list]="list" />
  `,
})
export class TenantListPage implements OnInit {
  private readonly api = inject(Api);
  private readonly dialogs = inject(Dialogs);
  private readonly router = inject(Router);
  readonly canManage = inject(AuthService).can(Permissions.MasterDataManage);
  readonly tenantTypes = TENANT_TYPES;
  readonly list = new PagedList<TenantResponse>('tenants');
  readonly columns = ['tenantCode', 'displayName', 'gst', 'primaryEmail', 'agreements', 'isActive'];
  filters: { search: string; tenantType: string | null; isActive: boolean | null } = { search: '', tenantType: null, isActive: true };

  ngOnInit(): void {
    this.list.search(this.filters);
  }

  open(id: string): void {
    void this.router.navigate(['/tenants', id]);
  }

  create(): void {
    this.dialogs
      .form<TenantResponse>({ title: 'New tenant', fields: TENANT_FIELDS, value: NEW_TENANT, save: (value) => this.api.post('tenants', value) })
      .subscribe((tenant) => tenant && this.open(tenant.id));
  }
}

@Component({
  selector: 'app-tenant-detail',
  imports: [...DETAIL, ReportViewer, TenantInvoices, TenantEmails, TenantAudit],
  template: `
    @if (tenant(); as t) {
      <div class="page-header">
        <div>
          <a routerLink="/tenants" class="back-link">Tenants</a>
          <h1>{{ t.displayName }} <app-status [value]="t.isActive ? 'Active' : 'Inactive'" /></h1>
          <p class="muted">{{ t.tenantCode }} · {{ t.tenantType }} · {{ t.gstNumber || t.taxRegistrationStatus }}</p>
        </div>
        <span class="spacer"></span>
        <a mat-stroked-button routerLink="/invoices" [queryParams]="{ tenantId: t.id }"><mat-icon svgIcon="receipt_long" />Invoices</a>
        @if (canManage) {
          <button mat-stroked-button type="button" (click)="toggleActive(t)">{{ t.isActive ? 'Disable' : 'Enable' }}</button>
          <button mat-stroked-button type="button" class="danger-text" (click)="remove(t)">Delete</button>
        }
      </div>
      <mat-tab-group animationDuration="0ms">
        <mat-tab label="Details">
          <div class="tab-body">
            @for (version of [formVersion()]; track version) {
              <app-entity-form [fields]="fields" [value]="$any(t)" [readonly]="!canManage" (submitted)="save(t)" />
            }
            @if (canManage) {
              <div class="form-actions"><button mat-flat-button type="button" [disabled]="saving()" (click)="save(t)">Save changes</button></div>
            }
          </div>
        </mat-tab>
        <mat-tab label="Agreements">
          <div class="tab-body">
            @if (canManage) {
              <div class="toolbar-row"><button mat-flat-button type="button" (click)="newAgreement(t)"><mat-icon svgIcon="add" />New agreement</button></div>
            }
            <div class="table-wrap">
              <table mat-table [dataSource]="agreements()">
                <ng-container matColumnDef="agreementNumber">
                  <th mat-header-cell *matHeaderCellDef>Agreement</th>
                  <td mat-cell *matCellDef="let a"><a [routerLink]="['/agreements', a.id]">{{ a.agreementNumber }}</a></td>
                </ng-container>
                <ng-container matColumnDef="hotel">
                  <th mat-header-cell *matHeaderCellDef>Hotel / unit</th>
                  <td mat-cell *matCellDef="let a">{{ a.hotelName }}<br /><small class="muted">{{ a.shopOrUnitNumber }} · {{ a.areaInSquareFeet }} sq. ft.</small></td>
                </ng-container>
                <ng-container matColumnDef="term">
                  <th mat-header-cell *matHeaderCellDef>Term</th>
                  <td mat-cell *matCellDef="let a">{{ a.agreementStartDate | date: 'dd-MMM-yyyy' }} → {{ (a.agreementEndDate | date: 'dd-MMM-yyyy') || 'open' }}</td>
                </ng-container>
                <ng-container matColumnDef="rent">
                  <th mat-header-cell *matHeaderCellDef class="num">Rent</th>
                  <td mat-cell *matCellDef="let a" class="num">{{ a.monthlyRentAmount | inr }}</td>
                </ng-container>
                <ng-container matColumnDef="state">
                  <th mat-header-cell *matHeaderCellDef>Status</th>
                  <td mat-cell *matCellDef="let a"><app-status [value]="state(a)" /></td>
                </ng-container>
                <tr mat-header-row *matHeaderRowDef="agreementColumns"></tr>
                <tr mat-row *matRowDef="let row; columns: agreementColumns"></tr>
                <tr class="mat-row" *matNoDataRow>
                  <td class="mat-cell empty" [attr.colspan]="agreementColumns.length">No agreements.</td>
                </tr>
              </table>
            </div>
          </div>
        </mat-tab>
        <mat-tab label="Opening balances">
          <div class="tab-body">
            <p class="muted">Balances carried over from before this system. Positive = receivable from the tenant; negative = advance held.</p>
            @if (canManage) {
              <div class="toolbar-row"><button mat-flat-button type="button" (click)="addBalance(t)"><mat-icon svgIcon="add" />Add opening balance</button></div>
            }
            <div class="table-wrap">
              <table mat-table [dataSource]="balances()">
                <ng-container matColumnDef="asOfDate">
                  <th mat-header-cell *matHeaderCellDef>As of</th>
                  <td mat-cell *matCellDef="let b">{{ b.asOfDate | date: 'dd-MMM-yyyy' }}</td>
                </ng-container>
                <ng-container matColumnDef="amount">
                  <th mat-header-cell *matHeaderCellDef class="num">Amount</th>
                  <td mat-cell *matCellDef="let b" class="num">{{ b.amount | inr }}</td>
                </ng-container>
                <ng-container matColumnDef="reference">
                  <th mat-header-cell *matHeaderCellDef>Reference</th>
                  <td mat-cell *matCellDef="let b">{{ b.reference }}<br /><small class="muted">{{ b.remarks }}</small></td>
                </ng-container>
                <ng-container matColumnDef="createdBy">
                  <th mat-header-cell *matHeaderCellDef>Recorded</th>
                  <td mat-cell *matCellDef="let b">{{ b.createdAt | date: 'dd-MMM-yyyy' }} {{ b.createdBy }}</td>
                </ng-container>
                <ng-container matColumnDef="actions">
                  <th mat-header-cell *matHeaderCellDef></th>
                  <td mat-cell *matCellDef="let b" class="actions-cell">
                    @if (canManage) {
                      <button mat-button type="button" (click)="deleteBalance(b)">Delete</button>
                    }
                  </td>
                </ng-container>
                <tr mat-header-row *matHeaderRowDef="balanceColumns"></tr>
                <tr mat-row *matRowDef="let row; columns: balanceColumns"></tr>
                <tr class="mat-row" *matNoDataRow>
                  <td class="mat-cell empty" [attr.colspan]="balanceColumns.length">No opening balances.</td>
                </tr>
              </table>
            </div>
          </div>
        </mat-tab>
        @if (canReports) {
          <mat-tab label="Statement">
            <ng-template matTabContent>
              <div class="tab-body"><app-report-viewer code="tenant-statement" [tenantId]="t.id" [embedded]="true" /></div>
            </ng-template>
          </mat-tab>
        }
        @if (canInvoices) {
          <mat-tab label="Billing history">
            <ng-template matTabContent>
              <div class="tab-body"><app-tenant-invoices [tenantId]="t.id" /></div>
            </ng-template>
          </mat-tab>
        }
        @if (canEmails) {
          <mat-tab label="Emails">
            <ng-template matTabContent>
              <div class="tab-body"><app-tenant-emails [tenantId]="t.id" /></div>
            </ng-template>
          </mat-tab>
        }
        @if (canAudit) {
          <mat-tab label="Change history">
            <ng-template matTabContent>
              <div class="tab-body"><app-tenant-audit [tenantId]="t.id" /></div>
            </ng-template>
          </mat-tab>
        }
      </mat-tab-group>
    } @else {
      <app-loading [active]="true" />
    }
  `,
})
export class TenantDetailPage implements OnInit {
  readonly id = input.required<string>();
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  private readonly dialogs = inject(Dialogs);
  private readonly lookups = inject(Lookups);
  private readonly agreementEditor = inject(AgreementEditor);
  private readonly router = inject(Router);
  private readonly form = viewChild(EntityForm);
  readonly canManage = inject(AuthService).can(Permissions.MasterDataManage);
  readonly fields = TENANT_FIELDS;
  private readonly auth = inject(AuthService);
  readonly canReports = this.auth.can(Permissions.ReportsView);
  readonly canInvoices = this.auth.can(Permissions.InvoicesView);
  readonly canEmails = this.auth.can(Permissions.EmailView);
  readonly canAudit = this.auth.can(Permissions.AuditView);
  readonly tenant = signal<TenantResponse | null>(null);
  readonly formVersion = signal(0);
  readonly agreements = signal<RentalAgreementResponse[]>([]);
  readonly balances = signal<OpeningBalanceResponse[]>([]);
  readonly saving = signal(false);
  readonly agreementColumns = ['agreementNumber', 'hotel', 'term', 'rent', 'state'];
  readonly balanceColumns = ['asOfDate', 'amount', 'reference', 'createdBy', 'actions'];
  readonly state = agreementState;

  ngOnInit(): void {
    this.api.get<TenantResponse>(`tenants/${this.id()}`).subscribe({ next: (tenant) => this.setTenant(tenant), error: (e: unknown) => this.notify.error(e) });
    this.loadAgreements();
    this.loadBalances();
  }

  save(tenant: TenantResponse): void {
    const form = this.form();
    if (!form || !form.validate()) {
      return;
    }
    this.saving.set(true);
    this.api.put<TenantResponse>(`tenants/${tenant.id}`, { ...form.getValue(), rowVersion: tenant.rowVersion }).subscribe({
      next: (updated) => {
        this.saving.set(false);
        this.setTenant(updated);
        this.notify.success('Tenant saved.');
      },
      error: (error: unknown) => {
        this.saving.set(false);
        if (form.applyServerError(error)) {
          this.notify.error(error);
        }
      },
    });
  }

  toggleActive(tenant: TenantResponse): void {
    this.api.post<TenantResponse>(`tenants/${tenant.id}/${tenant.isActive ? 'disable' : 'enable'}`).subscribe({
      next: (updated) => this.setTenant(updated),
      error: (e: unknown) => this.notify.error(e),
    });
  }

  remove(tenant: TenantResponse): void {
    this.dialogs
      .confirm({ title: 'Delete tenant', message: `Delete ${tenant.displayName}? Tenants with agreements or invoices cannot be deleted; disable them instead.`, confirmText: 'Delete', danger: true })
      .subscribe((confirmed) => {
        if (confirmed) {
          this.api.delete(`tenants/${tenant.id}`).subscribe({ next: () => void this.router.navigate(['/tenants']), error: (e: unknown) => this.notify.error(e) });
        }
      });
  }

  newAgreement(tenant: TenantResponse): void {
    this.agreementEditor.create({ tenantId: tenant.id }).subscribe((agreement) => agreement && void this.router.navigate(['/agreements', agreement.id]));
  }

  addBalance(tenant: TenantResponse): void {
    forkJoin([this.lookups.hotels(false), this.lookups.agreements(tenant.id)])
      .pipe(
        switchMap(([hotels, agreements]) =>
          this.dialogs.form<OpeningBalanceResponse>({
            title: 'Add opening balance',
            fields: OPENING_BALANCE_FIELDS(hotels, agreements),
            value: { asOfDate: todayIso(), hotelId: this.agreements()[0]?.hotelId ?? null },
            save: (value) => this.api.post('opening-balances', { ...value, tenantId: tenant.id }),
          }),
        ),
      )
      .subscribe((saved) => saved && this.loadBalances());
  }

  deleteBalance(balance: OpeningBalanceResponse): void {
    this.dialogs.confirm({ title: 'Delete opening balance', message: 'Delete this opening balance?', confirmText: 'Delete', danger: true }).subscribe((confirmed) => {
      if (confirmed) {
        this.api.delete(`opening-balances/${balance.id}`).subscribe({ next: () => this.loadBalances(), error: (e: unknown) => this.notify.error(e) });
      }
    });
  }

  private setTenant(tenant: TenantResponse): void {
    this.tenant.set(tenant);
    this.formVersion.update((version) => version + 1);
  }

  private loadAgreements(): void {
    this.api
      .get<{ items: RentalAgreementResponse[] }>('rental-agreements', { tenantId: this.id(), pageSize: 200 })
      .subscribe({ next: (result) => this.agreements.set(result.items), error: (e: unknown) => this.notify.error(e) });
  }

  private loadBalances(): void {
    this.api
      .get<OpeningBalanceResponse[]>('opening-balances', { tenantId: this.id() })
      .subscribe({ next: (balances) => this.balances.set(balances), error: (e: unknown) => this.notify.error(e) });
  }
}

@Component({
  selector: 'app-agreement-list',
  imports: [...BASE, Pager, DatePipe, InrPipe],
  template: `
    <div class="page-header">
      <h1>Rental agreements</h1>
      <span class="spacer"></span>
      @if (canManage) {
        <button mat-flat-button type="button" (click)="create()"><mat-icon svgIcon="add" />New agreement</button>
      }
    </div>
    <div class="filters">
      <mat-form-field>
        <mat-label>Search</mat-label>
        <mat-icon matPrefix svgIcon="search" />
        <input matInput [(ngModel)]="filters.search" (keyup.enter)="list.search(filters)" placeholder="Agreement, tenant or unit" />
      </mat-form-field>
      <mat-form-field>
        <mat-label>Hotel</mat-label>
        <mat-select [(ngModel)]="filters.hotelId" (selectionChange)="list.search(filters)">
          <mat-option [value]="null">All hotels</mat-option>
          @for (hotel of hotels(); track hotel.value) {
            <mat-option [value]="hotel.value">{{ hotel.label }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field>
        <mat-label>Status</mat-label>
        <mat-select [(ngModel)]="filters.status" (selectionChange)="list.search(filters)">
          <mat-option [value]="null">All</mat-option>
          @for (status of statuses; track status) {
            <mat-option [value]="status">{{ status }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <button mat-stroked-button type="button" (click)="list.search(filters)">Search</button>
    </div>
    <app-loading [active]="list.loading()" />
    <div class="table-wrap">
      <table mat-table [dataSource]="list.result().items">
        <ng-container matColumnDef="agreementNumber">
          <th mat-header-cell *matHeaderCellDef>Agreement</th>
          <td mat-cell *matCellDef="let a">{{ a.agreementNumber }}</td>
        </ng-container>
        <ng-container matColumnDef="tenant">
          <th mat-header-cell *matHeaderCellDef>Tenant</th>
          <td mat-cell *matCellDef="let a">{{ a.tenantName }}</td>
        </ng-container>
        <ng-container matColumnDef="hotel">
          <th mat-header-cell *matHeaderCellDef>Hotel / unit</th>
          <td mat-cell *matCellDef="let a">{{ a.hotelName }}<br /><small class="muted">{{ a.shopOrUnitNumber }} · {{ a.areaInSquareFeet }} sq. ft.</small></td>
        </ng-container>
        <ng-container matColumnDef="term">
          <th mat-header-cell *matHeaderCellDef>Term</th>
          <td mat-cell *matCellDef="let a">{{ a.agreementStartDate | date: 'dd-MMM-yyyy' }} → {{ (a.agreementEndDate | date: 'dd-MMM-yyyy') || 'open' }}</td>
        </ng-container>
        <ng-container matColumnDef="rent">
          <th mat-header-cell *matHeaderCellDef class="num">Rent</th>
          <td mat-cell *matCellDef="let a" class="num">{{ a.monthlyRentAmount | inr }}</td>
        </ng-container>
        <ng-container matColumnDef="state">
          <th mat-header-cell *matHeaderCellDef>Status</th>
          <td mat-cell *matCellDef="let a"><app-status [value]="state(a)" /></td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns" class="clickable" (click)="open(row.id)"></tr>
        <tr class="mat-row" *matNoDataRow>
          <td class="mat-cell empty" [attr.colspan]="columns.length">No agreements found.</td>
        </tr>
      </table>
    </div>
    <app-pager [list]="list" />
  `,
})
export class AgreementListPage implements OnInit {
  private readonly router = inject(Router);
  private readonly lookups = inject(Lookups);
  private readonly agreementEditor = inject(AgreementEditor);
  readonly canManage = inject(AuthService).can(Permissions.MasterDataManage);
  readonly statuses = AGREEMENT_STATUSES;
  readonly hotels = signal<FieldOption[]>([]);
  readonly list = new PagedList<RentalAgreementResponse>('rental-agreements');
  readonly columns = ['agreementNumber', 'tenant', 'hotel', 'term', 'rent', 'state'];
  readonly state = agreementState;
  filters: { search: string; hotelId: string | null; status: string | null } = { search: '', hotelId: null, status: 'Current' };

  ngOnInit(): void {
    this.lookups.hotels(false).subscribe((hotels) => this.hotels.set(hotels));
    this.list.search(this.filters);
  }

  open(id: string): void {
    void this.router.navigate(['/agreements', id]);
  }

  create(): void {
    this.agreementEditor.create().subscribe((agreement) => agreement && this.open(agreement.id));
  }
}

@Component({
  selector: 'app-agreement-detail',
  imports: DETAIL,
  template: `
    @if (agreement(); as a) {
      <div class="page-header">
        <div>
          <a routerLink="/agreements" class="back-link">Rental agreements</a>
          <h1>{{ a.agreementNumber }} <app-status [value]="state(a)" /></h1>
          <p class="muted">
            <a [routerLink]="['/tenants', a.tenantId]">{{ a.tenantName }}</a> · <a [routerLink]="['/hotels', a.hotelId]">{{ a.hotelName }}</a> ·
            {{ a.shopOrUnitNumber }}
          </p>
        </div>
        <span class="spacer"></span>
        <a mat-stroked-button routerLink="/invoices" [queryParams]="{ rentalAgreementId: a.id }"><mat-icon svgIcon="receipt_long" />Invoices</a>
        @if (a.hasDocument) {
          <button mat-stroked-button type="button" (click)="viewDocument(a)">Agreement document</button>
        }
        @if (canManage) {
          <input #doc type="file" accept="application/pdf,image/png,image/jpeg" hidden (change)="uploadDocument(a, doc)" />
          <button mat-stroked-button type="button" [matMenuTriggerFor]="more">More actions</button>
          <mat-menu #more="matMenu">
            <button mat-menu-item type="button" (click)="doc.click()">Upload signed agreement</button>
            @if (!a.terminationDate) {
              <button mat-menu-item type="button" (click)="terminate(a)">Terminate</button>
              <button mat-menu-item type="button" (click)="renew(a)">Renew</button>
            }
            <button mat-menu-item type="button" (click)="toggleActive(a)">{{ a.isActive ? 'Disable' : 'Enable' }}</button>
            <button mat-menu-item type="button" (click)="remove(a)">Delete</button>
          </mat-menu>
        }
      </div>
      @if (a.taxModeWarning) {
        <p class="warning-banner">{{ a.taxModeWarning }}</p>
      }
      @if (a.terminationDate) {
        <p class="info-banner">Terminated on {{ a.terminationDate | date: 'dd-MMM-yyyy' }}: {{ a.terminationReason }}</p>
      }
      <mat-tab-group animationDuration="0ms">
        <mat-tab label="Charges">
          <div class="tab-body">
            @if (canManage) {
              <div class="toolbar-row"><button mat-flat-button type="button" (click)="editCharge(a, null)"><mat-icon svgIcon="add" />Add charge</button></div>
            }
            <div class="table-wrap">
              <table mat-table [dataSource]="charges()">
                <ng-container matColumnDef="charge">
                  <th mat-header-cell *matHeaderCellDef>Charge</th>
                  <td mat-cell *matCellDef="let c">{{ c.chargeTypeName }}<br /><small class="muted">{{ c.calculationMethod }} · {{ c.billingFrequency }}</small></td>
                </ng-container>
                <ng-container matColumnDef="amount">
                  <th mat-header-cell *matHeaderCellDef class="num">Amount / rate</th>
                  <td mat-cell *matCellDef="let c" class="num">
                    @if (c.fixedAmount !== null) {
                      {{ c.fixedAmount | inr }}
                    } @else if (c.ratePerSquareFoot !== null) {
                      {{ c.ratePerSquareFoot | inr }} / sq. ft.
                    } @else {
                      Monthly entry
                    }
                  </td>
                </ng-container>
                <ng-container matColumnDef="tax">
                  <th mat-header-cell *matHeaderCellDef>GST</th>
                  <td mat-cell *matCellDef="let c">{{ c.taxApplicable ? c.cgstRate + '+' + c.sgstRate + ' / ' + c.igstRate + '%' : 'None' }}</td>
                </ng-container>
                <ng-container matColumnDef="mode">
                  <th mat-header-cell *matHeaderCellDef>Invoice</th>
                  <td mat-cell *matCellDef="let c">{{ c.invoiceMode === 'SeparateInvoice' ? 'Separate' : 'Consolidated' }}{{ c.isAutoBillEnabled ? '' : ' (manual)' }}</td>
                </ng-container>
                <ng-container matColumnDef="effective">
                  <th mat-header-cell *matHeaderCellDef>Effective</th>
                  <td mat-cell *matCellDef="let c">{{ c.effectiveFrom | date: 'dd-MMM-yyyy' }} → {{ (c.effectiveTo | date: 'dd-MMM-yyyy') || 'open' }}</td>
                </ng-container>
                <ng-container matColumnDef="status">
                  <th mat-header-cell *matHeaderCellDef>Status</th>
                  <td mat-cell *matCellDef="let c"><app-status [value]="c.isActive ? 'Active' : 'Inactive'" /></td>
                </ng-container>
                <ng-container matColumnDef="actions">
                  <th mat-header-cell *matHeaderCellDef></th>
                  <td mat-cell *matCellDef="let c" class="actions-cell">
                    <button mat-icon-button type="button" [matMenuTriggerFor]="chargeMenu" [attr.aria-label]="'Actions for ' + c.chargeTypeName">
                      <mat-icon svgIcon="more_vert" />
                    </button>
                    <mat-menu #chargeMenu="matMenu">
                      <button mat-menu-item type="button" (click)="preview(c)">Preview amount</button>
                      @if (canManage) {
                        <button mat-menu-item type="button" (click)="editCharge(a, c)">Edit</button>
                        <button mat-menu-item type="button" (click)="chargeAction(c, c.isActive ? 'disable' : 'enable')">{{ c.isActive ? 'Disable' : 'Enable' }}</button>
                        <button mat-menu-item type="button" (click)="deleteCharge(c)">Delete</button>
                      }
                    </mat-menu>
                  </td>
                </ng-container>
                <tr mat-header-row *matHeaderRowDef="chargeColumns"></tr>
                <tr mat-row *matRowDef="let row; columns: chargeColumns"></tr>
                <tr class="mat-row" *matNoDataRow>
                  <td class="mat-cell empty" [attr.colspan]="chargeColumns.length">No charges configured. Add rent and other charges to bill this agreement.</td>
                </tr>
              </table>
            </div>
          </div>
        </mat-tab>
        <mat-tab label="Agreement details">
          <div class="tab-body">
            @for (version of [formVersion()]; track version) {
              <app-entity-form [fields]="fields()" [value]="$any(a)" [readonly]="!canManage" (submitted)="save(a)" />
            }
            @if (canManage) {
              <div class="form-actions"><button mat-flat-button type="button" [disabled]="saving()" (click)="save(a)">Save changes</button></div>
            }
          </div>
        </mat-tab>
      </mat-tab-group>
    } @else {
      <app-loading [active]="true" />
    }
  `,
})
export class AgreementDetailPage implements OnInit {
  readonly id = input.required<string>();
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  private readonly dialogs = inject(Dialogs);
  private readonly lookups = inject(Lookups);
  private readonly router = inject(Router);
  private readonly form = viewChild(EntityForm);
  readonly canManage = inject(AuthService).can(Permissions.MasterDataManage);
  readonly agreement = signal<RentalAgreementResponse | null>(null);
  readonly fields = signal(agreementFields([], [], true));
  readonly formVersion = signal(0);
  readonly charges = signal<ChargeConfigurationResponse[]>([]);
  readonly saving = signal(false);
  readonly chargeColumns = ['charge', 'amount', 'tax', 'mode', 'effective', 'status', 'actions'];
  readonly state = agreementState;
  private chargeTypes: ChargeTypeResponse[] = [];

  ngOnInit(): void {
    forkJoin([this.lookups.hotels(false), this.lookups.tenants(false), this.api.get<RentalAgreementResponse>(`rental-agreements/${this.id()}`)]).subscribe({
      next: ([hotels, tenants, agreement]) => {
        this.fields.set(agreementFields(hotels, tenants, true));
        this.setAgreement(agreement);
      },
      error: (e: unknown) => this.notify.error(e),
    });
    this.lookups.chargeTypes().subscribe((types) => (this.chargeTypes = types));
    this.loadCharges();
  }

  save(agreement: RentalAgreementResponse): void {
    const form = this.form();
    if (!form || !form.validate()) {
      return;
    }
    this.saving.set(true);
    this.api.put<RentalAgreementResponse>(`rental-agreements/${agreement.id}`, { ...form.getValue(), rowVersion: agreement.rowVersion }).subscribe({
      next: (updated) => {
        this.saving.set(false);
        this.setAgreement(updated);
        this.notify.success('Agreement saved.');
      },
      error: (error: unknown) => {
        this.saving.set(false);
        if (form.applyServerError(error)) {
          this.notify.error(error);
        }
      },
    });
  }

  terminate(agreement: RentalAgreementResponse): void {
    this.dialogs
      .form<RentalAgreementResponse>({
        title: `Terminate ${agreement.agreementNumber}`,
        intro: 'Billing stops after the termination date. Existing invoices are not changed.',
        fields: [
          { key: 'terminationDate', label: 'Termination date', type: 'date', required: true },
          { key: 'reason', label: 'Reason', type: 'textarea', required: true, maxLength: 500 },
        ],
        value: { terminationDate: todayIso() },
        submitLabel: 'Terminate',
        save: (value) => this.api.post(`rental-agreements/${agreement.id}/terminate`, value),
      }, '520px')
      .subscribe((updated) => updated && this.setAgreement(updated));
  }

  renew(agreement: RentalAgreementResponse): void {
    this.dialogs
      .form<RentalAgreementResponse>({
        title: `Renew ${agreement.agreementNumber}`,
        intro: 'Creates a new agreement for the same tenant and unit and copies the charges.',
        fields: [
          { key: 'agreementNumber', label: 'New agreement number', required: true, uppercase: true },
          { key: 'agreementStartDate', label: 'Start date', type: 'date', required: true },
          { key: 'agreementEndDate', label: 'End date', type: 'date' },
          { key: 'monthlyRentAmount', label: 'Monthly rent (₹)', type: 'number', required: true, min: 0 },
          { key: 'remarks', label: 'Remarks', type: 'textarea' },
        ],
        value: { monthlyRentAmount: agreement.monthlyRentAmount },
        submitLabel: 'Renew',
        save: (value) => this.api.post(`rental-agreements/${agreement.id}/renew`, value),
      }, '620px')
      .subscribe((created) => created && void this.router.navigate(['/agreements', created.id]));
  }

  toggleActive(agreement: RentalAgreementResponse): void {
    this.api.post<RentalAgreementResponse>(`rental-agreements/${agreement.id}/${agreement.isActive ? 'disable' : 'enable'}`).subscribe({
      next: (updated) => this.setAgreement(updated),
      error: (e: unknown) => this.notify.error(e),
    });
  }

  remove(agreement: RentalAgreementResponse): void {
    this.dialogs
      .confirm({ title: 'Delete agreement', message: `Delete ${agreement.agreementNumber}? Agreements with invoices cannot be deleted; terminate them instead.`, confirmText: 'Delete', danger: true })
      .subscribe((confirmed) => {
        if (confirmed) {
          this.api.delete(`rental-agreements/${agreement.id}`).subscribe({ next: () => void this.router.navigate(['/agreements']), error: (e: unknown) => this.notify.error(e) });
        }
      });
  }

  uploadDocument(agreement: RentalAgreementResponse, input: HTMLInputElement): void {
    const file = input.files?.[0];
    input.value = '';
    if (file) {
      this.api.upload<RentalAgreementResponse>(`rental-agreements/${agreement.id}/document`, file).subscribe({
        next: (updated) => {
          this.setAgreement(updated);
          this.notify.success('Document uploaded.');
        },
        error: (e: unknown) => this.notify.error(e),
      });
    }
  }

  viewDocument(agreement: RentalAgreementResponse): void {
    this.api.file(`rental-agreements/${agreement.id}/document`).subscribe({
      next: (file) => (file.blob.type === 'application/pdf' ? openFile(file) : saveFile(file, `${agreement.agreementNumber}-agreement`)),
      error: (e: unknown) => this.notify.error(e),
    });
  }

  editCharge(agreement: RentalAgreementResponse, charge: ChargeConfigurationResponse | null): void {
    this.dialogs
      .form<ChargeConfigurationResponse>({
        title: charge ? `Edit ${charge.chargeTypeName}` : 'Add charge',
        fields: chargeConfigurationFields(this.chargeTypes),
        value: charge
          ? { ...charge }
          : { billingFrequency: 'Monthly', invoiceMode: 'SeparateInvoice', taxApplicable: true, isAutoBillEnabled: true, effectiveFrom: agreement.billingStartDate },
        save: (value) =>
          charge
            ? this.api.put(`tenant-charge-configurations/${charge.id}`, { ...value, rentalAgreementId: agreement.id, rowVersion: charge.rowVersion })
            : this.api.post('tenant-charge-configurations', { ...value, rentalAgreementId: agreement.id }),
      })
      .subscribe((saved) => saved && this.loadCharges());
  }

  preview(charge: ChargeConfigurationResponse): void {
    this.api.get<ChargePreviewResponse>(`tenant-charge-configurations/${charge.id}/preview`).subscribe({
      next: (p) => {
        const fmt = new InrPipe();
        this.dialogs.info(`Monthly amount: ${charge.chargeTypeName}`, [
          { label: 'Tax mode', value: p.taxMode },
          { label: 'Quantity', value: `${p.quantity} ${p.unit}` },
          { label: 'Rate', value: fmt.transform(p.rate) },
          { label: 'Taxable', value: fmt.transform(p.taxableAmount) },
          { label: `CGST ${p.cgstRate}%`, value: fmt.transform(p.cgstAmount) },
          { label: `SGST ${p.sgstRate}%`, value: fmt.transform(p.sgstAmount) },
          { label: `IGST ${p.igstRate}%`, value: fmt.transform(p.igstAmount) },
          { label: 'Total', value: fmt.transform(p.totalAmount) },
        ], p.note ?? '');
      },
      error: (e: unknown) => this.notify.error(e),
    });
  }

  chargeAction(charge: ChargeConfigurationResponse, action: string): void {
    this.api.post(`tenant-charge-configurations/${charge.id}/${action}`).subscribe({ next: () => this.loadCharges(), error: (e: unknown) => this.notify.error(e) });
  }

  deleteCharge(charge: ChargeConfigurationResponse): void {
    this.dialogs.confirm({ title: 'Delete charge', message: `Delete ${charge.chargeTypeName} from this agreement?`, confirmText: 'Delete', danger: true }).subscribe((confirmed) => {
      if (confirmed) {
        this.api.delete(`tenant-charge-configurations/${charge.id}`).subscribe({ next: () => this.loadCharges(), error: (e: unknown) => this.notify.error(e) });
      }
    });
  }

  private setAgreement(agreement: RentalAgreementResponse): void {
    this.agreement.set(agreement);
    this.formVersion.update((version) => version + 1);
  }

  private loadCharges(): void {
    this.api
      .get<ChargeConfigurationResponse[]>('tenant-charge-configurations', { rentalAgreementId: this.id() })
      .subscribe({ next: (charges) => this.charges.set(charges), error: (e: unknown) => this.notify.error(e) });
  }
}
