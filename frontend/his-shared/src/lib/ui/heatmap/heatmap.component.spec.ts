import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HeatmapCell, HeatmapComponent } from './heatmap.component';

@Component({
  imports: [HeatmapComponent],
  template: `
    <gl-heatmap
      [rows]="rows"
      [columns]="columns"
      [cells]="cells()"
      cornerLabel="Warehouse / Category"
      ariaLabel="Days of cover"
      [low]="7"
      [high]="30"
      (cellSelected)="selected.push($event)"
    />
  `,
})
class HostComponent {
  readonly rows = [
    { id: 'wh1', label: 'Main store' },
    { id: 'wh2', label: 'Theatre store' },
  ];
  readonly columns = [
    { id: 'c1', label: 'Drugs' },
    { id: 'c2', label: 'Consumables' },
  ];
  readonly cells = signal<HeatmapCell[]>([
    { rowId: 'wh1', columnId: 'c1', value: 3, label: '3 d' },
    { rowId: 'wh1', columnId: 'c2', value: 12 },
    { rowId: 'wh2', columnId: 'c1', value: 90, tone: 'warning' },
    // wh2 × c2 has no cell at all: no data.
  ]);
  readonly selected: HeatmapCell[] = [];
}

/**
 * What the grid promises (HIS-061): every row × column pair renders once, colour comes from the
 * caller's tone first and the scale second, "no data" is never drawn as zero, and the whole thing
 * is one tab stop (roving tabindex) that arrows walk and Enter selects.
 */
describe('HeatmapComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    await fixture.whenStable();
  });

  function cells(): HTMLElement[] {
    return Array.from(fixture.nativeElement.querySelectorAll('[role="gridcell"]'));
  }

  it('renders one cell per row and column, shaded by tone or by the scale, and hatches missing data', () => {
    const rendered = cells();
    expect(rendered).toHaveLength(4);

    expect(rendered[0].className).toContain('gl-heatmap__cell--danger'); // 3 < low
    expect(rendered[0].textContent?.trim()).toBe('3 d');
    expect(rendered[1].className).toContain('gl-heatmap__cell--warning'); // 12 between low and high
    expect(rendered[2].className).toContain('gl-heatmap__cell--warning'); // caller's tone wins over 90 >= high
    expect(rendered[3].className).toContain('gl-heatmap__cell--empty');
    expect(rendered[3].textContent?.trim()).toBe('—');
    expect(rendered[3].getAttribute('aria-label')).toBe('Theatre store × Consumables: —');
  });

  it('is one tab stop that the arrow keys walk and Enter selects; an empty cell selects nothing', () => {
    expect(cells().map((c) => c.getAttribute('tabindex'))).toEqual(['0', '-1', '-1', '-1']);

    const key = (index: number, k: string) => cells()[index].dispatchEvent(new KeyboardEvent('keydown', { key: k, bubbles: true }));

    key(0, 'ArrowRight');
    fixture.detectChanges();
    key(1, 'ArrowDown');
    fixture.detectChanges();

    expect(cells()[3].getAttribute('aria-selected')).toBe('true');
    expect(cells().map((c) => c.getAttribute('tabindex'))).toEqual(['-1', '-1', '-1', '0']);
    expect(document.activeElement).toBe(cells()[3]);

    key(3, 'Enter');
    expect(host.selected).toHaveLength(0);

    key(3, 'Home');
    fixture.detectChanges();
    key(2, 'Enter');
    expect(host.selected).toHaveLength(1);
    expect(host.selected[0]).toMatchObject({ rowId: 'wh2', columnId: 'c1', value: 90 });
  });

  it('selects on click too', () => {
    cells()[0].click();
    expect(host.selected).toHaveLength(1);
    expect(host.selected[0].rowId).toBe('wh1');
  });
});
