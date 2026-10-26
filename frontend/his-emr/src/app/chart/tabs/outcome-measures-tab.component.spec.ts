import { of } from 'rxjs';
import { OutcomeInstrument, OutcomeMeasure, compare, previewScore } from '../../outcome-measures/outcome-measure.models';
import { OutcomeMeasureService } from '../../outcome-measures/outcome-measure.service';
import { OutcomeRecordRequests } from '../../outcome-measures/outcome-record-request.service';
import { EncounterService } from '../../encounters/encounter.service';
import { Encounter } from '../../encounters/encounter.models';
import { TestBed } from '@angular/core/testing';
import { ChartTab, buttons, catalogItem, page, pick, press, renderChartTab, type } from '../../testing/chart-test-harness';
import { OutcomeMeasuresTabComponent } from './outcome-measures-tab.component';

const levels = [0, 1, 2].map((value) => ({ value, labelEn: `${value} — level ${value}`, labelAr: `${value} — مستوى ${value}` }));

/** A two-item scored instrument shaped like the real ones (one item with a mode, bands, a subtotal). */
const balance: OutcomeInstrument = {
  code: 'BAL',
  version: 1,
  nameEn: 'Balance test',
  nameAr: 'اختبار التوازن',
  shortName: 'BAL',
  kind: 'Scored',
  min: 0,
  max: 4,
  higherIsBetter: true,
  requiresLicence: false,
  instructionsEn: 'Score both items.',
  instructionsAr: 'قيّم البندين.',
  sections: [
    {
      code: 'S',
      nameEn: 'Section',
      nameAr: 'قسم',
      items: [
        { code: 'STAND', nameEn: 'Standing', nameAr: 'الوقوف', options: levels, modes: null, hintEn: null, hintAr: null },
        {
          code: 'WALK',
          nameEn: 'Walking',
          nameAr: 'المشي',
          options: levels,
          modes: [
            { code: 'W', labelEn: 'Walk', labelAr: 'مشي' },
            { code: 'C', labelEn: 'Wheelchair', labelAr: 'كرسي' },
          ],
          hintEn: null,
          hintAr: null,
        },
      ],
    },
  ],
  subscores: [{ code: 'MOTOR', nameEn: 'Motor', nameAr: 'حركي', itemCodes: ['STAND', 'WALK'] }],
  bands: [
    { code: 'LOW', from: 0, below: 3, rangeLabel: '0–2', labelEn: 'High risk', labelAr: 'خطر مرتفع', tone: 'Danger' },
    { code: 'HIGH', from: 3, below: null, rangeLabel: '3–4', labelEn: 'Low risk', labelAr: 'خطر منخفض', tone: 'Good' },
  ],
  timed: null,
  context: null,
  notice: null,
};

const tug: OutcomeInstrument = {
  ...balance,
  code: 'TUG',
  shortName: 'TUG',
  nameEn: 'Timed Up and Go',
  kind: 'Timed',
  max: 600,
  higherIsBetter: false,
  sections: [{ code: 'T', nameEn: 'Trials', nameAr: 'المحاولات', items: ['T1', 'T2', 'T3'].map((code) => ({ ...balance.sections[0].items[0], code, options: [] })) }],
  subscores: [],
  bands: [
    { code: 'NORMAL', from: 0, below: 12, rangeLabel: '< 12 s', labelEn: 'Normal', labelAr: 'طبيعي', tone: 'Good' },
    { code: 'FALL-RISK', from: 12, below: null, rangeLabel: '≥ 12 s', labelEn: 'Fall risk', labelAr: 'خطر سقوط', tone: 'Danger' },
  ],
  timed: { trials: 3, maxSeconds: 600 },
  context: { labelEn: 'Walking aid', labelAr: 'أداة المشي', options: [{ code: 'NONE', labelEn: 'None', labelAr: 'بدون' }] },
};

const fim: OutcomeInstrument = { ...balance, code: 'FIM', shortName: 'FIM', nameEn: 'FIM', requiresLicence: true };

function measure(overrides: Partial<OutcomeMeasure>): OutcomeMeasure {
  return {
    id: 'm1',
    patientId: 'p1',
    encounterId: null,
    admissionId: 'adm-1',
    instrumentCode: 'BAL',
    instrumentVersion: 1,
    timepoint: 'Admission',
    total: 1,
    subscores: { MOTOR: 1 },
    bandCode: 'LOW',
    contextCode: null,
    notes: null,
    assessedAt: '2026-10-01T08:00:00Z',
    assessedBy: 'u1',
    assessedByName: 'Sami Nassar',
    responses: [
      { itemCode: 'STAND', value: 1, mode: null },
      { itemCode: 'WALK', value: 0, mode: 'C' },
    ],
    enteredInErrorAt: null,
    enteredInErrorReason: null,
    followUpId: null,
    ...overrides,
  };
}

describe('outcome measure scoring (client preview and comparison)', () => {
  it('sums a complete scored form, with subtotals and band, and needs the item modes', () => {
    expect(previewScore(balance, { STAND: 2, WALK: 2 }, {}, null).complete).toBe(false);

    const preview = previewScore(balance, { STAND: 2, WALK: 1 }, { WALK: 'W' }, null);
    expect(preview).toMatchObject({ complete: true, answered: 2, total: 3, subscores: { MOTOR: 3 } });
    expect(preview.band?.code).toBe('HIGH');
  });

  it('averages the timed trials entered, to a tenth of a second, and needs the aid', () => {
    expect(previewScore(tug, { T1: 10.2, T2: 11, T3: 11.9 }, {}, null).complete).toBe(false);

    const preview = previewScore(tug, { T1: 10.2, T2: 11, T3: 11.9 }, {}, 'NONE');
    expect(preview.total).toBe(11);
    expect(preview.band?.code).toBe('NORMAL');
  });

  it('compares admission with discharge of the latest episode, ignoring withdrawn scores', () => {
    const measures = [
      measure({ id: 'a', timepoint: 'Admission', total: 1, assessedAt: '2026-10-01T08:00:00Z' }),
      measure({ id: 'i', timepoint: 'Interim', total: 2, assessedAt: '2026-10-08T08:00:00Z' }),
      measure({ id: 'x', timepoint: 'Discharge', total: 0, assessedAt: '2026-10-14T08:00:00Z', enteredInErrorAt: '2026-10-14T09:00:00Z' }),
      measure({ id: 'd', timepoint: 'Discharge', total: 4, assessedAt: '2026-10-15T08:00:00Z' }),
    ];

    const comparison = compare(balance, measures);
    expect(comparison?.baseline.id).toBe('a');
    expect(comparison?.latest.id).toBe('d');
    expect(comparison).toMatchObject({ change: 3, improved: true });
  });

  it('reads a faster timed test as an improvement', () => {
    const comparison = compare(tug, [
      measure({ id: 'a', instrumentCode: 'TUG', timepoint: 'Admission', total: 18 }),
      measure({ id: 'd', instrumentCode: 'TUG', timepoint: 'Discharge', total: 11, assessedAt: '2026-10-15T08:00:00Z' }),
    ]);
    expect(comparison).toMatchObject({ change: -7, improved: true });
  });
});

describe('OutcomeMeasuresTabComponent', () => {
  let service: Record<'instruments' | 'forPatient' | 'record' | 'markEnteredInError' | 'setActive', jest.Mock>;
  let tab: ChartTab<OutcomeMeasuresTabComponent>;

  const openVisit = { id: 'enc-open', status: 'InProgress', startedAt: '2026-10-20T08:00:00Z', reason: 'Physiotherapy' } as Encounter;

  async function render(
    measures: OutcomeMeasure[] = [],
    permissions = ['emr:outcome-measures:read', 'emr:outcome-measures:write'],
    before?: () => void,
  ) {
    service = {
      instruments: jest.fn(() =>
        of([
          { definition: fim, isActive: false },
          { definition: balance, isActive: true },
          { definition: tug, isActive: true },
        ]),
      ),
      forPatient: jest.fn(() => of(measures)),
      record: jest.fn(() => of('new-id')),
      markEnteredInError: jest.fn(() => of(undefined)),
      setActive: jest.fn(() => of(undefined)),
    };

    tab = await renderChartTab(OutcomeMeasuresTabComponent, {
      inputs: { patientId: 'p1' },
      permissions,
      providers: [
        { provide: OutcomeMeasureService, useValue: service },
        { provide: EncounterService, useValue: { listForPatient: () => page([openVisit]) } },
      ],
      before,
    });
  }

  function card(code: string): HTMLElement {
    const cards = Array.from(tab.element.querySelectorAll<HTMLElement>('.om-card'));
    const found = cards.find((element) => element.querySelector('.om-card__head strong')?.textContent?.trim() === code);
    if (!found) {
      throw new Error(`No card for ${code}`);
    }
    return found;
  }

  function option(item: string, value: number): HTMLButtonElement {
    return tab.element.querySelector<HTMLButtonElement>(`[data-item="${item}"] .om-option:nth-child(${value + 1})`) as HTMLButtonElement;
  }

  function save(): HTMLButtonElement {
    return buttons(tab.element, 'Save score')[0];
  }

  it('shows the latest score with its interpretation and the change since admission', async () => {
    await render([
      measure({ id: 'd', timepoint: 'Discharge', total: 4, bandCode: 'HIGH', assessedAt: '2026-10-15T08:00:00Z' }),
      measure({ id: 'a' }),
    ]);

    const balanceCard = card('BAL');
    expect(balanceCard.querySelector('.om-card__total')?.textContent).toContain('4 / 4');
    expect(balanceCard.querySelector('.om-band--good')?.textContent?.replace(/[\u2066\u2069]/g, '').replace(/\u00a0/g, ' ')).toContain('Low risk (3–4)');
    expect(balanceCard.querySelector('.om-card__change')?.textContent).toContain('+3');
  });

  it('keeps a licensed instrument that is switched off out of the chart until the hospital turns it on', async () => {
    await render();

    expect(tab.element.querySelectorAll('.om-card')).toHaveLength(2);
    expect(tab.element.textContent).not.toContain('FIM');
  });

  it('scores every item from its options, needs the mode, and posts the answers', async () => {
    await render();

    press(card('BAL'), 'Record');
    await tab.settle();
    expect(save().disabled).toBe(true);

    option('STAND', 2).click();
    option('WALK', 1).click();
    await tab.settle();
    expect(save().disabled).toBe(true);
    expect(tab.element.querySelector('.om__summary')?.textContent).toContain('1 of 2 scored');

    tab.element.querySelector<HTMLButtonElement>('[data-item="WALK"] .om-mode')?.click();
    await tab.settle();
    expect(tab.element.querySelector('.om__summary')?.textContent).toContain('3 / 4');
    expect(save().disabled).toBe(false);

    save().click();
    await tab.settle();

    expect(service.record).toHaveBeenCalledWith({
      patientId: 'p1',
      instrumentCode: 'BAL',
      timepoint: 'Admission',
      responses: [
        { itemCode: 'STAND', value: 2, mode: null },
        { itemCode: 'WALK', value: 1, mode: 'W' },
      ],
      contextCode: null,
      notes: null,
      // Filed under the open visit unless another is chosen.
      encounterId: 'enc-open',
      followUpId: null,
    });
    expect(tab.toast.success).toHaveBeenCalledWith('BAL saved.');
  });

  it('records a timed test as its trials with the walking aid', async () => {
    await render();

    press(card('TUG'), 'Record');
    await tab.settle();
    type(tab.element, 'input[data-item="T1"]', '14.2');
    type(tab.element, 'input[data-item="T2"]', '13.8');
    await tab.settle();
    expect(save().disabled).toBe(true);

    // The aid is a PrimeNG select rendered in an overlay; set the choice it binds to.
    tab.fixture.componentInstance['contextCode'].set('NONE');
    await tab.settle();
    expect(tab.element.querySelector('.om__summary')?.textContent).toContain('14 s');
    expect(tab.element.querySelector('.om__summary .om-band--danger')).not.toBeNull();

    save().click();
    await tab.settle();
    expect(service.record).toHaveBeenCalledWith(
      expect.objectContaining({
        instrumentCode: 'TUG',
        responses: [
          { itemCode: 'T1', value: 14.2, mode: null },
          { itemCode: 'T2', value: 13.8, mode: null },
        ],
        contextCode: 'NONE',
      }),
    );
  });

  it('withdraws a wrong score only with a coded reason', async () => {
    await render([measure({ id: 'a' })]);

    press(card('BAL'), 'History');
    await tab.settle();
    press(tab.element, 'Mark entered in error');
    await tab.settle();

    const confirm = buttons(tab.element, 'Mark entered in error').at(-1) as HTMLButtonElement;
    expect(confirm.disabled).toBe(true);

    pick(tab.fixture, { kind: 'catalog', catalog: 'reason-entered-in-error' }, catalogItem('WRONG-PATIENT', 'Wrong patient', 'r1'));
    await tab.settle();
    confirm.click();
    await tab.settle();

    expect(service.markEnteredInError).toHaveBeenCalledWith('a', 'r1');
  });

  it('shows scores without recording actions to a reader', async () => {
    await render([measure({ id: 'a' })], ['emr:outcome-measures:read']);

    expect(buttons(tab.element, 'Record')).toHaveLength(0);
    expect(card('BAL').querySelector('.om-card__total')?.textContent).toContain('1 / 4');
  });

  it('opens the form a follow-up asked for, taken at that follow-up', async () => {
    await render([], undefined, () =>
      TestBed.inject(OutcomeRecordRequests).request({ instrumentCode: 'BAL', timepoint: 'FollowUp', followUpId: 'fu-1' }),
    );

    expect(tab.element.textContent).toContain('Taken at the follow-up that asked for it');
    option('STAND', 2).click();
    option('WALK', 2).click();
    tab.element.querySelector<HTMLButtonElement>('[data-item="WALK"] .om-mode')?.click();
    await tab.settle();
    save().click();
    await tab.settle();

    expect(service.record).toHaveBeenCalledWith(expect.objectContaining({ instrumentCode: 'BAL', timepoint: 'FollowUp', followUpId: 'fu-1' }));
  });
});

/** Shaped like the Modified Ashworth Scale: one grade per muscle group and side, 1+ stored as 1.5, no total. */
const grades = [
  { value: 0, labelEn: '0 — No increase in muscle tone', labelAr: '0 — لا زيادة في التوتر العضلي' },
  { value: 1, labelEn: '1 — Slight increase in tone', labelAr: '1 — زيادة طفيفة' },
  { value: 1.5, labelEn: '1+ — Catch then minimal resistance', labelAr: '1+ — التقاط ثم مقاومة بسيطة', display: '1+' },
  { value: 2, labelEn: '2 — More marked increase', labelAr: '2 — زيادة أوضح' },
];
const muscle = (code: string, nameEn: string) => ({ code, nameEn, nameAr: nameEn, options: grades, modes: null, hintEn: null, hintAr: null });
const ashworth: OutcomeInstrument = {
  ...balance,
  code: 'MAS',
  shortName: 'MAS',
  nameEn: 'Modified Ashworth Scale',
  kind: 'Profile',
  max: 4,
  higherIsBetter: false,
  sections: [
    { code: 'ELBOW-FLEX', nameEn: 'Elbow flexors', nameAr: 'ثنيات المرفق', items: [muscle('ELBOW-FLEX-R', 'Elbow flexors — right'), muscle('ELBOW-FLEX-L', 'Elbow flexors — left')] },
    { code: 'ANKLE-PF', nameEn: 'Ankle plantar flexors', nameAr: 'الثنيات الأخمصية', items: [muscle('ANKLE-PF-R', 'Ankle plantar flexors — right')] },
  ],
  subscores: [],
  bands: [],
};

describe('a profile instrument (Modified Ashworth)', () => {
  let service: Record<'instruments' | 'forPatient' | 'record', jest.Mock>;
  let tab: ChartTab<OutcomeMeasuresTabComponent>;

  const graded = (id: string, assessedAt: string, responses: { itemCode: string; value: number }[]) =>
    measure({ id, instrumentCode: 'MAS', total: null, bandCode: null, subscores: {}, assessedAt, responses: responses.map((r) => ({ ...r, mode: null })) });

  async function render(measures: OutcomeMeasure[] = []) {
    service = {
      instruments: jest.fn(() => of([{ definition: ashworth, isActive: true }])),
      forPatient: jest.fn(() => of(measures)),
      record: jest.fn(() => of('new-id')),
    };
    tab = await renderChartTab(OutcomeMeasuresTabComponent, {
      inputs: { patientId: 'p1' },
      permissions: ['emr:outcome-measures:read', 'emr:outcome-measures:write'],
      providers: [
        { provide: OutcomeMeasureService, useValue: service },
        { provide: EncounterService, useValue: { listForPatient: () => page([]) } },
      ],
    });
  }

  const option = (item: string, index: number) =>
    tab.element.querySelector<HTMLButtonElement>(`[data-item="${item}"] .om-option:nth-child(${index + 1})`) as HTMLButtonElement;

  it('grades only the muscles examined, writes 1+ with its description beside it, and posts no total', async () => {
    await render();
    press(tab.element, 'Record');
    await tab.settle();

    const onePlus = option('ELBOW-FLEX-R', 2);
    expect(onePlus.querySelector('.om-option__value')?.textContent).toBe('1+');
    expect(onePlus.querySelector('.om-option__label')?.textContent).toBe('Catch then minimal resistance');

    const save = () => buttons(tab.element, 'Save score')[0];
    expect(save().disabled).toBe(true);

    onePlus.click();
    option('ANKLE-PF-R', 3).click();
    // Picking a grade again clears it: the left elbow was not examined after all.
    option('ELBOW-FLEX-L', 1).click();
    option('ELBOW-FLEX-L', 1).click();
    await tab.settle();

    expect(tab.element.querySelector('.om__summary')?.textContent).toContain('2 graded');
    expect(tab.element.querySelector('.om__summary-total')).toBeNull();
    save().click();
    await tab.settle();

    expect(service.record).toHaveBeenCalledWith(
      expect.objectContaining({
        instrumentCode: 'MAS',
        responses: [
          { itemCode: 'ELBOW-FLEX-R', value: 1.5, mode: null },
          { itemCode: 'ANKLE-PF-R', value: 2, mode: null },
        ],
      }),
    );
  });

  it('shows each muscle graded with its previous grade, lower being better', async () => {
    await render([
      graded('later', '2026-10-15T08:00:00Z', [{ itemCode: 'ELBOW-FLEX-R', value: 1.5 }, { itemCode: 'ANKLE-PF-R', value: 2 }]),
      graded('first', '2026-10-01T08:00:00Z', [{ itemCode: 'ELBOW-FLEX-R', value: 2 }]),
    ]);

    const elbow = tab.element.querySelector('[data-grade="ELBOW-FLEX-R"]') as HTMLElement;
    expect(elbow.querySelector('strong')?.textContent).toBe('1+');
    expect(elbow.querySelector('small')?.textContent?.replace(/[⁦⁩]/g, '')).toBe('(was 2)');
    expect(elbow.querySelector('small')?.classList).toContain('om__up');

    // Examined for the first time: nothing to compare with.
    expect(tab.element.querySelector('[data-grade="ANKLE-PF-R"] small')).toBeNull();
    expect(tab.element.querySelector('.om-card__total')).toBeNull();
  });
});
