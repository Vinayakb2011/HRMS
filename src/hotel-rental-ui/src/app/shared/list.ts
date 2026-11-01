import { Component, computed, inject, input, signal } from '@angular/core';
import { PageEvent } from '@angular/material/paginator';
import { Api } from '../core/api';
import { splitWords } from '../core/constants';
import { PagedResult } from '../core/models';
import { Notify } from '../core/notify';

const SUCCESS = new Set(['Sent', 'Paid', 'Completed', 'Approved', 'Succeeded', 'IncludedInInvoice', 'Ready', 'Active', 'Current', 'Online', 'true']);
const WARNING = new Set([
  'Pending',
  'QueuedForEmail',
  'PartiallyPaid',
  'Generated',
  'Processing',
  'Running',
  'Held',
  'Skipped',
  'PartiallyCompleted',
  'Draft',
  'Entered',
  'Scheduled',
  'Expired',
]);
const DANGER = new Set(['EmailFailed', 'Overdue', 'DeadLetter', 'Error', 'Failed', 'Offline', 'Locked', 'false']);

export function statusTone(value: string | null | undefined): string {
  if (!value) {
    return 'neutral';
  }
  return SUCCESS.has(value) ? 'success' : WARNING.has(value) ? 'warning' : DANGER.has(value) ? 'danger' : 'neutral';
}

/** Coloured status label ("QueuedForEmail" -> "Queued For Email"). */
@Component({
  selector: 'app-status',
  template: `<span [class]="'status status-' + tone()">{{ text() }}</span>`,
})
export class StatusChip {
  readonly value = input<string | null | undefined>();
  readonly label = input<string | null>(null);
  readonly tone = computed(() => statusTone(this.value()));
  readonly text = computed(() => this.label() ?? splitWords(this.value()));
}

/** Server-paged list state for mat-table + mat-paginator. Create in a field initializer. */export class PagedList<T> {
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  readonly result = signal<PagedResult<T>>({ items: [], page: 1, pageSize: 25, totalCount: 0 });
  readonly loading = signal(false);
  query: Record<string, unknown>;

  constructor(
    private readonly path: string,
    initial: Record<string, unknown> = {},
  ) {
    this.query = { page: 1, pageSize: 25, ...initial };
  }

  load(patch: Record<string, unknown> = {}): void {
    this.query = { ...this.query, ...patch };
    this.loading.set(true);
    this.api.get<PagedResult<T>>(this.path, this.query).subscribe({
      next: (result) => {
        this.result.set(result);
        this.loading.set(false);
      },
      error: (error: unknown) => {
        this.loading.set(false);
        this.notify.error(error, 'Could not load the list.');
      },
    });
  }

  search(filters: Record<string, unknown>): void {
    this.load({ ...filters, page: 1 });
  }

  onPage(event: PageEvent): void {
    this.load({ page: event.pageIndex + 1, pageSize: event.pageSize });
  }
}
