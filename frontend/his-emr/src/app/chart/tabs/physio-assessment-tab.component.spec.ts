import { of } from 'rxjs';
import { AllergyService } from '../../allergies/allergy.service';
import { CarePlanService } from '../../care-plans/care-plan.service';
import { ClinicalReferenceService } from '../../clinical-reference/clinical-reference.service';
import { MedicationOrderService } from '../../medication-orders/medication-order.service';
import { OutcomeMeasureService } from '../../outcome-measures/outcome-measure.service';
import { PhysioAssessment, PhysioContent, PhysioReference } from '../../physio-assessments/physio-assessment.models';
import { PhysioAssessmentService } from '../../physio-assessments/physio-assessment.service';
import { ChartTab, buttons, catalogItem, page, press, renderChartTab } from '../../testing/chart-test-harness';
import { VitalSignsService } from '../../vital-signs/vital-signs.service';
import { PhysioAssessmentTabComponent } from './physio-assessment-tab.component';

/**
 * The physiotherapy assessment on the chart: started, written step by step and saved as the therapist goes,
 * pain placed on the body chart and scored by time of day, signed once, and read against the assessment before
 * it on a reassessment.
 */

const reference: PhysioReference = {
  romMovements: [{ code: 'KNEE-FLEX', nameEn: 'Knee flexion', nameAr: 'ثني الركبة', normalDegrees: 135, bilateral: true }],
  mmtMuscles: [{ code: 'KNEE-EXT', nameEn: 'Knee extensors', nameAr: 'باسطات الركبة', bilateral: true }],
  reflexes: [{ code: 'PATELLAR', nameEn: 'Patellar', nameAr: 'الرضفي', kind: 'DeepTendon' }],
  bodyRegions: [
    { code: 'KNEE-R', nameEn: 'Right knee', nameAr: 'الركبة — يمين' },
    { code: 'KNEE-L', nameEn: 'Left knee', nameAr: 'الركبة — يسار' },
  ],
};

const kneeSite = { view: 'Anterior', x: 0.39, y: 0.73, size: 0.035, regionCode: 'KNEE-R', morningNprs: 6, activityNprs: 7, nightNprs: 3 } as const;

const knee: PhysioContent = {
  subjective: { chiefComplaint: 'Right knee pain on stairs', onset: { value: 3, unit: 'Months' }, condition: 'Stationary' },
  pain: { sites: [kneeSite] },
  objective: { rom: [{ movementCode: 'KNEE-FLEX', side: 'Right', active: 105, passive: 115, endFeel: null }] },
};

const assessment = (overrides: Partial<PhysioAssessment>): PhysioAssessment => ({
  id: 'a1',
  patientId: 'p1',
  encounterId: 'e1',
  kind: 'Initial',
  status: 'Draft',
  previousAssessmentId: null,
  content: {},
  assessedAt: '2026-10-15T08:00:00Z',
  assessedBy: 'u1',
  assessedByName: 'Lina Saad',
  finalizedAt: null,
  enteredInErrorAt: null,
  enteredInErrorReason: null,
  ...overrides,
});

describe('PhysioAssessmentTabComponent', () => {
  let service: Record<'reference' | 'catalogItems' | 'forPatient' | 'start' | 'save' | 'finalize' | 'discard' | 'markEnteredInError', jest.Mock>;
  let tab: ChartTab<PhysioAssessmentTabComponent>;

  async function render(assessments: PhysioAssessment[], permissions = ['emr:physio-assessments:read', 'emr:physio-assessments:write']) {
    let list = assessments;
    service = {
      reference: jest.fn(() => of(reference)),
      catalogItems: jest.fn(() =>
        of({
          'pain-character': [], 'pain-aggravating-factor': [], 'pain-easing-factor': [], 'pain-associated-symptom': [],
          'posture-finding': [], 'skin-finding': [], 'physio-intervention': [], 'home-exercise': [], occupation: [],
          'special-test': [
            { id: 't1', code: 'KNEE-LACHMAN', nameEn: 'Lachman', nameAr: null, label: 'Lachman' },
            { id: 't2', code: 'SHOULDER-NEER', nameEn: 'Neer', nameAr: null, label: 'Neer' },
          ],
        }),
      ),
      forPatient: jest.fn(() => of(list)),
      start: jest.fn(() => {
        list = [assessment({ id: 'new', content: { subjective: { chiefComplaint: 'Knee pain' } } }), ...list];
        return of('new');
      }),
      save: jest.fn(() => of(undefined)),
      finalize: jest.fn(() => of(undefined)),
      discard: jest.fn(() => of(undefined)),
      markEnteredInError: jest.fn(() => of(undefined)),
    };

    tab = await renderChartTab(PhysioAssessmentTabComponent, {
      inputs: { patientId: 'p1' },
      permissions,
      providers: [
        { provide: PhysioAssessmentService, useValue: service },
        { provide: ClinicalReferenceService, useValue: { lookup: () => of([catalogItem('X', 'x')]) } },
        { provide: VitalSignsService, useValue: { getLatestForPatient: () => of(null) } },
        { provide: AllergyService, useValue: { listForPatient: () => of([]) } },
        { provide: MedicationOrderService, useValue: { listForPatient: () => page([]) } },
        { provide: OutcomeMeasureService, useValue: { instruments: () => of([]), forPatient: () => of([]) } },
        { provide: CarePlanService, useValue: { create: jest.fn(() => of({ id: 'cp1' })) } },
      ],
    });
  }

  const step = (name: string) =>
    Array.from(tab.element.querySelectorAll<HTMLButtonElement>('.pa-step')).find((b) => b.textContent?.includes(name))?.click();

  it('starts the initial assessment from the visit and opens it', async () => {
    await render([]);
    expect(tab.element.textContent).toContain('No physiotherapy assessment yet');

    press(tab.element, 'Start assessment');
    await tab.settle();

    expect(service.start).toHaveBeenCalledWith('p1');
    expect(tab.element.querySelector<HTMLTextAreaElement>('[data-field="chiefComplaint"]')?.value).toBe('Knee pain');
  });

  it('places pain on the body chart, names its region, reads its score, and saves it', async () => {
    await render([assessment({ content: { subjective: { chiefComplaint: 'Knee pain' } } })]);
    step('Pain');
    await tab.settle();

    const front = tab.element.querySelector('svg[data-view="Anterior"]') as SVGSVGElement;
    front.getBoundingClientRect = () => ({ left: 0, top: 0, width: 180, height: 399, right: 180, bottom: 399, x: 0, y: 0, toJSON: () => ({}) });
    front.dispatchEvent(new MouseEvent('click', { clientX: 70, clientY: 291, bubbles: true }));
    await tab.settle();

    expect(tab.element.querySelector('[data-site="1"]')?.textContent).toContain('Pain 1 — Right knee');

    tab.element.querySelector<HTMLButtonElement>('[data-site="1"] .pa-time:nth-of-type(2) [data-value="7"]')?.click();
    await tab.settle();
    expect(tab.element.querySelector('[data-worst]')?.textContent).toContain('7/10 · Severe');

    await new Promise((resolve) => setTimeout(resolve, 1300));
    expect(service.save).toHaveBeenLastCalledWith(
      'a1',
      expect.objectContaining({
        pain: expect.objectContaining({ sites: [expect.objectContaining({ view: 'Anterior', regionCode: 'KNEE-R', activityNprs: 7 })] }),
      }),
    );
  });

  it('suggests the special tests for where it hurts', async () => {
    await render([assessment({ content: knee })]);
    step('Objective examination');
    await tab.settle();

    const suggested = Array.from(tab.element.querySelectorAll('.pa-chip[data-code]')).map((chip) => chip.getAttribute('data-code'));
    expect(suggested).toContain('KNEE-LACHMAN');
    expect(suggested).not.toContain('SHOULDER-NEER');
  });

  it('signs the draft after saving its last change', async () => {
    await render([assessment({ content: knee })]);

    press(tab.element, 'Sign assessment');
    await tab.settle();

    expect(service.save).toHaveBeenCalledWith('a1', knee);
    expect(service.finalize).toHaveBeenCalledWith('a1');
    expect(tab.toast.success).toHaveBeenCalledWith('Assessment signed.');
  });

  it('reads a reassessment against the assessment it started from, and keeps a signed one read-only', async () => {
    const better: PhysioContent = {
      ...knee,
      pain: { sites: [{ ...kneeSite, activityNprs: 4 }] },
      objective: { rom: [{ movementCode: 'KNEE-FLEX', side: 'Right', active: 120, passive: 125, endFeel: null }] },
    };
    await render([
      assessment({ id: 're', kind: 'Reassessment', previousAssessmentId: 'a1', content: better, assessedAt: '2026-10-22T08:00:00Z' }),
      assessment({ id: 'a1', status: 'Final', content: knee }),
    ]);

    expect(tab.element.textContent).toContain('Reassessment starting from the assessment of');
    step('Pain');
    await tab.settle();
    expect(tab.element.querySelector('[data-site="1"]')?.textContent).toContain('was 7');

    step('Objective examination');
    await tab.settle();
    expect(tab.element.querySelector('[data-rom="KNEE-FLEX-Right"]')?.textContent).toContain('was 105');

    tab.element.querySelector<HTMLButtonElement>('[data-assessment="a1"]')?.click();
    await tab.settle();
    expect(tab.element.querySelector<HTMLFieldSetElement>('.pa-fieldset')?.disabled).toBe(true);
    expect(buttons(tab.element, 'Sign assessment')).toHaveLength(0);
    expect(buttons(tab.element, 'Mark entered in error')).toHaveLength(1);
  });
});
