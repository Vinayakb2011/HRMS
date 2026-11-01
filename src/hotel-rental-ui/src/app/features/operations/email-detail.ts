import { Component, OnInit, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatTabsModule } from '@angular/material/tabs';
import { Observable } from 'rxjs';
import { Api, saveFile } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { Permissions } from '../../core/constants';
import { WordsPipe } from '../../core/format';
import { EmailOutboxDetailResponse, EmailPreviewResponse } from '../../core/models';
import { Notify } from '../../core/notify';
import { StatusChip } from '../../shared/list';
import { Loading } from '../../shared/pager';

/**
 * Renders server-generated email HTML in a sandboxed iframe (no scripts, opaque origin).
 * The API already HTML-encodes placeholder values and rejects active content in templates.
 */
@Component({
  selector: 'app-email-frame',
  template: `<iframe class="email-frame" sandbox title="Email preview" [srcdoc]="html()"></iframe>`,
})
export class EmailFrame {
  readonly html = input<SafeHtml>('');
}

export function trustEmailHtml(sanitizer: DomSanitizer, html: string): SafeHtml {
  return sanitizer.bypassSecurityTrustHtml(html);
}

@Component({
  selector: 'app-email-detail-dialog',
  imports: [DatePipe, MatDialogModule, MatButtonModule, MatTabsModule, StatusChip, Loading, WordsPipe, EmailFrame],
  template: `
    <h2 mat-dialog-title>Email</h2>
    <mat-dialog-content>
      @if (detail(); as d) {
        @let s = d.summary;
        <dl class="kv">
          <dt>Status</dt>
          <dd><app-status [value]="s.status" /> attempt {{ s.attemptCount }} of {{ s.maxAttempts }}</dd>
          <dt>Purpose</dt>
          <dd>{{ s.purpose | words }}{{ s.invoiceNumber ? ' · ' + s.invoiceNumber : '' }}</dd>
          <dt>To</dt>
          <dd>{{ s.recipientEmail }}</dd>
          @if (s.ccAddresses) {
            <dt>CC</dt>
            <dd>{{ s.ccAddresses }}</dd>
          }
          <dt>Reply-to</dt>
          <dd>{{ d.replyToEmail || '-' }}</dd>
          <dt>Subject</dt>
          <dd>{{ s.subject }}</dd>
          <dt>Queued</dt>
          <dd>{{ s.createdAt | date: 'dd-MMM-yyyy HH:mm' }} by {{ s.createdBy || 'system' }}</dd>
          @if (s.sentAt) {
            <dt>Sent</dt>
            <dd>{{ s.sentAt | date: 'dd-MMM-yyyy HH:mm' }} {{ d.gmailMessageId ? '(' + d.gmailMessageId + ')' : '' }}</dd>
          } @else if (s.status === 'Pending' || s.status === 'Failed') {
            <dt>Next attempt</dt>
            <dd>{{ s.nextAttemptAt | date: 'dd-MMM-yyyy HH:mm' }}</dd>
          }
          @if (s.sanitizedLastError) {
            <dt>Last error</dt>
            <dd class="danger-text">{{ s.lastErrorCode }} {{ s.sanitizedLastError }}</dd>
          }
        </dl>
        <mat-tab-group animationDuration="0ms">
          <mat-tab label="Message">
            @if (preview(); as p) {
              <app-email-frame [html]="html()" />
              @if (p.attachmentFileName) {
                <p>Attachment: {{ p.attachmentFileName }}</p>
              }
            } @else {
              <app-loading [active]="true" />
            }
          </mat-tab>
          <mat-tab label="Plain text">
            <pre class="text-body">{{ preview()?.textBody }}</pre>
          </mat-tab>
          <mat-tab [label]="'Attempts (' + d.attempts.length + ')'">
            <table class="grid-table">
              <thead>
                <tr><th>#</th><th>When</th><th>Result</th><th>By</th><th class="num">ms</th></tr>
              </thead>
              <tbody>
                @for (a of d.attempts; track a.id) {
                  <tr>
                    <td>{{ a.attemptNumber }}</td>
                    <td>{{ a.attemptedAt | date: 'dd-MMM-yyyy HH:mm:ss' }}</td>
                    <td>{{ a.succeeded ? 'Sent ' + (a.providerMessageId ?? '') : a.errorCode + ': ' + a.sanitizedError }}</td>
                    <td>{{ a.triggeredBy }}</td>
                    <td class="num">{{ a.durationMilliseconds }}</td>
                  </tr>
                } @empty {
                  <tr><td colspan="5" class="empty">No attempts yet.</td></tr>
                }
              </tbody>
            </table>
          </mat-tab>
        </mat-tab-group>
      } @else {
        <app-loading [active]="true" />
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      @if (detail(); as d) {
        @if (d.summary.hasAttachment) {
          <button mat-button type="button" (click)="downloadAttachment()">Download attachment</button>
        }
        @if (canManage) {
          @if (d.summary.status === 'Failed' || d.summary.status === 'DeadLetter') {
            <button mat-stroked-button type="button" (click)="act('retry')">Retry now</button>
          }
          @if (d.summary.status === 'Sent' || d.summary.status === 'DeadLetter' || d.summary.status === 'Cancelled') {
            <button mat-stroked-button type="button" (click)="act('resend')">Send again</button>
          }
          @if (d.summary.status === 'Pending' || d.summary.status === 'Failed') {
            <button mat-stroked-button type="button" (click)="act('cancel')">Cancel email</button>
          }
        }
      }
      <button mat-flat-button mat-dialog-close type="button">Close</button>
    </mat-dialog-actions>
  `,
})
export class EmailDetailDialog implements OnInit {
  private readonly id = inject<string>(MAT_DIALOG_DATA);
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  private readonly sanitizer = inject(DomSanitizer);
  readonly canManage = inject(AuthService).can(Permissions.EmailManage);
  readonly detail = signal<EmailOutboxDetailResponse | null>(null);
  readonly preview = signal<EmailPreviewResponse | null>(null);
  readonly html = signal<SafeHtml>('');

  ngOnInit(): void {
    this.load();
    this.api.get<EmailPreviewResponse>(`email-outbox/${this.id}/preview`).subscribe({
      next: (preview) => {
        this.preview.set(preview);
        this.html.set(trustEmailHtml(this.sanitizer, preview.htmlBody));
      },
      error: (e: unknown) => this.notify.error(e),
    });
  }

  act(action: 'retry' | 'resend' | 'cancel'): void {
    const request: Observable<unknown> = this.api.post(`email-outbox/${this.id}/${action}`);
    request.subscribe({
      next: () => {
        this.notify.success(action === 'cancel' ? 'Email cancelled.' : 'Email queued; it will be sent within a few minutes.');
        this.load();
      },
      error: (e: unknown) => this.notify.error(e),
    });
  }

  downloadAttachment(): void {
    this.api.file(`email-outbox/${this.id}/attachment`).subscribe({ next: (file) => saveFile(file, 'attachment.pdf'), error: (e: unknown) => this.notify.error(e) });
  }

  private load(): void {
    this.api.get<EmailOutboxDetailResponse>(`email-outbox/${this.id}`).subscribe({ next: (detail) => this.detail.set(detail), error: (e: unknown) => this.notify.error(e) });
  }
}
