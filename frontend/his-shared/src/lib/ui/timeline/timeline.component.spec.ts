import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TimelineComponent, TimelineEntry } from './timeline.component';

@Component({
  imports: [TimelineComponent],
  template: `<gl-timeline [entries]="entries()" ariaLabel="History" emptyText="Nothing yet" (selected)="picked.push($event)" />`,
})
class HostComponent {
  readonly entries = signal<TimelineEntry[]>([
    { id: '1', kind: 'order', kindLabel: 'Order', tone: 'primary', title: 'Amoxicillin', status: 'Received', detail: '500 mg', at: '2026-06-10T07:00:00Z', route: '/queue/o1' },
    { id: '2', kind: 'note', title: 'Elsewhere', at: '2026-06-09T07:00:00Z', href: '/emr/notes/1' },
    { id: '3', kind: 'note', title: 'Plain', at: '2026-06-08T07:00:00Z' },
  ]);
  picked: TimelineEntry[] = [];
}

/** The shared timeline (HIS-064/065): one entry per row, toned, the title a link only where there is somewhere to go. */
describe('TimelineComponent', () => {
  let fixture: ComponentFixture<HostComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent], providers: [provideRouter([])] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    await fixture.whenStable();
  });

  it('renders each entry with its tone, kind, status and the right kind of link', () => {
    const rows: HTMLElement[] = Array.from(fixture.nativeElement.querySelectorAll('.gl-timeline__entry'));
    expect(rows).toHaveLength(3);
    expect(rows[0].className).toContain('gl-timeline__entry--primary');
    expect(rows[0].querySelector('.gl-timeline__kind')?.textContent?.trim()).toBe('Order');
    expect(rows[0].querySelector('.gl-timeline__status')?.textContent?.trim()).toBe('Received');
    expect(rows[0].querySelector('a.gl-timeline__title')?.getAttribute('href')).toBe('/queue/o1');
    expect(rows[1].querySelector('a.gl-timeline__title')?.getAttribute('href')).toBe('/emr/notes/1');
    expect(rows[2].querySelector('a.gl-timeline__title')).toBeNull();
    expect(fixture.nativeElement.querySelector('.gl-timeline').getAttribute('aria-label')).toBe('History');
  });

  it('says the empty text when there is nothing', async () => {
    fixture.componentInstance.entries.set([]);
    fixture.detectChanges();
    await fixture.whenStable();
    expect(fixture.nativeElement.querySelector('.gl-timeline__empty')?.textContent?.trim()).toBe('Nothing yet');
  });
});
