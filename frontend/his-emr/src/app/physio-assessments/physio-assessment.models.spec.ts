import { painLevel, regionAt, testGroupFor, worstPain } from './physio-assessment.models';

describe('physiotherapy assessment rules (client side)', () => {
  it('names the region a point falls in, with the patient\'s side', () => {
    // Front view: the patient's right is the viewer's left.
    expect(regionAt('Anterior', 0.39, 0.73)).toBe('KNEE-R');
    expect(regionAt('Anterior', 0.61, 0.73)).toBe('KNEE-L');
    // Back view: the patient's right is the viewer's right.
    expect(regionAt('Posterior', 0.61, 0.73)).toBe('POPLITEAL-R');
    expect(regionAt('Posterior', 0.5, 0.43)).toBe('LOWER-BACK');
    expect(regionAt('Anterior', 0.1, 0.3)).toBe('UPPER-ARM-R');
    expect(regionAt('Anterior', 0.5, 0.05)).toBe('HEAD');
    expect(regionAt('LateralLeft', 0.5, 0.74)).toBe('KNEE-L');
  });

  it('reads an NPRS number as the nearest level on the VAS line', () => {
    expect([0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10].map((n) => painLevel(n).key)).toEqual([
      'nil', 'veryMild', 'veryMild', 'mild', 'mild', 'moderate', 'severe', 'severe', 'verySevere', 'verySevere', 'intolerable',
    ]);
  });

  it('takes the worst pain over every site and time of day', () => {
    expect(worstPain({ sites: [] })).toBeNull();
    expect(
      worstPain({
        sites: [
          { view: 'Anterior', x: 0.4, y: 0.7, size: 0.03, regionCode: 'KNEE-R', morningNprs: 4, activityNprs: 7, nightNprs: null },
          { view: 'Posterior', x: 0.5, y: 0.4, size: 0.03, regionCode: 'LOWER-BACK', nightNprs: 5 },
        ],
      }),
    ).toBe(7);
  });

  it('suggests the special tests for the region that hurts', () => {
    expect(testGroupFor('KNEE-R')).toBe('KNEE');
    expect(testGroupFor('POPLITEAL-L')).toBe('KNEE');
    expect(testGroupFor('LOWER-BACK')).toBe('SPINE');
    expect(testGroupFor('HEAD')).toBeNull();
  });
});
