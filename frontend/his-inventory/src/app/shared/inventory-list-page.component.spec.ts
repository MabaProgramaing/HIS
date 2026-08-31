import { TestBed } from '@angular/core/testing';
import { provideTranslateService } from '@ngx-translate/core';
import { InventoryListPageComponent } from './inventory-list-page.component';

/**
 * The template exists to make three states impossible to get wrong across 22 pages, so those three
 * are what this pins.
 */
describe('InventoryListPageComponent', () => {
  function create(inputs: Record<string, unknown> = {}) {
    const fixture = TestBed.createComponent(InventoryListPageComponent);
    for (const [key, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(key, value);
    }
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [InventoryListPageComponent],
      providers: [provideTranslateService({ lang: 'en', fallbackLang: 'en' })],
    });
  });

  it('shows the table when there is no error', () => {
    const fixture = create({ resultCount: 12 });

    expect(fixture.nativeElement.querySelector('.inventory-list__card')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('.inventory-empty')).toBeFalsy();
  });

  it('replaces the table with an inline error, not a toast', () => {
    // A toast disappears and leaves an empty table behind it, which reads exactly like "no results".
    // Those two must never look alike on a stock screen.
    const fixture = create({ error: 'Gateway timeout' });

    expect(fixture.nativeElement.querySelector('.inventory-empty')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('.inventory-list__card')).toBeFalsy();
    expect(fixture.nativeElement.textContent).toContain('Gateway timeout');
  });

  it('hides the result bar while erroring, since there is no result to report', () => {
    const fixture = create({ error: 'Gateway timeout', resultCount: 5 });

    expect(fixture.nativeElement.querySelector('.inventory-list__results')).toBeFalsy();
  });

  it('announces the count politely so a server-side filter is perceivable', () => {
    const fixture = create({ resultCount: 12 });

    const count = fixture.nativeElement.querySelector('.inventory-list__count');
    expect(count.getAttribute('aria-live')).toBe('polite');
  });

  it('offers load-more only when there is more and nothing is in flight', () => {
    const fixture = create({ hasMore: true });
    expect(fixture.nativeElement.querySelector('.inventory-list__more')).toBeTruthy();

    fixture.componentRef.setInput('loading', true);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.inventory-list__more')).toBeFalsy();
  });

  it('shows a chip per active filter so a short list is explicable', () => {
    const fixture = create({ resultCount: 2, filterSummary: ['Status: Active', 'Warehouse: Main'] });

    const chips = fixture.nativeElement.querySelectorAll('.inventory-list__chip');
    expect(chips.length).toBe(2);
  });

  it('offers no clear-filters affordance when nothing is filtered', () => {
    const fixture = create({ resultCount: 40 });

    expect(fixture.nativeElement.querySelector('.inventory-list__chips')).toBeFalsy();
  });
});
