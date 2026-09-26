import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { StatTileComponent, StatTileTone } from './stat-tile.component';

@Component({
  imports: [StatTileComponent],
  template: `
    <gl-stat-tile
      label="Expiring within 30 days"
      icon="pi-clock"
      [count]="count()"
      [tone]="tone()"
      [route]="route()"
      [queryParams]="{ days: '30' }"
    />
  `,
})
class HostComponent {
  readonly count = signal<number | null>(null);
  readonly tone = signal<StatTileTone>('warning');
  readonly route = signal<string | null>('/expiring-stock');
}

/**
 * A tile is a link with a number (HIS-061): a skeleton until the number arrives, the count in its
 * accessible name once it has, the route and its filters on the anchor, and the alert border only
 * when a warning or danger tile actually has something in it.
 */
describe('StatTileComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent], providers: [provideRouter([])] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    await fixture.whenStable();
  });

  it('shows a skeleton rather than a zero while the count is unknown', () => {
    expect(fixture.nativeElement.querySelector('p-skeleton')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('.gl-stat-tile').getAttribute('aria-label')).toBe('Expiring within 30 days');
    expect(fixture.nativeElement.querySelector('.gl-stat-tile').className).not.toContain('gl-stat-tile--alert');
  });

  it('links to the route with its query params and puts the count in the accessible name', async () => {
    host.count.set(4);
    fixture.detectChanges();
    await fixture.whenStable();

    const anchor: HTMLAnchorElement = fixture.nativeElement.querySelector('a.gl-stat-tile');
    expect(anchor).not.toBeNull();
    expect(anchor.getAttribute('href')).toBe('/expiring-stock?days=30');
    expect(anchor.getAttribute('aria-label')).toBe('Expiring within 30 days: 4');
    expect(anchor.querySelector('.gl-stat-tile__value')?.textContent?.trim()).toBe('4');
    expect(anchor.className).toContain('gl-stat-tile--warning');
    expect(anchor.className).toContain('gl-stat-tile--alert');
  });

  it('is calm at zero and static without a route', async () => {
    host.count.set(0);
    host.route.set(null);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('a.gl-stat-tile')).toBeNull();
    const tile: HTMLElement = fixture.nativeElement.querySelector('div.gl-stat-tile');
    expect(tile.className).not.toContain('gl-stat-tile--alert');
  });
});
