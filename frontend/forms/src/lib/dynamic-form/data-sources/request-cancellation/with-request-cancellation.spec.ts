import { Subject } from 'rxjs';
import type { FieldOption, FieldOptionSource } from '../../../contracts/data-source';
import { withRequestCancellation } from './with-request-cancellation';

describe('withRequestCancellation', () => {
  it('passes resolveById through unchanged', () => {
    const source: FieldOptionSource = { search: () => new Subject(), resolveById: () => new Subject() };
    const resolveSpy = jest.spyOn(source, 'resolveById');

    withRequestCancellation(source).resolveById('c1');

    expect(resolveSpy).toHaveBeenCalledWith('c1');
  });

  it('suppresses an OLDER search result that resolves AFTER a newer search has started -- the newer one wins', () => {
    const firstQuery$ = new Subject<readonly FieldOption[]>();
    const secondQuery$ = new Subject<readonly FieldOption[]>();
    const responses = [firstQuery$, secondQuery$];
    let callIndex = 0;

    const source: FieldOptionSource = {
      search: () => responses[callIndex++],
      resolveById: () => new Subject(),
    };

    const cancellable = withRequestCancellation(source);
    const firstResults: (readonly FieldOption[])[] = [];
    const secondResults: (readonly FieldOption[])[] = [];

    cancellable.search('ac').subscribe((options) => firstResults.push(options));
    cancellable.search('acm').subscribe((options) => secondResults.push(options));

    // The older ("ac") request resolves AFTER the newer one started -- a slow network response landing late.
    firstQuery$.next([{ id: 'stale', label: 'Stale result' }]);
    secondQuery$.next([{ id: 'fresh', label: 'Fresh result' }]);

    expect(firstResults).toEqual([]); // dropped -- superseded before it resolved
    expect(secondResults).toEqual([[{ id: 'fresh', label: 'Fresh result' }]]);
  });

  it('delivers a result normally when no newer search has started', () => {
    const query$ = new Subject<readonly FieldOption[]>();
    const source: FieldOptionSource = { search: () => query$, resolveById: () => new Subject() };
    const results: (readonly FieldOption[])[] = [];

    withRequestCancellation(source)
      .search('ac')
      .subscribe((options) => results.push(options));

    query$.next([{ id: 'c1', label: 'Acme' }]);

    expect(results).toEqual([[{ id: 'c1', label: 'Acme' }]]);
  });
});
