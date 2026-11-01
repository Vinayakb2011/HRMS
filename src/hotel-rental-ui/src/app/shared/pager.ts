import { Component, input } from '@angular/core';
import { MatPaginatorModule } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { PagedList } from './list';

/** Progress bar + paginator bound to a PagedList. */
@Component({
  selector: 'app-pager',
  imports: [MatPaginatorModule],
  template: `
    <mat-paginator
      [length]="list().result().totalCount"
      [pageIndex]="list().result().page - 1"
      [pageSize]="list().result().pageSize"
      [pageSizeOptions]="[25, 50, 100, 200]"
      (page)="list().onPage($event)"
      showFirstLastButtons
    />
  `,
})
export class Pager {
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  readonly list = input.required<PagedList<any>>();
}

@Component({
  selector: 'app-loading',
  imports: [MatProgressBarModule],
  template: `
    <div class="loading-slot">
      @if (active()) {
        <mat-progress-bar mode="indeterminate" />
      }
    </div>
  `,
})
export class Loading {
  readonly active = input(false);
}
