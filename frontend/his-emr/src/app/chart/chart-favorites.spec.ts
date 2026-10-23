import { CHART_GROUPS, ChartTab, isChartTab } from './chart-navigation';
import { GENERAL_FAVORITES, defaultFavoritesFor, favoritesStorageKey, readFavorites, writeFavorites } from './chart-favorites';

describe('chart favourites', () => {
  const everyTab = new Set<ChartTab>(CHART_GROUPS.flatMap((group) => group.tabs.map((tab) => tab.key)));
  const DEPARTMENT_CODES = [
    'ORTHO', 'CARDIO', 'PEDS', 'OBGYN', 'EM', 'ICU', 'NEURO', 'DERMA', 'PSYCH', 'OPHTHA',
    'ENT', 'URO', 'NEPHRO', 'ONCO', 'RADIO', 'PHYSIO', 'ENDO', 'DENTAL', 'OUTPATIENT',
  ];

  afterEach(() => localStorage.clear());

  it('leads a physiotherapy chart with the rehabilitation record', () => {
    expect(defaultFavoritesFor('  physio ')).toEqual(
      expect.arrayContaining(['outcomeMeasures', 'carePlans', 'followUps']),
    );
  });

  it('falls back to the general list for no department or an unknown one', () => {
    expect(defaultFavoritesFor(null)).toBe(GENERAL_FAVORITES);
    expect(defaultFavoritesFor('')).toBe(GENERAL_FAVORITES);
    expect(defaultFavoritesFor('NOT_A_DEPARTMENT')).toBe(GENERAL_FAVORITES);
  });

  it('only names areas the chart has, and keeps each list short enough to scan', () => {
    for (const code of [...DEPARTMENT_CODES, null]) {
      const favorites = defaultFavoritesFor(code);
      expect(favorites.length).toBeGreaterThan(0);
      expect(favorites.length).toBeLessThanOrEqual(6);
      for (const tab of favorites) {
        expect(everyTab.has(tab)).toBe(true);
      }
    }
  });

  it('keeps each clinician their own list per department', () => {
    const mine = favoritesStorageKey('u1', 'physio');
    writeFavorites(mine, ['vitals', 'carePlans']);

    expect(readFavorites(mine, isChartTab)).toEqual(['vitals', 'carePlans']);
    expect(readFavorites(favoritesStorageKey('u2', 'PHYSIO'), isChartTab)).toBeNull();
    expect(readFavorites(favoritesStorageKey('u1', 'ORTHO'), isChartTab)).toBeNull();
  });

  it('drops areas the chart no longer has and survives a corrupt entry', () => {
    const key = favoritesStorageKey('u1', null);
    localStorage.setItem(key, JSON.stringify(['vitals', 'retiredTab', 3]));
    expect(readFavorites(key, isChartTab)).toEqual(['vitals']);

    localStorage.setItem(key, '{not json');
    expect(readFavorites(key, isChartTab)).toBeNull();
  });
});
