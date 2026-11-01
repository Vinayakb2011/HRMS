import { Component, OnInit, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatTableModule } from '@angular/material/table';
import { Api } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { Permissions } from '../../core/constants';
import { WordsPipe } from '../../core/format';
import { ChargeTypeResponse } from '../../core/models';
import { Notify } from '../../core/notify';
import { Dialogs } from '../../shared/dialogs';
import { StatusChip } from '../../shared/list';
import { Loading } from '../../shared/pager';
import { CHARGE_TYPE_FIELDS, NEW_CHARGE_TYPE } from './fields';

@Component({
  selector: 'app-charge-types',
  imports: [MatButtonModule, MatIconModule, MatMenuModule, MatTableModule, StatusChip, Loading, WordsPipe],
  template: `
    <div class="page-header">
      <h1>Charge types</h1>
      <span class="spacer"></span>
      @if (canManage) {
        <button mat-flat-button type="button" (click)="edit(null)"><mat-icon svgIcon="add" />New charge type</button>
      }
    </div>
    <p class="muted">Charge types define how each charge is calculated, taxed and invoiced. System types cannot be deleted.</p>
    <app-loading [active]="loading()" />
    <div class="table-wrap">
      <table mat-table [dataSource]="types()">
        <ng-container matColumnDef="code">
          <th mat-header-cell *matHeaderCellDef>Code</th>
          <td mat-cell *matCellDef="let t">{{ t.code }}</td>
        </ng-container>
        <ng-container matColumnDef="name">
          <th mat-header-cell *matHeaderCellDef>Name</th>
          <td mat-cell *matCellDef="let t">{{ t.name }}{{ t.isSystem ? ' (system)' : '' }}<br /><small class="muted">{{ t.description }}</small></td>
        </ng-container>
        <ng-container matColumnDef="method">
          <th mat-header-cell *matHeaderCellDef>Calculation</th>
          <td mat-cell *matCellDef="let t">{{ t.calculationMethod | words }}{{ t.requiresMonthlyManualEntry ? ' · monthly entry' : '' }}</td>
        </ng-container>
        <ng-container matColumnDef="invoice">
          <th mat-header-cell *matHeaderCellDef>Invoice</th>
          <td mat-cell *matCellDef="let t">{{ t.invoiceCategory | words }}<br /><small class="muted">{{ t.invoiceMode | words }}</small></td>
        </ng-container>
        <ng-container matColumnDef="tax">
          <th mat-header-cell *matHeaderCellDef>GST</th>
          <td mat-cell *matCellDef="let t">{{ t.taxApplicable ? t.defaultCgstRate + '+' + t.defaultSgstRate + ' / ' + t.defaultIgstRate + '%' : 'None' }}<br /><small class="muted">SAC {{ t.sacCode || '-' }}</small></td>
        </ng-container>
        <ng-container matColumnDef="status">
          <th mat-header-cell *matHeaderCellDef>Status</th>
          <td mat-cell *matCellDef="let t"><app-status [value]="t.isActive ? 'Active' : 'Inactive'" /></td>
        </ng-container>
        <ng-container matColumnDef="actions">
          <th mat-header-cell *matHeaderCellDef></th>
          <td mat-cell *matCellDef="let t" class="actions-cell">
            @if (canManage) {
              <button mat-icon-button type="button" [matMenuTriggerFor]="menu" [attr.aria-label]="'Actions for ' + t.name">
                <mat-icon svgIcon="more_vert" />
              </button>
              <mat-menu #menu="matMenu">
                <button mat-menu-item type="button" (click)="edit(t)">Edit</button>
                <button mat-menu-item type="button" (click)="toggle(t)">{{ t.isActive ? 'Disable' : 'Enable' }}</button>
                @if (!t.isSystem) {
                  <button mat-menu-item type="button" (click)="remove(t)">Delete</button>
                }
              </mat-menu>
            }
          </td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns"></tr>
      </table>
    </div>
  `,
})
export class ChargeTypesPage implements OnInit {
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  private readonly dialogs = inject(Dialogs);
  readonly canManage = inject(AuthService).can(Permissions.ConfigurationManage);
  readonly types = signal<ChargeTypeResponse[]>([]);
  readonly loading = signal(false);
  readonly columns = ['code', 'name', 'method', 'invoice', 'tax', 'status', 'actions'];

  ngOnInit(): void {
    this.load();
  }

  edit(type: ChargeTypeResponse | null): void {
    this.dialogs
      .form<ChargeTypeResponse>({
        title: type ? `Edit ${type.name}` : 'New charge type',
        fields: CHARGE_TYPE_FIELDS,
        value: type ? { ...type } : NEW_CHARGE_TYPE,
        save: (value) => (type ? this.api.put(`charge-types/${type.id}`, { ...value, rowVersion: type.rowVersion }) : this.api.post('charge-types', value)),
      })
      .subscribe((saved) => saved && this.load());
  }

  toggle(type: ChargeTypeResponse): void {
    this.api.post(`charge-types/${type.id}/${type.isActive ? 'disable' : 'enable'}`).subscribe({ next: () => this.load(), error: (e: unknown) => this.notify.error(e) });
  }

  remove(type: ChargeTypeResponse): void {
    this.dialogs.confirm({ title: 'Delete charge type', message: `Delete ${type.name}? Types in use cannot be deleted.`, confirmText: 'Delete', danger: true }).subscribe((confirmed) => {
      if (confirmed) {
        this.api.delete(`charge-types/${type.id}`).subscribe({ next: () => this.load(), error: (e: unknown) => this.notify.error(e) });
      }
    });
  }

  private load(): void {
    this.loading.set(true);
    this.api.get<ChargeTypeResponse[]>('charge-types').subscribe({
      next: (types) => {
        this.types.set(types);
        this.loading.set(false);
      },
      error: (e: unknown) => {
        this.loading.set(false);
        this.notify.error(e);
      },
    });
  }
}
