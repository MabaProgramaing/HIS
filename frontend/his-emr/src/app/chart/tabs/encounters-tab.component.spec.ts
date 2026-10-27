import { of } from 'rxjs';
import { ClinicalLookupSource, ClinicalReferenceService } from '../../clinical-reference/clinical-reference.service';
import { EncounterService } from '../../encounters/encounter.service';
import { OutcomeMeasureService } from '../../outcome-measures/outcome-measure.service';
import { catalogItem, page, pick, press, renderChartTab } from '../../testing/chart-test-harness';
import { EncountersTabComponent } from './encounters-tab.component';

/** A visit opened from the chart is at the hospital's one facility, which is not asked for, and for physiotherapy by default. */
describe('EncountersTabComponent opening a visit', () => {
  const catalogs: Record<string, ReturnType<typeof catalogItem>[]> = {
    facility: [catalogItem('EMERGENCY', 'Emergency Building'), catalogItem('MAIN', 'Main Hospital')],
    department: [catalogItem('ORTHO', 'Orthopedics'), catalogItem('PHYSIO', 'Physiotherapy')],
    'visit-reason': [catalogItem('REHAB', 'Rehabilitation session')],
  };

  async function render(facilities = catalogs['facility']) {
    const open = jest.fn(() => of('enc-1'));
    const lookup = (source: ClinicalLookupSource) =>
      of(source.kind === 'catalog' ? (source.catalog === 'facility' ? facilities : catalogs[source.catalog] ?? []) : []);
    const tab = await renderChartTab(EncountersTabComponent, {
      inputs: { patientId: 'p1' },
      permissions: ['emr:encounters:read', 'emr:encounters:write'],
      providers: [
        { provide: ClinicalReferenceService, useValue: { lookup } },
        { provide: EncounterService, useValue: { listForPatient: () => page([]), open } },
        { provide: OutcomeMeasureService, useValue: { instruments: () => of([]), forPatient: () => of([]) } },
      ],
    });
    tab.fixture.componentInstance['formOpen'].set(true);
    await tab.settle();
    return { tab, open };
  }

  it('opens it at the main hospital and in physiotherapy without asking for either', async () => {
    const { tab, open } = await render();

    expect(tab.element.textContent).not.toContain('Facility');
    pick(tab.fixture, { catalog: 'visit-reason' }, catalogs['visit-reason'][0]);
    await tab.settle();
    press(tab.element, 'Open Encounter');
    await tab.settle();

    expect(open).toHaveBeenCalledWith(
      expect.objectContaining({ facility: 'Main Hospital', facilityItemId: 'id-MAIN', departmentItemId: 'id-PHYSIO', reason: 'Rehabilitation session' }),
    );
  });

  it('says so instead of silently refusing when no facility is set up', async () => {
    const { tab } = await render([]);
    expect(tab.element.textContent).toContain('No facility is set up');
  });
});
