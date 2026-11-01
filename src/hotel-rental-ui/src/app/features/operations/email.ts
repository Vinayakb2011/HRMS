import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { Api } from '../../core/api';
import { EMAIL_PURPOSES, EMAIL_STATUSES } from '../../core/constants';
import { WordsPipe } from '../../core/format';
import {
  EmailOutboxSummaryResponse,
  EmailPreviewResponse,
  EmailSettingsResponse,
  EmailTemplateResponse,
  EmailTestResult,
  InvoiceSummaryResponse,
  PagedResult,
} from '../../core/models';
import { Notify, describeError } from '../../core/notify';
import { PagedList, StatusChip } from '../../shared/list';
import { Loading, Pager } from '../../shared/pager';
import { EmailDetailDialog, EmailFrame, trustEmailHtml } from './email-detail';

@Component({
  selector: 'app-email-outbox',
  imports: [FormsModule, DatePipe, MatButtonModule, MatIconModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatTableModule, StatusChip, Pager, Loading, WordsPipe],
  template: `
    <div class="page-header">
      <h1>Email outbox</h1>
      <span class="spacer"></span>
      <button mat-stroked-button type="button" (click)="list.load()"><mat-icon svgIcon="refresh" />Refresh</button>
    </div>
    <p class="muted">Every email the system sends is queued here first. Failed emails are retried automatically with increasing delays.</p>
    <div class="filters">
      <mat-form-field>
        <mat-label>Search</mat-label>
        <mat-icon matPrefix svgIcon="search" />
        <input matInput [(ngModel)]="filters.search" (keyup.enter)="list.search(filters)" placeholder="Recipient, subject or invoice" />
      </mat-form-field>
      <mat-form-field>
        <mat-label>Status</mat-label>
        <mat-select [(ngModel)]="filters.status" (selectionChange)="list.search(filters)">
          <mat-option [value]="null">All</mat-option>
          @for (status of statuses; track status) {
            <mat-option [value]="status">{{ status | words }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field>
        <mat-label>Purpose</mat-label>
        <mat-select [(ngModel)]="filters.purpose" (selectionChange)="list.search(filters)">
          <mat-option [value]="null">All</mat-option>
          @for (purpose of purposes; track purpose) {
            <mat-option [value]="purpose">{{ purpose | words }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
    </div>
    <app-loading [active]="list.loading()" />
    <div class="table-wrap">
      <table mat-table [dataSource]="list.result().items">
        <ng-container matColumnDef="created">
          <th mat-header-cell *matHeaderCellDef>Queued</th>
          <td mat-cell *matCellDef="let e">{{ e.createdAt | date: 'dd-MMM-yyyy HH:mm' }}<br /><small class="muted">{{ e.purpose | words }}</small></td>
        </ng-container>
        <ng-container matColumnDef="recipient">
          <th mat-header-cell *matHeaderCellDef>To</th>
          <td mat-cell *matCellDef="let e">{{ e.recipientEmail }}</td>
        </ng-container>
        <ng-container matColumnDef="subject">
          <th mat-header-cell *matHeaderCellDef>Subject</th>
          <td mat-cell *matCellDef="let e">{{ e.subject }}</td>
        </ng-container>
        <ng-container matColumnDef="status">
          <th mat-header-cell *matHeaderCellDef>Status</th>
          <td mat-cell *matCellDef="let e"><app-status [value]="e.status" /> <small class="muted">{{ e.attemptCount }}/{{ e.maxAttempts }}</small></td>
        </ng-container>
        <ng-container matColumnDef="result">
          <th mat-header-cell *matHeaderCellDef>Result</th>
          <td mat-cell *matCellDef="let e">
            @if (e.sentAt) {
              Sent {{ e.sentAt | date: 'dd-MMM-yyyy HH:mm' }}
            } @else if (e.status === 'Pending' || e.status === 'Failed') {
              Next try {{ e.nextAttemptAt | date: 'dd-MMM HH:mm' }}
              @if (e.sanitizedLastError) {
                <br /><small class="danger-text">{{ e.sanitizedLastError }}</small>
              }
            } @else {
              <small class="danger-text">{{ e.sanitizedLastError }}</small>
            }
          </td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns" class="clickable" (click)="open(row)"></tr>
        <tr class="mat-row" *matNoDataRow>
          <td class="mat-cell empty" [attr.colspan]="columns.length">No emails found.</td>
        </tr>
      </table>
    </div>
    <app-pager [list]="list" />
  `,
})
export class EmailOutboxPage implements OnInit {
  private readonly dialog = inject(MatDialog);
  readonly statuses = EMAIL_STATUSES;
  readonly purposes = EMAIL_PURPOSES;
  readonly list = new PagedList<EmailOutboxSummaryResponse>('email-outbox');
  readonly columns = ['created', 'recipient', 'subject', 'status', 'result'];
  filters: { search: string; status: string | null; purpose: string | null } = { search: '', status: null, purpose: null };

  ngOnInit(): void {
    this.list.search(this.filters);
  }

  open(email: EmailOutboxSummaryResponse): void {
    this.dialog.open(EmailDetailDialog, { data: email.id, width: '980px', maxWidth: '96vw' }).afterClosed().subscribe(() => this.list.load());
  }
}

@Component({
  selector: 'app-email-templates',
  imports: [FormsModule, DatePipe, MatButtonModule, MatIconModule, MatFormFieldModule, MatInputModule, MatSelectModule, EmailFrame, Loading],
  template: `
    <div class="page-header"><h1>Email templates</h1></div>
    <p class="muted">
      Use placeholders such as <code>{{ open }}InvoiceNumber{{ close }}</code>. Values are HTML-encoded automatically; scripts, frames and event handlers are rejected.
    </p>
    <app-loading [active]="busy()" />
    <div class="split">
      <nav class="split-list" aria-label="Templates">
        @for (template of templates(); track template.code) {
          <button type="button" class="split-item" [class.selected]="selected()?.code === template.code" (click)="select(template)">
            <strong>{{ template.name }}</strong>
            <small class="muted">{{ template.code }}</small>
          </button>
        }
      </nav>
      @if (selected(); as t) {
        <section class="split-body">
          <div class="form-grid">
            <mat-form-field>
              <mat-label>Name</mat-label>
              <input matInput [(ngModel)]="draft.name" maxlength="100" />
            </mat-form-field>
            <mat-form-field>
              <mat-label>Description</mat-label>
              <input matInput [(ngModel)]="draft.description" maxlength="500" />
            </mat-form-field>
            <mat-form-field class="wide">
              <mat-label>Subject</mat-label>
              <input matInput [(ngModel)]="draft.subjectTemplate" maxlength="300" />
            </mat-form-field>
            <mat-form-field class="wide">
              <mat-label>HTML body</mat-label>
              <textarea matInput rows="12" class="code" [(ngModel)]="draft.htmlBodyTemplate"></textarea>
            </mat-form-field>
            <mat-form-field class="wide">
              <mat-label>Plain-text body</mat-label>
              <textarea matInput rows="8" class="code" [(ngModel)]="draft.textBodyTemplate"></textarea>
            </mat-form-field>
          </div>
          <p class="muted">
            Placeholders:
            @for (placeholder of t.placeholders; track placeholder) {
              <code class="placeholder">{{ open }}{{ placeholder }}{{ close }}</code>
            }
          </p>
          @if (t.updatedAt) {
            <p class="muted">Last changed {{ t.updatedAt | date: 'dd-MMM-yyyy HH:mm' }} by {{ t.updatedBy }}</p>
          }
          @if (error()) {
            <p class="form-error" role="alert">{{ error() }}</p>
          }
          <div class="filters">
            @if (t.code === 'InvoiceEmail') {
              <mat-form-field>
                <mat-label>Preview with invoice</mat-label>
                <mat-select [(ngModel)]="previewInvoiceId">
                  <mat-option [value]="null">Sample data</mat-option>
                  @for (invoice of invoices(); track invoice.id) {
                    <mat-option [value]="invoice.id">{{ invoice.invoiceNumber }} · {{ invoice.tenantName }}</mat-option>
                  }
                </mat-select>
              </mat-form-field>
            }
            <button mat-stroked-button type="button" [disabled]="busy()" (click)="preview(t)"><mat-icon svgIcon="visibility" />Preview</button>
            <button mat-flat-button type="button" [disabled]="busy()" (click)="save(t)"><mat-icon svgIcon="check_circle" />Save template</button>
          </div>
          @if (previewResult(); as p) {
            <h3>Subject: {{ p.subject }}</h3>
            <app-email-frame [html]="previewHtml()" />
            <pre class="text-body">{{ p.textBody }}</pre>
          }
        </section>
      }
    </div>
  `,
})
export class EmailTemplatesPage implements OnInit {
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  private readonly sanitizer = inject(DomSanitizer);
  readonly templates = signal<EmailTemplateResponse[]>([]);
  readonly selected = signal<EmailTemplateResponse | null>(null);
  readonly invoices = signal<InvoiceSummaryResponse[]>([]);
  readonly previewResult = signal<EmailPreviewResponse | null>(null);
  readonly previewHtml = signal<SafeHtml>('');
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly open = '{{';
  readonly close = '}}';
  draft = { name: '', description: '', subjectTemplate: '', htmlBodyTemplate: '', textBodyTemplate: '' };
  previewInvoiceId: string | null = null;

  ngOnInit(): void {
    this.load();
    this.api.get<PagedResult<InvoiceSummaryResponse>>('invoices', { pageSize: 20 }).subscribe({ next: (r) => this.invoices.set(r.items), error: () => undefined });
  }

  select(template: EmailTemplateResponse): void {
    this.selected.set(template);
    this.previewResult.set(null);
    this.error.set(null);
    this.draft = {
      name: template.name,
      description: template.description ?? '',
      subjectTemplate: template.subjectTemplate,
      htmlBodyTemplate: template.htmlBodyTemplate,
      textBodyTemplate: template.textBodyTemplate,
    };
  }

  preview(template: EmailTemplateResponse): void {
    this.busy.set(true);
    this.error.set(null);
    this.api
      .post<EmailPreviewResponse>(`email-templates/${template.code}/preview`, { invoiceId: this.previewInvoiceId, draft: this.request(template) })
      .subscribe({
        next: (result) => {
          this.busy.set(false);
          this.previewResult.set(result);
          this.previewHtml.set(trustEmailHtml(this.sanitizer, result.htmlBody));
        },
        error: (e: unknown) => {
          this.busy.set(false);
          this.error.set(describeError(e));
        },
      });
  }

  save(template: EmailTemplateResponse): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.put<EmailTemplateResponse>(`email-templates/${template.code}`, this.request(template)).subscribe({
      next: (saved) => {
        this.busy.set(false);
        this.notify.success('Template saved.');
        this.templates.update((list) => list.map((item) => (item.code === saved.code ? saved : item)));
        this.selected.set(saved);
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(describeError(e));
      },
    });
  }

  private request(template: EmailTemplateResponse): Record<string, unknown> {
    return { ...this.draft, description: this.draft.description.trim() || null, rowVersion: template.rowVersion };
  }

  private load(): void {
    this.busy.set(true);
    this.api.get<EmailTemplateResponse[]>('email-templates').subscribe({
      next: (templates) => {
        this.busy.set(false);
        this.templates.set(templates);
        if (templates.length > 0) {
          this.select(templates[0]);
        }
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.notify.error(e);
      },
    });
  }
}

@Component({
  selector: 'app-email-settings',
  imports: [FormsModule, MatButtonModule, MatIconModule, MatCardModule, MatFormFieldModule, MatInputModule, Loading],
  template: `
    <div class="page-header"><h1>Email settings</h1></div>
    <app-loading [active]="busy()" />
    @if (settings(); as s) {
      <mat-card class="section-card">
        <mat-card-content>
          <dl class="kv">
            <dt>Delivery</dt>
            <dd>{{ pickup(s) ? 'Saved to a folder (development - nothing is sent)' : 'SMTP' }}</dd>
            @if (pickup(s)) {
              <dt>Folder</dt>
              <dd>{{ s.pickupDirectory }}</dd>
            } @else {
              <dt>Server</dt>
              <dd>{{ s.host }}:{{ s.port }} {{ s.useStartTls ? '(STARTTLS)' : '' }}</dd>
              <dt>Username</dt>
              <dd>{{ s.username || 'Not set' }}</dd>
              <dt>Password</dt>
              <dd>{{ s.passwordConfigured ? 'Configured (hidden)' : 'NOT CONFIGURED' }}</dd>
            }
            <dt>From</dt>
            <dd>{{ s.senderDisplayName }} &lt;{{ s.senderEmail || 'not set' }}&gt;</dd>
            <dt>Reply-to</dt>
            <dd>{{ s.replyToEmail || 'Hotel email address' }}</dd>
            <dt>Timeout / retries</dt>
            <dd>{{ s.timeoutSeconds }} s / {{ s.maximumRetryCount }} attempts</dd>
            <dt>Largest attachment</dt>
            <dd>{{ (s.maxAttachmentBytes / 1048576).toFixed(1) }} MB</dd>
          </dl>
          <p class="muted">
            These settings come from the server configuration. The Gmail App Password is stored as a secret on the server and is never shown or sent to the browser.
            See docs/GmailSetup.md.
          </p>
        </mat-card-content>
      </mat-card>
      <div class="filters">
        <button mat-stroked-button type="button" [disabled]="busy()" (click)="testConnection()"><mat-icon svgIcon="check_circle" />Test connection</button>
        <mat-form-field>
          <mat-label>Send a test email to</mat-label>
          <input matInput type="email" [(ngModel)]="testTo" />
        </mat-form-field>
        <button mat-flat-button type="button" [disabled]="busy() || !testTo.includes('@')" (click)="sendTest()"><mat-icon svgIcon="send" />Send test email</button>
      </div>
      @if (result(); as r) {
        <p [class]="r.succeeded ? 'info-banner' : 'warning-banner'">{{ r.message }}{{ r.messageId ? ' (' + r.messageId + ')' : '' }}</p>
      }
    }
  `,
})
export class EmailSettingsPage implements OnInit {
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  readonly settings = signal<EmailSettingsResponse | null>(null);
  readonly result = signal<EmailTestResult | null>(null);
  readonly busy = signal(false);
  testTo = '';

  pickup(settings: EmailSettingsResponse): boolean {
    return settings.provider.toLowerCase() === 'pickup';
  }

  ngOnInit(): void {
    this.api.get<EmailSettingsResponse>('email-settings').subscribe({ next: (s) => this.settings.set(s), error: (e: unknown) => this.notify.error(e) });
  }

  testConnection(): void {
    this.run(this.api.post<EmailTestResult>('email-settings/test-connection'));
  }

  sendTest(): void {
    this.run(this.api.post<EmailTestResult>('email-settings/test-email', { to: this.testTo.trim() }));
  }

  private run(request: ReturnType<Api['post']>): void {
    this.busy.set(true);
    this.result.set(null);
    request.subscribe({
      next: (result) => {
        this.busy.set(false);
        this.result.set(result as EmailTestResult);
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.notify.error(e);
      },
    });
  }
}
