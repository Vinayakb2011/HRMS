import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatCardModule } from '@angular/material/card';
import { MatTableModule } from '@angular/material/table';
import { Api } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { Permissions, SCHEDULE_TYPES } from '../../core/constants';
import { WordsPipe } from '../../core/format';
import { SchedulerConfigurationResponse, SchedulerStatusResponse } from '../../core/models';
import { Notify } from '../../core/notify';
import { Dialogs } from '../../shared/dialogs';
import { StatusChip } from '../../shared/list';
import { Loading } from '../../shared/pager';

export function describeSchedule(job: SchedulerConfigurationResponse): string {
  const time = job.timeOfDay?.slice(0, 5) ?? '';
  switch (job.scheduleType) {
    case 'Monthly':
      return `Monthly on day ${job.dayOfMonth} at ${time}`;
    case 'LastDayOfMonth':
      return `Last day of each month at ${time}`;
    case 'Daily':
      return `Daily at ${time}`;
    case 'Interval':
      return `Every ${job.intervalMinutes} minutes`;
    default:
      return job.scheduleType;
  }
}

@Component({
  selector: 'app-scheduler',
  imports: [RouterLink, DatePipe, MatButtonModule, MatIconModule, MatCardModule, MatTableModule, StatusChip, Loading, WordsPipe],
  template: `
    <div class="page-header">
      <h1>Scheduler</h1>
      <span class="spacer"></span>
      <button mat-stroked-button type="button" (click)="load()"><mat-icon svgIcon="refresh" />Refresh</button>
    </div>
    <p class="muted">
      Jobs run in the HotelRental Scheduler Windows service. Times use each job's time zone. A run that was missed while the service was stopped is run once when it
      starts again.
    </p>
    <app-loading [active]="loading()" />
    @if (status(); as s) {
      <mat-card class="section-card">
        <mat-card-content>
          <dl class="kv">
            <dt>Worker</dt>
            <dd>
              <app-status [value]="s.workerOnline ? 'Online' : 'Offline'" [label]="s.workerOnline ? 'Online' : 'Offline'" />
              last heartbeat {{ (s.lastHeartbeatAt | date: 'dd-MMM-yyyy HH:mm:ss') || 'never' }} {{ s.workerMachine ? 'on ' + s.workerMachine : '' }}
            </dd>
            <dt>Next monthly billing</dt>
            <dd>{{ (s.nextMonthlyRunAt | date: 'dd-MMM-yyyy HH:mm') || 'Not scheduled' }}</dd>
            <dt>This month</dt>
            <dd>
              @if (s.currentMonthExecutionId) {
                <a [routerLink]="['/executions', s.currentMonthExecutionId]">{{ s.currentMonthBillingStatus | words }}</a>
              } @else {
                {{ s.currentMonthBillingStatus || 'Not run yet' }}
              }
            </dd>
          </dl>
          @for (warning of s.warnings; track warning) {
            <p class="warning-banner">{{ warning }}</p>
          }
        </mat-card-content>
      </mat-card>
    }
    <div class="table-wrap">
      <table mat-table [dataSource]="jobs()">
        <ng-container matColumnDef="job">
          <th mat-header-cell *matHeaderCellDef>Job</th>
          <td mat-cell *matCellDef="let j">
            <strong>{{ j.displayName }}</strong><br /><small class="muted">{{ j.description }}</small>
          </td>
        </ng-container>
        <ng-container matColumnDef="schedule">
          <th mat-header-cell *matHeaderCellDef>Schedule</th>
          <td mat-cell *matCellDef="let j">
            {{ describe(j) }}<br /><small class="muted">{{ j.timeZoneId }}{{ j.isEnabled ? '' : ' · paused' }}</small>
          </td>
        </ng-container>
        <ng-container matColumnDef="last">
          <th mat-header-cell *matHeaderCellDef>Last run</th>
          <td mat-cell *matCellDef="let j">
            @if (j.lastRunAt) {
              {{ j.lastRunAt | date: 'dd-MMM-yyyy HH:mm' }} <app-status [value]="j.lastStatus" /><br /><small class="muted">{{ j.lastMessage }}</small>
            } @else {
              Never
            }
          </td>
        </ng-container>
        <ng-container matColumnDef="next">
          <th mat-header-cell *matHeaderCellDef>Next run</th>
          <td mat-cell *matCellDef="let j">{{ j.isEnabled ? (j.nextRunAt | date: 'dd-MMM-yyyy HH:mm') : 'Paused' }}</td>
        </ng-container>
        <ng-container matColumnDef="actions">
          <th mat-header-cell *matHeaderCellDef></th>
          <td mat-cell *matCellDef="let j" class="actions-cell">
            @if (canManage) {
              <button mat-button type="button" (click)="edit(j)">Edit</button>
              @if (j.jobName === 'MonthlyInvoiceGeneration') {
                <a mat-button routerLink="/billing-run">Run billing</a>
              } @else if (j.isEnabled) {
                <button mat-button type="button" (click)="runNow(j)">Run now</button>
              }
            }
          </td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns"></tr>
      </table>
    </div>
  `,
})
export class SchedulerPage implements OnInit {
  private readonly api = inject(Api);
  private readonly notify = inject(Notify);
  private readonly dialogs = inject(Dialogs);
  readonly canManage = inject(AuthService).can(Permissions.SchedulerManage);
  readonly status = signal<SchedulerStatusResponse | null>(null);
  readonly jobs = signal<SchedulerConfigurationResponse[]>([]);
  readonly loading = signal(false);
  readonly columns = ['job', 'schedule', 'last', 'next', 'actions'];
  readonly describe = describeSchedule;

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.api.get<SchedulerStatusResponse>('scheduler/status').subscribe({ next: (status) => this.status.set(status), error: (e: unknown) => this.notify.error(e) });
    this.api.get<SchedulerConfigurationResponse[]>('scheduler/configuration').subscribe({
      next: (jobs) => {
        this.jobs.set(jobs);
        this.loading.set(false);
      },
      error: (e: unknown) => {
        this.loading.set(false);
        this.notify.error(e);
      },
    });
  }

  edit(job: SchedulerConfigurationResponse): void {
    this.dialogs
      .form<SchedulerConfigurationResponse>(
        {
          title: `Schedule: ${job.displayName}`,
          intro: 'Monthly needs a day and time; Last day of month and Daily need a time; Interval needs minutes (1-1440).',
          fields: [
            { key: 'scheduleType', label: 'Schedule', type: 'select', required: true, options: SCHEDULE_TYPES },
            { key: 'dayOfMonth', label: 'Day of month', type: 'number', min: 1, max: 31, hint: 'Shorter months use their last day.' },
            { key: 'timeOfDay', label: 'Time', type: 'time' },
            { key: 'intervalMinutes', label: 'Interval (minutes)', type: 'number', min: 1, max: 1440 },
            { key: 'timeZoneId', label: 'Time zone', required: true },
            { key: 'isEnabled', label: 'Enabled', type: 'checkbox' },
          ],
          value: { ...job },
          save: (value) => this.api.put(`scheduler/configuration/${job.jobName}`, value),
        },
        '560px',
      )
      .subscribe((saved) => {
        if (saved) {
          this.notify.success('Schedule saved.');
          this.load();
        }
      });
  }

  runNow(job: SchedulerConfigurationResponse): void {
    this.api.post(`scheduler/jobs/${job.jobName}/run`).subscribe({
      next: () => {
        this.notify.success(`${job.displayName} will run on the worker's next check (within a minute).`);
        this.load();
      },
      error: (e: unknown) => this.notify.error(e),
    });
  }
}
