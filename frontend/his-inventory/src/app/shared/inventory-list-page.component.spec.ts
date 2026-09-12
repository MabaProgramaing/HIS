import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideTranslateService } from '@ngx-translate/core';
import { InventoryListPageComponent } from './inventory-list-page.component';
import { ListExportService } from './list-export.service';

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
      providers: [
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        // The frame injects the export service for its button; none of these tests export.
        { provide: ListExportService, useValue: { exporting: signal(false), download: () => undefined } },
      ],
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

  it('distinguishes a loaded count from a real total', () => {
    // The whole point of the API change. With no totalCount the bar must not claim "20 results" for
    // twenty loaded rows out of two hundred -- that was the defect on six screens, including a
    // recall page whose partial sum read as total exposure.
    // The catalogue is not loaded in the harness, so the pipe emits the key -- which is exactly
    // what matters here: which of the three phrasings the bar chose.
    const withoutTotal = create({ resultCount: 20, hasMore: true });
    expect(withoutTotal.nativeElement.querySelector('.inventory-list__count').textContent).toContain(
      'common.resultsLoaded',
    );

    const withTotal = create({ resultCount: 20, totalCount: 143, hasMore: true });
    expect(withTotal.nativeElement.querySelector('.inventory-list__count').textContent).toContain(
      'common.resultsOfTotal',
    );
  });

  it('states a single figure once every matching row is loaded', () => {
    // "12 of 12" invites the reader to work out whether anything is missing. It is not.
    const fixture = create({ resultCount: 12, totalCount: 12 });

    const text = fixture.nativeElement.querySelector('.inventory-list__count').textContent;
    expect(text).toContain('common.resultsFiltered');
    expect(text).not.toContain('common.resultsOfTotal');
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
