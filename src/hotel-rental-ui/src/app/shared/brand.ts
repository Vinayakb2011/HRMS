import { Component, inject, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { AppIcons } from '../core/icons';

@Component({
  selector: 'app-brand',
  imports: [MatIconModule],
  template: `
    <span class="brand-mark" aria-hidden="true"><mat-icon svgIcon="apartment" /></span>
    @if (!compact()) {
      <span class="brand-text">
        <strong>Hotel Rental</strong>
        <small>Invoice Management</small>
      </span>
    }
  `,
  host: { class: 'brand' },
})
export class Brand {
  readonly compact = input(false);

  constructor() {
    inject(AppIcons);
  }
}
