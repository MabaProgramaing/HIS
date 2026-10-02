import { markersFor, preferredView } from './body-sites';

describe('body-sites', () => {
  it("puts the patient's right on the viewer's left from the front", () => {
    expect(markersFor('knee', 'Right', 'front')).toEqual([{ x: 40, y: 70 }]);
    expect(markersFor('knee', 'Left', 'front')).toEqual([{ x: 60, y: 70 }]);
  });

  it('swaps the sides from the back', () => {
    expect(markersFor('knee', 'Left', 'back')).toEqual([{ x: 40, y: 70 }]);
    expect(markersFor('knee', 'Right', 'back')).toEqual([{ x: 60, y: 70 }]);
  });

  it('marks both sides for a bilateral finding', () => {
    expect(markersFor('shoulder', 'Bilateral', 'front')).toHaveLength(2);
  });

  it('shows nothing on a view that cannot see the site, or for an unmapped code', () => {
    expect(markersFor('spine', 'NotApplicable', 'front')).toEqual([]);
    expect(markersFor('chest', 'NotApplicable', 'back')).toEqual([]);
    expect(markersFor('skin', 'NotApplicable', 'front')).toEqual([]);
    expect(markersFor(null, 'Left', 'front')).toEqual([]);
  });

  it('opens on the back only for back-only sites', () => {
    expect(preferredView('spine')).toBe('back');
    expect(preferredView('kidney')).toBe('back');
    expect(preferredView('knee')).toBe('front');
    expect(preferredView(null)).toBe('front');
  });
});
