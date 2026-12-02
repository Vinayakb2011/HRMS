import { Component, OnInit, inject, input } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatTableModule } from '@angular/material/table';
import { WordsPipe, InrPipe, PeriodPipe } from '../../core/format';
import { AuditLogResponse, EmailOutboxSummaryResponse, InvoiceSummaryResponse } from '../../core/models';
import { PagedList, StatusChip } from '../../shared/list';
import { Loading, Pager } from '../../shared/pager';
import { EmailDetailDialog } from '../operations/email-detail';

/** Invoices and credit notes raised for one tenant (newest first). */
@Component({
  selector: 'app-tenant-invoices',
  imports: [MatTableModule, DatePipe, InrPipe, PeriodPipe, WordsPipe, RouterLink, StatusChip, Loading, Pager],
  template: `
    <app-loading [active]="list.loading()" />
    <div class="table-wrap">
      <table mat-table [dataSource]="list.result().items">
        <ng-container matColumnDef="number">
          <th mat-header-cell *matHeaderCellDef>Invoice</th>
          <td mat-cell *matCellDef="let i">
            <a [routerLink]="['/invoices', i.id]">{{ i.invoiceNumber }}</a><br /><small class="muted">{{ i.invoiceCategory | words }}</small>
          </td>
        </ng-container>
        <ng-container matColumnDef="period">
          <th mat-header-cell *matHeaderCellDef>Period</th>
          <td mat-cell *matCellDef="let i">{{ i.billingYear | period: i.billingMonth }}<br /><small class="muted">{{ i.hotelName }}</small></td>
        </ng-container>
        <ng-container matColumnDef="dates">
          <th mat-header-cell *matHeaderCellDef>Date / due</th>
          <td mat-cell *matCellDef="let i">{{ i.invoiceDate | date: 'dd-MMM-yyyy' }}<br /><small class="muted">due {{ i.dueDate | date: 'dd-MMM-yyyy' }}</small></td>
        </ng-container>
        <ng-container matColumnDef="total">
          <th mat-header-cell *matHeaderCellDef class="num">Total</th>
          <td mat-cell *matCellDef="let i" class="num">{{ i.totalAmount | inr }}</td>
        </ng-container>
        <ng-container matColumnDef="balance">
          <th mat-header-cell *matHeaderCellDef class="num">Balance</th>
          <td mat-cell *matCellDef="let i" class="num">{{ i.balanceAmount | inr }}</td>
        </ng-container>
        <ng-container matColumnDef="status">
          <th mat-header-cell *matHeaderCellDef>Status</th>
          <td mat-cell *matCellDef="let i"><app-status [value]="i.invoiceStatus" /></td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns"></tr>
        <tr class="mat-row" *matNoDataRow>
          <td class="mat-cell empty" [attr.colspan]="columns.length">No invoices yet.</td>
        </tr>
      </table>
    </div>
    <app-pager [list]="list" />
  `,
})
export class TenantInvoices implements OnInit {
  readonly tenantId = input.required<string>();
  readonly list = new PagedList<InvoiceSummaryResponse>('invoices');
  readonly columns = ['number', 'period', 'dates', 'total', 'balance', 'status'];

  ngOnInit(): void {
    this.list.search({ tenantId: this.tenantId() });
  }
}

/** Emails sent (or queued) to one tenant. */
@Component({
  selector: 'app-tenant-emails',
  imports: [MatTableModule, MatButtonModule, DatePipe, WordsPipe, StatusChip, Loading, Pager],
  template: `
    <app-loading [active]="list.loading()" />
    <div class="table-wrap">
      <table mat-table [dataSource]="list.result().items">
        <ng-container matColumnDef="created">
          <th mat-header-cell *matHeaderCellDef>Queued</th>
          <td mat-cell *matCellDef="let e">{{ e.createdAt | date: 'dd-MMM-yyyy HH:mm' }}<br /><small class="muted">{{ e.purpose | words }}</small></td>
        </ng-container>
        <ng-container matColumnDef="subject">
          <th mat-header-cell *matHeaderCellDef>Subject / recipient</th>
          <td mat-cell *matCellDef="let e">{{ e.subject }}<br /><small class="muted">{{ e.recipientEmail }}</small></td>
        </ng-container>
        <ng-container matColumnDef="sent">
          <th mat-header-cell *matHeaderCellDef>Sent</th>
          <td mat-cell *matCellDef="let e">{{ (e.sentAt | date: 'dd-MMM-yyyy HH:mm') || '-' }}<br /><small class="muted">{{ e.attemptCount }} attempt(s)</small></td>
        </ng-container>
        <ng-container matColumnDef="status">
          <th mat-header-cell *matHeaderCellDef>Status</th>
          <td mat-cell *matCellDef="let e"><app-status [value]="e.status" /></td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns" class="clickable" (click)="open(row)"></tr>
        <tr class="mat-row" *matNoDataRow>
          <td class="mat-cell empty" [attr.colspan]="columns.length">No emails yet.</td>
        </tr>
      </table>
    </div>
    <app-pager [list]="list" />
  `,
})
export class TenantEmails implements OnInit {
  readonly tenantId = input.required<string>();
  private readonly dialog = inject(MatDialog);
  readonly list = new PagedList<EmailOutboxSummaryResponse>('email-outbox');
  readonly columns = ['created', 'subject', 'sent', 'status'];

  ngOnInit(): void {
    this.list.search({ tenantId: this.tenantId() });
  }

  open(email: EmailOutboxSummaryResponse): void {
    this.dialog.open(EmailDetailDialog, { data: email.id, width: '980px', maxWidth: '96vw' }).afterClosed().subscribe(() => this.list.load());
  }
}

/** Who changed this tenant record and when. */
@Component({
  selector: 'app-tenant-audit',
  imports: [MatTableModule, DatePipe, WordsPipe, Loading, Pager],
  template: `
    <app-loading [active]="list.loading()" />
    <div class="table-wrap">
      <table mat-table [dataSource]="list.result().items">
        <ng-container matColumnDef="when">
          <th mat-header-cell *matHeaderCellDef>When</th>
          <td mat-cell *matCellDef="let a">{{ a.timestampUtc | date: 'dd-MMM-yyyy HH:mm' }}</td>
        </ng-container>
        <ng-container matColumnDef="action">
          <th mat-header-cell *matHeaderCellDef>Action</th>
          <td mat-cell *matCellDef="let a">{{ a.action | words }}@if (a.reason) {<br /><small class="muted">{{ a.reason }}</small>}</td>
        </ng-container>
        <ng-container matColumnDef="fields">
          <th mat-header-cell *matHeaderCellDef>Changed fields</th>
          <td mat-cell *matCellDef="let a">
            @for (field of changed(a); track field) {
              <span class="tag">{{ field }}</span>
            }
          </td>
        </ng-container>
        <ng-container matColumnDef="user">
          <th mat-header-cell *matHeaderCellDef>By</th>
          <td mat-cell *matCellDef="let a">{{ a.userName || a.source }}</td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns"></tr>
        <tr class="mat-row" *matNoDataRow>
          <td class="mat-cell empty" [attr.colspan]="columns.length">No recorded changes.</td>
        </tr>
      </table>
    </div>
    <app-pager [list]="list" />
  `,
})
export class TenantAudit implements OnInit {
  readonly tenantId = input.required<string>();
  readonly list = new PagedList<AuditLogResponse>('audit-logs');
  readonly columns = ['when', 'action', 'fields', 'user'];

  ngOnInit(): void {
    this.list.search({ entityType: 'Tenant', entityId: this.tenantId() });
  }

  changed(entry: AuditLogResponse): string[] {
    if (!entry.changedFieldsJson) {
      return [];
    }
    try {
      const parsed: unknown = JSON.parse(entry.changedFieldsJson);
      return Array.isArray(parsed) ? parsed.map(String) : [];
    } catch {
      return [];
    }
  }
}
