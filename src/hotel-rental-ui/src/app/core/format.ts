import { Pipe, PipeTransform } from '@angular/core';
import { MONTHS, splitWords } from './constants';

const rupees = new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', minimumFractionDigits: 2, maximumFractionDigits: 2 });

/** Indian grouping: 826000 -> ₹8,26,000.00 */
export function formatInr(value: number | null | undefined): string {
  return value === null || value === undefined ? '' : rupees.format(value);
}

export function periodLabel(year: number | null | undefined, month: number | null | undefined): string {
  return year && month ? `${MONTHS[month - 1]} ${year}` : '';
}

/** Today's date as yyyy-MM-dd in the browser's time zone. */
export function todayIso(): string {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
}

@Pipe({ name: 'inr' })
export class InrPipe implements PipeTransform {
  transform(value: number | null | undefined): string {
    return formatInr(value);
  }
}

@Pipe({ name: 'period' })
export class PeriodPipe implements PipeTransform {
  transform(year: number | null | undefined, month: number | null | undefined): string {
    return periodLabel(year, month);
  }
}

@Pipe({ name: 'words' })
export class WordsPipe implements PipeTransform {
  transform(value: string | null | undefined): string {
    return splitWords(value);
  }
}
