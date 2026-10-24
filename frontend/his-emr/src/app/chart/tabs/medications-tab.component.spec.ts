import { of, throwError } from 'rxjs';
import { EncounterService } from '../../encounters/encounter.service';
import { Encounter } from '../../encounters/encounter.models';
import { MedicationOrder } from '../../medication-orders/medication-order.models';
import { MedicationOrderService, PrescribingPreflight } from '../../medication-orders/medication-order.service';
import { ChartTab, buttons, catalogItem, page, pick, press, renderChartTab, type } from '../../testing/chart-test-harness';
import { MedicationsTabComponent } from './medications-tab.component';

/**
 * Prescribing is the highest-risk write in the chart: the order goes to pharmacy and then to the MAR. These
 * specs pin what the screen promises -- a prescription is coded (drug, unit, frequency, indication travel as
 * ids, not text), cannot be filed half-written, warns about a duplicate and about preflight findings while it
 * is being written, and cannot be discontinued without a reason.
 */
describe('MedicationsTabComponent (prescribing)', () => {
  const patientId = 'patient-1';
  const openVisit = { id: 'enc-open', status: 'InProgress', startedAt: '2026-10-09T08:00:00Z', reason: 'Chest pain' } as Encounter;
  const amoxicillin = catalogItem('AMOX-500', 'Amoxicillin 500 mg capsule', 'drug-amox');
  const mg = catalogItem('MG', 'mg', 'unit-mg');
  const tds = catalogItem('TDS', 'Three times daily', 'freq-tds');
  const pneumonia = catalogItem('J18.9', 'Pneumonia, unspecified', 'dx-j18');

  const activeOrder = {
    id: 'med-1',
    patientId,
    encounterId: 'enc-old',
    medicationName: 'Amoxicillin 500 mg capsule',
    genericName: 'amoxicillin',
    dose: '500 mg',
    route: 'Oral',
    frequency: 'Three times daily',
    startDate: '2026-10-01',
    endDate: null,
    status: 'Active',
    source: 'Outpatient',
  } as MedicationOrder;

  const noFindings: PrescribingPreflight = { findings: [], formulary: null, shortage: null, alternatives: [], resolvesToPharmacyConcept: true };

  let medications: Record<keyof MedicationOrderService, jest.Mock>;
  let tab: ChartTab<MedicationsTabComponent>;

  async function render(options: { active?: MedicationOrder[]; permissions?: string[] } = {}) {
    const active = options.active ?? [];
    medications = {
      listForPatient: jest.fn(() => page(active)),
      pharmacyStatus: jest.fn(() => of([])),
      preflight: jest.fn(() => of(noFindings)),
      prescribe: jest.fn(() => of({ id: 'med-new' })),
      advanceStatus: jest.fn(() => of(undefined)),
      discontinue: jest.fn(() => of(undefined)),
    };

    tab = await renderChartTab(MedicationsTabComponent, {
      inputs: { patientId },
      permissions: options.permissions ?? ['emr:medications:write'],
      providers: [
        { provide: MedicationOrderService, useValue: medications },
        { provide: EncounterService, useValue: { listForPatient: () => page([openVisit]) } },
      ],
    });
  }

  async function openPrescribing() {
    press(tab.element, 'Prescribe');
    await tab.settle();
  }

  async function writeAmoxicillin() {
    pick(tab.fixture, { kind: 'medications' }, amoxicillin);
    type(tab.element, 'input[formControlName="doseValue"]', '500');
    pick(tab.fixture, { kind: 'catalog', catalog: 'dose-unit' }, mg);
    pick(tab.fixture, { kind: 'catalog', catalog: 'frequency' }, tds);
    await tab.settle();
  }

  /** The submit button inside the open form (the section header has its own "Prescribe" toggle). */
  function submitButton(): HTMLButtonElement {
    return tab.element.querySelector<HTMLButtonElement>('form gl-button button') as HTMLButtonElement;
  }

  afterEach(() => jest.useRealTimers());

  it('files a coded prescription against the open visit, sending ids rather than display text', async () => {
    await render();
    await openPrescribing();

    expect(submitButton().disabled).toBe(true);

    await writeAmoxicillin();
    pick(tab.fixture, { kind: 'diagnoses' }, pneumonia);
    await tab.settle();

    expect(submitButton().disabled).toBe(false);
    submitButton().click();
    await tab.settle();

    expect(medications.prescribe).toHaveBeenCalledTimes(1);
    expect(medications.prescribe).toHaveBeenCalledWith(
      expect.objectContaining({
        patientId,
        encounterId: 'enc-open',
        medicationDefinitionId: 'drug-amox',
        medicationName: null,
        doseValue: 500,
        doseUnitItemId: 'unit-mg',
        dose: '500 mg',
        frequencyItemId: 'freq-tds',
        frequency: 'Three times daily',
        indicationDiagnosisId: 'dx-j18',
        route: 'Oral',
      }),
    );
    expect(tab.toast.success).toHaveBeenCalledWith('Medication prescribed.');
    // The form closes and the list is reloaded so the new order is visible.
    expect(tab.element.querySelector('form')).toBeNull();
  });

  it('cannot be filed without a frequency', async () => {
    await render();
    await openPrescribing();

    pick(tab.fixture, { kind: 'medications' }, amoxicillin);
    type(tab.element, 'input[formControlName="doseValue"]', '500');
    pick(tab.fixture, { kind: 'catalog', catalog: 'dose-unit' }, mg);
    await tab.settle();

    expect(submitButton().disabled).toBe(true);
    submitButton().click();
    expect(medications.prescribe).not.toHaveBeenCalled();
  });

  it('warns while writing when the same drug is already active', async () => {
    await render({ active: [activeOrder] });
    await openPrescribing();

    pick(tab.fixture, { kind: 'medications' }, amoxicillin);
    await tab.settle();

    expect(tab.element.textContent).toContain(
      'Amoxicillin 500 mg capsule is already active (500 mg, Three times daily). Confirm this is not a duplicate.',
    );
  });

  it('shows a critical preflight finding before the prescription is filed', async () => {
    jest.useFakeTimers();
    await render();
    medications.preflight.mockReturnValue(
      of({
        ...noFindings,
        findings: [{ type: 'Allergy', severity: 'Critical', message: 'Penicillin allergy recorded', recommendation: 'Choose another class' }],
      }),
    );
    await openPrescribing();
    await writeAmoxicillin();

    jest.advanceTimersByTime(400);
    await tab.settle();

    expect(medications.preflight).toHaveBeenCalledWith(
      expect.objectContaining({ patientId, medicationDefinitionId: 'drug-amox', doseValue: 500, doseUnitItemId: 'unit-mg', route: 'Oral' }),
    );
    const finding = tab.element.querySelector('.medications-tab__preflight-finding--critical');
    expect(finding?.textContent).toContain('Penicillin allergy recorded');
    expect(finding?.textContent).toContain('Choose another class');
  });

  it('keeps prescribing available when the preflight service fails', async () => {
    jest.useFakeTimers();
    await render();
    medications.preflight.mockReturnValue(throwError(() => new Error('down')));
    await openPrescribing();
    await writeAmoxicillin();

    jest.advanceTimersByTime(400);
    await tab.settle();

    expect(tab.element.querySelector('.medications-tab__preflight')).toBeNull();
    expect(submitButton().disabled).toBe(false);
  });

  it('reports a failed prescription and keeps what was written', async () => {
    await render();
    medications.prescribe.mockReturnValue(throwError(() => new Error('400')));
    await openPrescribing();
    await writeAmoxicillin();

    submitButton().click();
    await tab.settle();

    expect(tab.toast.error).toHaveBeenCalledWith('Failed to prescribe. Nothing was saved — review the order and try again.');
    expect(tab.element.querySelector('form')).not.toBeNull();
    expect(submitButton().disabled).toBe(false);
  });

  it('requires a reason to discontinue and sends the coded reason', async () => {
    await render({ active: [activeOrder] });

    press(tab.element, 'Discontinue');
    await tab.settle();

    const confirm = buttons(tab.element, 'Discontinue').at(-1) as HTMLButtonElement;
    expect(confirm.disabled).toBe(true);

    pick(tab.fixture, { kind: 'catalog', catalog: 'reason-discontinuation' }, catalogItem('ADR', 'Adverse drug reaction', 'reason-adr'));
    await tab.settle();

    expect(confirm.disabled).toBe(false);
    confirm.click();
    await tab.settle();

    expect(medications.discontinue).toHaveBeenCalledWith('med-1', 'Adverse drug reaction', 'reason-adr');
    expect(tab.toast.success).toHaveBeenCalledWith('Medication discontinued.');
  });

  it('offers no prescribing or order actions without the prescribing permission', async () => {
    await render({ active: [activeOrder], permissions: [] });

    expect(buttons(tab.element, 'Prescribe')).toHaveLength(0);
    expect(buttons(tab.element, 'Discontinue')).toHaveLength(0);
    expect(buttons(tab.element, 'Hold')).toHaveLength(0);
    expect(tab.element.textContent).toContain('Amoxicillin 500 mg capsule');
  });
});
