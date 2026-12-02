import { Component, computed, input } from '@angular/core';
import { MONTHS } from '../core/constants';
import { formatInr } from '../core/format';
import { DashboardTrendPoint } from '../core/models';

const HEIGHT = 160;
const BAR = 14;
const GAP = 4;
const SLOT = 64;

/** Grouped bar chart of invoiced vs collected per month, with an accessible data table. */
@Component({
  selector: 'app-trend-chart',
  template: `
    <figure class="trend-chart">
      <svg [attr.viewBox]="'0 0 ' + width() + ' ' + (HEIGHT + 24)" role="img" [attr.aria-label]="summary()" preserveAspectRatio="xMidYMid meet">
        <line x1="0" [attr.x2]="width()" [attr.y1]="HEIGHT" [attr.y2]="HEIGHT" class="axis" />
        @for (bar of bars(); track bar.label) {
          <g>
            <rect [attr.x]="bar.x" [attr.y]="HEIGHT - bar.invoiced" [attr.width]="BAR" [attr.height]="bar.invoiced" rx="3" class="bar-invoiced">
              <title>{{ bar.label }} invoiced {{ bar.invoicedText }}</title>
            </rect>
            <rect [attr.x]="bar.x + BAR + GAP" [attr.y]="HEIGHT - bar.collected" [attr.width]="BAR" [attr.height]="bar.collected" rx="3" class="bar-collected">
              <title>{{ bar.label }} collected {{ bar.collectedText }}</title>
            </rect>
            <text [attr.x]="bar.x + BAR + GAP / 2" [attr.y]="HEIGHT + 18" text-anchor="middle" class="tick">{{ bar.short }}</text>
          </g>
        }
      </svg>
      <figcaption class="legend">
        <span><i class="swatch bar-invoiced"></i>Invoiced</span>
        <span><i class="swatch bar-collected"></i>Collected</span>
      </figcaption>
      <table class="visually-hidden">
        <caption>Invoiced and collected by month</caption>
        <thead>
          <tr><th scope="col">Month</th><th scope="col">Invoiced</th><th scope="col">Collected</th></tr>
        </thead>
        <tbody>
          @for (bar of bars(); track bar.label) {
            <tr><th scope="row">{{ bar.label }}</th><td>{{ bar.invoicedText }}</td><td>{{ bar.collectedText }}</td></tr>
          }
        </tbody>
      </table>
    </figure>
  `,
})
export class TrendChart {
  readonly points = input.required<DashboardTrendPoint[]>();
  readonly HEIGHT = HEIGHT;
  readonly BAR = BAR;
  readonly GAP = GAP;
  readonly width = computed(() => Math.max(1, this.points().length) * SLOT);
  readonly bars = computed(() => {
    const points = this.points();
    const max = Math.max(1, ...points.map((p) => Math.max(p.invoiced, p.collected)));
    const scale = (value: number) => (value > 0 ? Math.max(2, Math.round((value / max) * (HEIGHT - 8))) : 0);
    return points.map((p, index) => ({
      x: index * SLOT + (SLOT - (BAR * 2 + GAP)) / 2,
      label: `${MONTHS[p.month - 1]} ${p.year}`,
      short: MONTHS[p.month - 1].slice(0, 3),
      invoiced: scale(p.invoiced),
      collected: scale(p.collected),
      invoicedText: formatInr(p.invoiced),
      collectedText: formatInr(p.collected),
    }));
  });
  readonly summary = computed(() => `Invoiced and collected over the last ${this.points().length} months`);
}
