import { of } from 'rxjs';
import { ConfirmDialogService } from '@greenland/his-shared';
import { MedicationAdministration, MedicationAdministrationService } from '../../medication-administrations/medication-administration.service';
import { MedicationOrderService } from '../../medication-orders/medication-order.service';
import { ChartTab, buttons, catalogItem, page, pick, press, renderChartTab, type } from '../../testing/chart-test-harness';
import { MarTabComponent } from './mar-tab.component';

/**
 * The MAR is where a prescription becomes a dose in a patient. These specs pin the safeguards the screen
 * promises: the dose is identified at the bedside (wristband) before it can be charted, giving it is
 * confirmed against drug, dose, route and the ward-local time shown in the grid, an undispensed dose is
 * called out, not giving a dose always records a reason, and a charted outcome is corrected -- never
 * overwritten -- with the original still visible.
 */
describe('MarTabComponent (administration)', () => {
  const patientId = 'patient-1';
  // 09:00 UTC on 9 October is 12:00 on the ward (UTC+3; jest.config.cts runs specs in Asia/Hebron).
  const now = new Date('2026-10-09T07:00:00Z');

  function dose(overrides: Partial<MedicationAdministration> = {}): MedicationAdministration {
    return {
      id: 'dose-1',
      patientId,
      medicationOrderId: 'med-1',
      medicationName: 'Ceftriaxone',
      dose: '1 g',
      route: 'IV',
      scheduledAt: '2026-10-09T09:00:00Z',
      administeredAt: null,
      administeredBy: null,
      status: 'Scheduled',
      notGivenReasonItemId: null,
      notGivenReason: null,
      pharmacyStatus: 'Dispensed',
      dispensedQuantity: 1,
      isDispensed: true,
      notes: null,
      correctsAdministrationId: null,
      ...overrides,
    };
  }

  let mar: Record<'listForPatient' | 'schedule' | 'recordGiven' | 'recordNotGiven' | 'correct', jest.Mock>;
  let confirm: jest.Mock;
  let tab: ChartTab<MarTabComponent>;

  async function render(options: { doses?: MedicationAdministration[]; permissions?: string[]; mrn?: string } = {}) {
    mar = {
      listForPatient: jest.fn(() => of(options.doses ?? [dose()])),
      schedule: jest.fn(() => of({ id: 'dose-new' })),
      recordGiven: jest.fn(() => of(undefined)),
      recordNotGiven: jest.fn(() => of(undefined)),
      correct: jest.fn(() => of('dose-correction')),
    };
    confirm = jest.fn(() => Promise.resolve(true));

    tab = await renderChartTab(MarTabComponent, {
      inputs: { patientId, patientLabel: 'Ahmad Khalil', patientMrn: options.mrn ?? 'MRN-0042' },
      permissions: options.permissions ?? ['emr:mar:write'],
      providers: [
        { provide: MedicationAdministrationService, useValue: mar },
        { provide: MedicationOrderService, useValue: { listForPatient: () => page([]) } },
        { provide: ConfirmDialogService, useValue: { confirm } },
      ],
    });
  }

  async function openDose(index = 0) {
    tab.element.querySelectorAll<HTMLButtonElement>('table button.mar-tab__dose')[index].click();
    await tab.settle();
  }

  function recordAsGiven(): HTMLButtonElement {
    return buttons(tab.element, 'Record as given')[0];
  }

  beforeEach(() => {
    jest.useFakeTimers({
      now,
      doNotFake: ['nextTick', 'queueMicrotask', 'setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'setImmediate', 'clearImmediate', 'requestAnimationFrame', 'cancelAnimationFrame'],
    });
  });

  afterEach(() => jest.useRealTimers());

  it('lays the day out in ward-local time and shows the same time in the dose detail', async () => {
    await render();

    const header = Array.from(tab.element.querySelectorAll('th.mar-tab__grid-time')).map((cell) => cell.textContent?.trim());
    expect(header).toEqual(['12:00']);

    await openDose();
    expect(tab.element.querySelector('.mar-tab__detail')?.textContent).toContain('2026-10-09 12:00');
  });

  it('cannot chart a dose until the wristband matches, then confirms drug, dose, route and local time', async () => {
    await render();
    await openDose();

    expect(recordAsGiven().disabled).toBe(true);

    type(tab.element, '.wristband__input', 'MRN-0099');
    await tab.settle();
    expect(recordAsGiven().disabled).toBe(true);
    expect(tab.element.textContent).toContain('Ahmad Khalil');

    type(tab.element, '.wristband__input', 'MRN-0042');
    await tab.settle();
    expect(recordAsGiven().disabled).toBe(false);

    recordAsGiven().click();
    await tab.settle();

    expect(confirm).toHaveBeenCalledWith(
      expect.objectContaining({ message: 'Ceftriaxone 1 g IV, scheduled 12:00, for Ahmad Khalil.' }),
    );
    expect(mar.recordGiven).toHaveBeenCalledWith('dose-1', null);
    expect(tab.toast.success).toHaveBeenCalledWith('Dose recorded as given.');
  });

  it('does not chart the dose when the confirmation is declined', async () => {
    await render();
    confirm.mockResolvedValue(false);
    await openDose();

    // The explicit bedside override for an unreadable band, which is visible rather than silent.
    tab.element.querySelector<HTMLButtonElement>('.wristband__override')?.click();
    await tab.settle();
    recordAsGiven().click();
    await tab.settle();

    expect(confirm).toHaveBeenCalled();
    expect(mar.recordGiven).not.toHaveBeenCalled();
  });

  it('requires identity again for every dose that is opened', async () => {
    await render({ doses: [dose(), dose({ id: 'dose-2', medicationOrderId: 'med-2', medicationName: 'Paracetamol', dose: '1 g' })] });
    await openDose(0);
    type(tab.element, '.wristband__input', 'MRN-0042');
    await tab.settle();
    expect(recordAsGiven().disabled).toBe(false);

    await openDose(1);
    expect(recordAsGiven().disabled).toBe(true);
  });

  it('calls out a dose pharmacy has not dispensed', async () => {
    await render({ doses: [dose({ isDispensed: false, pharmacyStatus: 'Verified', dispensedQuantity: null })], mrn: '' });
    await openDose();

    recordAsGiven().click();
    await tab.settle();

    expect(confirm.mock.calls[0][0].message).toContain('PHARMACY HAS NOT DISPENSED THIS MEDICATION (order is Verified)');
  });

  it('records a dose not given only with a reason', async () => {
    await render();
    await openDose();

    press(tab.element, 'Not given');
    await tab.settle();

    const recordOutcome = buttons(tab.element, 'Record outcome')[0];
    expect(recordOutcome.disabled).toBe(true);

    pick(tab.fixture, { kind: 'catalog', catalog: 'reason-not-administered' }, catalogItem('NPO', 'Nil by mouth', 'reason-npo'));
    await tab.settle();
    recordOutcome.click();
    await tab.settle();

    expect(mar.recordNotGiven).toHaveBeenCalledWith('dose-1', 'NotGiven', null, 'reason-npo', null);
    expect(mar.recordGiven).not.toHaveBeenCalled();
    expect(tab.toast.success).toHaveBeenCalledWith('Dose outcome recorded.');
  });

  it('corrects a charted dose as a new entry and keeps the original visible under it', async () => {
    const given = dose({ status: 'Given', administeredAt: '2026-10-09T09:05:00Z' });
    await render({ doses: [given] });
    await openDose();

    expect(buttons(tab.element, 'Record as given')).toHaveLength(0);

    mar.listForPatient.mockReturnValue(
      of([given, dose({ id: 'dose-correction', correctsAdministrationId: 'dose-1' })]),
    );
    press(tab.element, 'Correct this entry');
    await tab.settle();

    expect(confirm).toHaveBeenCalled();
    expect(mar.correct).toHaveBeenCalledWith('dose-1');
    expect(tab.toast.success).toHaveBeenCalledWith('Correction opened — record the correct outcome for this dose.');

    // The grid now shows the open correction, and its detail lists what it replaced.
    const history = tab.element.querySelector('.mar-tab__history');
    expect(history?.textContent).toContain('2026-10-09 12:05');
    expect(recordAsGiven()).toBeDefined();
  });

  it('shows the record but no charting actions without the MAR permission', async () => {
    await render({ permissions: [] });
    await openDose();

    expect(tab.element.textContent).toContain('Ceftriaxone');
    expect(buttons(tab.element, 'Record as given')).toHaveLength(0);
    expect(buttons(tab.element, 'Not given')).toHaveLength(0);
  });
});
