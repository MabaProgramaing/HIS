import { CHART_GROUPS, ChartTab } from './chart-navigation';
import { ALWAYS_RELEVANT_TABS, clinicalAreaProfileFor } from './clinical-area-profile';

describe('clinicalAreaProfileFor', () => {
  const everyTab = new Set<ChartTab>(CHART_GROUPS.flatMap((group) => group.tabs.map((tab) => tab.key)));

  const DEPARTMENT_CODES = [
    'ORTHO', 'CARDIO', 'PEDS', 'OBGYN', 'EM', 'ICU', 'NEURO', 'DERMA', 'PSYCH', 'OPHTHA',
    'ENT', 'URO', 'NEPHRO', 'ONCO', 'RADIO', 'PHYSIO', 'ENDO', 'DENTAL', 'OUTPATIENT',
  ];

  const profileFor = (code: string) => {
    const profile = clinicalAreaProfileFor(code);

    if (profile === null) {
      throw new Error(`No clinical area profile for '${code}'.`);
    }

    return profile;
  };

  it('falls back to the whole chart when the department is unknown', () => {
    // No encounter, no department on it, or a department nobody has profiled yet. Showing less
    // than the full record because we could not identify the area is the one failure with a
    // clinical cost, so all three must return null.
    expect(clinicalAreaProfileFor(null)).toBeNull();
    expect(clinicalAreaProfileFor(undefined)).toBeNull();
    expect(clinicalAreaProfileFor('')).toBeNull();
    expect(clinicalAreaProfileFor('NOT_A_DEPARTMENT')).toBeNull();
  });

  it('matches the department code regardless of case or padding', () => {
    expect(clinicalAreaProfileFor('  physio ')?.code).toBe('PHYSIO');
  });

  it('keeps the safety floor in every profile', () => {
    // Allergies and alerts are not something a department gets to opt out of.
    for (const code of DEPARTMENT_CODES) {
      for (const tab of ALWAYS_RELEVANT_TABS) {
        expect(profileFor(code).tabs.has(tab)).toBe(true);
      }
    }
  });

  it('narrows the chart for a focused department', () => {
    const physio = clinicalAreaProfileFor('PHYSIO');

    expect(physio?.tabs.has('carePlans')).toBe(true);
    expect(physio?.tabs.has('anatomicalMap')).toBe(true);

    // The things a physiotherapist has no part in.
    expect(physio?.tabs.has('mar')).toBe(false);
    expect(physio?.tabs.has('surgery')).toBe(false);
    expect(physio?.tabs.has('pathology')).toBe(false);
    expect(physio?.tabs.has('triage')).toBe(false);
  });

  it('gives each department less than the whole chart but more than the floor', () => {
    // A profile equal to the full chart would mean the filter does nothing; one barely above the
    // floor means the department cannot do its work without switching to the full view.
    for (const code of DEPARTMENT_CODES) {
      const { tabs } = profileFor(code);

      expect(tabs.size).toBeGreaterThan(ALWAYS_RELEVANT_TABS.length);
      expect(tabs.size).toBeLessThan(everyTab.size);
    }
  });

  it('only references tabs the chart actually has', () => {
    // A typo in a profile would silently do nothing, so it is caught here rather than in a chart
    // that quietly shows one tab fewer than intended.
    for (const code of DEPARTMENT_CODES) {
      for (const tab of profileFor(code).tabs) {
        expect(everyTab.has(tab)).toBe(true);
      }
    }
  });
});
