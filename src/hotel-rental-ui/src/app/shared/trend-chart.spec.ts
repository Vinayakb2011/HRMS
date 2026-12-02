import { TestBed } from '@angular/core/testing';
import { TrendChart } from './trend-chart';

describe('TrendChart', () => {
  it('scales bars to the largest value and lists every month in the hidden table', () => {
    const fixture = TestBed.createComponent(TrendChart);
    fixture.componentRef.setInput('points', [
      { year: 2026, month: 10, invoiced: 100000, collected: 50000 },
      { year: 2026, month: 11, invoiced: 0, collected: 200000 },
    ]);
    fixture.detectChanges();
    const bars = fixture.componentInstance.bars();
    expect(bars[1].collected).toBe(152);
    expect(bars[0].collected).toBe(38);
    expect(bars[1].invoiced).toBe(0);
    const rows = (fixture.nativeElement as HTMLElement).querySelectorAll('tbody tr');
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('October 2026');
  });
});
