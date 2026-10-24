import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AppointmentService } from '../../appointments/appointment.service';
import { CarePlan } from '../../care-plans/care-plan.models';
import { CarePlanService } from '../../care-plans/care-plan.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { FollowUp, FollowUpService } from '../../follow-ups/follow-up.service';
import { OutcomeInstrument, OutcomeMeasure } from '../../outcome-measures/outcome-measure.models';
import { OutcomeMeasureService } from '../../outcome-measures/outcome-measure.service';
import { OutcomeRecordRequests } from '../../outcome-measures/outcome-record-request.service';
import { buttons, page, press, renderChartTab, type } from '../../testing/chart-test-harness';
import { CarePlansTabComponent } from './care-plans-tab.component';
import { EncountersTabComponent } from './encounters-tab.component';
import { FollowUpsTabComponent } from './follow-ups-tab.component';

/**
 * Outcome measures are part of the treatment record, not a side tab: a follow-up says which measures to take
 * at it and shows which were taken, a care plan carries a measured goal and the patient's progress towards it,
 * and each visit lists the measures taken in it. These specs pin those links on the screens a therapist uses.
 */

const instrument = (code: string, shortName: string, max: number, higherIsBetter = true): OutcomeInstrument => ({
  code,
  version: 1,
  nameEn: shortName,
  nameAr: shortName,
  shortName,
  kind: higherIsBetter ? 'Scored' : 'Timed',
  min: 0,
  max,
  higherIsBetter,
  requiresLicence: false,
  instructionsEn: '',
  instructionsAr: '',
  sections: [],
  subscores: [],
  bands: [{ code: 'LOW-FALL-RISK', from: 41, below: null, rangeLabel: '41–56', labelEn: 'Low fall risk', labelAr: 'خطر منخفض', tone: 'Good' }],
  timed: null,
  context: null,
  notice: null,
});

const berg = instrument('BERG', 'Berg', 56);
const tug = instrument('TUG', 'TUG', 600, false);
const outcomeService = (measures: OutcomeMeasure[] = []) => ({
  instruments: () => of([{ definition: berg, isActive: true }, { definition: tug, isActive: true }]),
  forPatient: () => of(measures),
});
const allOutcomes = ['emr:outcome-measures:read', 'emr:outcome-measures:write'];

describe('follow-ups ask for outcome measures', () => {
  const followUp = {
    id: 'fu-1',
    patientId: 'p1',
    encounterId: null,
    specialtyItemId: null,
    specialty: 'Physiotherapy',
    recommendedDate: '2099-11-20',
    responsibleProviderId: null,
    reason: null,
    instructions: null,
    appointmentReference: null,
    status: 'Planned',
    completedAt: null,
    appointmentId: null,
    appointmentStartAt: null,
    appointmentDepartment: null,
    appointmentStatus: null,
    requiredOutcomeInstruments: ['BERG', 'TUG'],
    recordedOutcomeInstruments: ['BERG'],
  } as FollowUp;

  async function render() {
    const followUps = { listForPatient: jest.fn(() => of([followUp])), create: jest.fn(() => of({ id: 'fu-2' })), setOutcomeMeasures: jest.fn(() => of(undefined)) };
    const tab = await renderChartTab(FollowUpsTabComponent, {
      inputs: { patientId: 'p1' },
      permissions: ['emr:follow-ups:read', 'emr:follow-ups:write', ...allOutcomes],
      providers: [
        provideRouter([]),
        { provide: FollowUpService, useValue: followUps },
        { provide: AppointmentService, useValue: { listForPatient: () => of([]) } },
        { provide: OutcomeMeasureService, useValue: outcomeService() },
      ],
    });
    return { tab, followUps };
  }

  it('shows which requested measures were taken, and opens the outcome form for a pending one', async () => {
    const { tab } = await render();
    const opened: string[] = [];
    tab.fixture.componentInstance.openTab.subscribe((key) => opened.push(key));

    const taken = tab.element.querySelector('[data-measure="BERG"]');
    const pending = tab.element.querySelector('[data-measure="TUG"]');
    expect(taken?.classList).toContain('follow-ups-tab__measure--done');
    expect(pending?.classList).not.toContain('follow-ups-tab__measure--done');

    pending?.querySelector<HTMLButtonElement>('button')?.click();

    expect(opened).toEqual(['outcomeMeasures']);
    expect(TestBed.inject(OutcomeRecordRequests).take()).toEqual({ instrumentCode: 'TUG', timepoint: 'FollowUp', followUpId: 'fu-1' });
  });

  it('plans a follow-up with the measures to take at it', async () => {
    const { tab, followUps } = await render();

    press(tab.element, 'Plan follow-up');
    await tab.settle();
    type(tab.element, 'gl-input[formControlName="specialty"] input', 'Physiotherapy');
    type(tab.element, 'input[formControlName="recommendedDate"]', '2099-12-01');
    tab.element.querySelector<HTMLButtonElement>('form [data-instrument="BERG"]')?.click();
    await tab.settle();
    press(tab.element, 'Plan Follow-Up');
    await tab.settle();

    expect(followUps.create).toHaveBeenCalledWith(expect.objectContaining({ requiredOutcomeInstruments: ['BERG'] }));
  });
});

describe('care plans carry a measured goal', () => {
  const plan = (overrides: Partial<CarePlan>): CarePlan => ({
    id: 'cp-1',
    patientId: 'p1',
    encounterId: null,
    problemDescription: 'Falls',
    goal: 'Walk safely at home',
    target: null,
    intervention: 'Balance training',
    responsiblePersonId: null,
    responsibleTeam: null,
    responsibleTeamItemId: null,
    responsibleTeamName: null,
    plannedDate: null,
    reviewDate: null,
    progress: null,
    outcome: null,
    status: 'Active',
    createdByUserId: 'u1',
    outcomeTarget: null,
    ...overrides,
  });

  async function render(plans: CarePlan[]) {
    const carePlans = { listForPatient: jest.fn(() => page(plans)), setOutcomeTarget: jest.fn(() => of(undefined)), create: jest.fn(() => of({ id: 'new' })) };
    const tab = await renderChartTab(CarePlansTabComponent, {
      inputs: { patientId: 'p1' },
      permissions: ['emr:care-plans:read', 'emr:care-plans:write', ...allOutcomes],
      providers: [
        { provide: CarePlanService, useValue: carePlans },
        { provide: OutcomeMeasureService, useValue: outcomeService() },
      ],
    });
    return { tab, carePlans };
  }

  it('shows the goal, where the patient started, where they are, and whether it is reached', async () => {
    const { tab } = await render([
      plan({
        outcomeTarget: {
          instrumentCode: 'BERG', shortName: 'Berg', targetScore: 45, targetDate: '2026-11-30', higherIsBetter: true,
          baselineScore: 14, baselineAt: '2026-10-02T08:00:00Z', latestScore: 30, latestAt: '2026-10-20T08:00:00Z', reached: false,
        },
      }),
    ]);

    const goal = tab.element.querySelector('[data-goal="BERG"]') as HTMLElement;
    const text = (goal.textContent ?? '').replace(/[⁦⁩]/g, '');
    expect(text).toContain('Berg ≥ 45 by 2026-11-30');
    expect(text).toContain('Started at 14');
    expect(text).toContain('latest 30');
    expect(goal.querySelector('.care-plan-goal__reached')).toBeNull();
    // Half-way from 14 to 45 is 50 %: (30 - 14) / (45 - 14).
    expect(goal.querySelector<HTMLElement>('.care-plan-goal__fill')?.style.width).toBe(`${((30 - 14) / 31) * 100}%`);
  });

  it('marks a reached goal and offers to record the next score', async () => {
    const { tab } = await render([
      plan({
        outcomeTarget: {
          instrumentCode: 'TUG', shortName: 'TUG', targetScore: 12, targetDate: null, higherIsBetter: false,
          baselineScore: 22.5, baselineAt: '2026-10-02T08:00:00Z', latestScore: 11.4, latestAt: '2026-10-20T08:00:00Z', reached: true,
        },
      }),
    ]);
    const opened: string[] = [];
    tab.fixture.componentInstance.openTab.subscribe((key) => opened.push(key));

    const goal = tab.element.querySelector('[data-goal="TUG"]') as HTMLElement;
    expect((goal.textContent ?? '').replace(/[⁦⁩]/g, '')).toContain('TUG ≤ 12');
    expect(goal.querySelector('.care-plan-goal__reached')?.textContent).toContain('Goal reached');

    press(goal, 'Record TUG');
    expect(opened).toEqual(['outcomeMeasures']);
    expect(TestBed.inject(OutcomeRecordRequests).take()).toEqual({ instrumentCode: 'TUG' });
  });

  it('sets a measured goal on an existing plan', async () => {
    const { tab, carePlans } = await render([plan({})]);

    press(tab.element, 'Set measured goal');
    await tab.settle();
    tab.fixture.componentInstance['goalInstrument'].set('BERG');
    await tab.settle();
    type(tab.element, 'input[data-goal-score]', '45');
    await tab.settle();
    buttons(tab.element, 'Save').at(-1)?.click();
    await tab.settle();

    expect(carePlans.setOutcomeTarget).toHaveBeenCalledWith('cp-1', 'BERG', 45, null);
  });
});

describe('visits list the outcome measures taken in them', () => {
  it('shows each measure on the visit it was taken in', async () => {
    const visit = { id: 'enc-1', status: 'InProgress', encounterType: 'Outpatient', startedAt: '2026-10-20T08:00:00Z', reason: 'Physiotherapy', facility: 'Main' } as Encounter;
    const measure = {
      id: 'm1', instrumentCode: 'BERG', encounterId: 'enc-1', total: 42, bandCode: 'LOW-FALL-RISK', enteredInErrorAt: null,
    } as OutcomeMeasure;

    const tab = await renderChartTab(EncountersTabComponent, {
      inputs: { patientId: 'p1' },
      permissions: ['emr:encounters:read', ...allOutcomes],
      providers: [
        { provide: EncounterService, useValue: { listForPatient: () => page([visit]) } },
        { provide: OutcomeMeasureService, useValue: outcomeService([measure]) },
      ],
    });

    const chip = tab.element.querySelector('.encounters-tab__measure');
    expect(chip?.textContent?.replace(/[⁦⁩]/g, '')).toContain('Berg 42 / 56');
    expect(chip?.getAttribute('title')).toBe('Low fall risk');
  });
});
