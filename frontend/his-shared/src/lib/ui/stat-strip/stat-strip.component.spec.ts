import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { StatStripComponent, StatStripEntry } from './stat-strip.component';

/**
 * The hiding rule is the whole reason this component exists, so most of these are about which
 * figures survive: a known zero is usually the absence of a problem and does not earn space, while
 * a figure that has not arrived must not be mistaken for one that has.
 */
function create(entries: StatStripEntry[]) {
  TestBed.configureTestingModule({ providers: [provideRouter([])] });
  const fixture = TestBed.createComponent(StatStripComponent);
  fixture.componentRef.setInput('entries', entries);
  fixture.detectChanges();
  return fixture;
}

function labels(fixture: ReturnType<typeof create>): string[] {
  return Array.from(fixture.nativeElement.querySelectorAll('.gl-stat-strip__label')).map((node) =>
    (node as HTMLElement).textContent?.trim() ?? '',
  );
}

describe('StatStripComponent', () => {
  it('hides a figure that is zero', () => {
    const fixture = create([
      { label: 'On hand', value: 120 },
      { label: 'Quarantined', value: 0 },
      { label: 'Open recalls', value: 0 },
    ]);

    expect(labels(fixture)).toEqual(['On hand']);
  });

  // Zero stock is itself the news, which is why the page gets to say so per entry.
  it('keeps a zero the page marked as always worth stating', () => {
    const fixture = create([
      { label: 'On hand', value: 0, always: true },
      { label: 'Open recalls', value: 0 },
    ]);

    expect(labels(fixture)).toEqual(['On hand']);
    expect(fixture.nativeElement.querySelector('.gl-stat-strip__value').textContent).toContain('0');
  });

  it('treats a formatted zero as zero, but not a string that merely starts with one', () => {
    const fixture = create([
      { label: 'Quarantined', value: '0' },
      { label: 'Counted', value: '0 of 4' },
      { label: 'Expiry', value: '—' },
    ]);

    expect(labels(fixture)).toEqual(['Counted', 'Expiry']);
  });

  it('shows a skeleton rather than a zero while a figure is still loading', () => {
    const fixture = create([{ label: 'On hand', value: null }]);

    expect(labels(fixture)).toEqual(['On hand']);
    expect(fixture.nativeElement.querySelector('p-skeleton')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('.gl-stat-strip__value a')).toBeNull();
  });

  it('makes a figure with a route a link into the rows behind it', () => {
    const fixture = create([{ label: 'Open documents', value: 3, route: '/purchase-orders' }]);

    const link = fixture.nativeElement.querySelector('.gl-stat-strip__value a');
    expect(link).not.toBeNull();
    expect(link.getAttribute('href')).toBe('/purchase-orders');
    expect(link.textContent).toContain('3');
  });

  it('leaves a figure without a route as plain text', () => {
    const fixture = create([{ label: 'On hand', value: 120 }]);

    expect(fixture.nativeElement.querySelector('.gl-stat-strip__value a')).toBeNull();
    expect(fixture.nativeElement.querySelector('.gl-stat-strip__value').textContent).toContain('120');
  });

  // Two hairlines across an empty page are worse than nothing at all.
  it('renders nothing when every figure has been filtered out', () => {
    const fixture = create([
      { label: 'Quarantined', value: 0 },
      { label: 'Open recalls', value: 0 },
    ]);

    expect(fixture.nativeElement.querySelector('.gl-stat-strip')).toBeNull();
  });

  it('tones the figure without tinting a block behind it', () => {
    const fixture = create([{ label: 'Expiring', value: 4, tone: 'warning' }]);

    const fact = fixture.nativeElement.querySelector('.gl-stat-strip__fact');
    expect(fact.className).toContain('gl-stat-strip__fact--warning');
  });

  it('adds no tone modifier for the default neutral tone', () => {
    const fixture = create([{ label: 'On hand', value: 1 }]);

    expect(fixture.nativeElement.querySelector('.gl-stat-strip__fact').className).not.toContain('--');
  });
});
