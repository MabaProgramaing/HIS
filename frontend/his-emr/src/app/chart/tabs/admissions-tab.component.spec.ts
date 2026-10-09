import { of } from 'rxjs';
import { By } from '@angular/platform-browser';
import { ConfirmDialogService } from '@greenland/his-shared';
import { Admission, AvailableBed } from '../../adt/adt.models';
import { AdtService } from '../../adt/adt.service';
import { BedPickerComponent } from '../../adt/bed-picker.component';
import { ClinicalNoteService } from '../../clinical-notes/clinical-note.service';
import { ClinicalOrderService } from '../../clinical-orders/clinical-order.service';
import { ConsultationService } from '../../consultations/consultation.service';
import { LaboratoryResultService } from '../../laboratory-results/laboratory-result.service';
import { ChartTab, buttons, catalogItem, page, pick, press, renderChartTab, type } from '../../testing/chart-test-harness';
import { AdmissionsTabComponent } from './admissions-tab.component';

/**
 * Admission, transfer and discharge move a patient between beds and in and out of the hospital; downstream,
 * nursing tasks, the census and the MAR follow the admission. These specs pin that a patient is admitted only
 * into a chosen bed with a coded diagnosis, transferred only to a chosen bed, warned about what is still
 * outstanding before discharge (and can still discharge, knowingly), and that cancelling an admission takes
 * a reason.
 */
describe('AdmissionsTabComponent (ADT)', () => {
  const patientId = 'patient-1';
  const bed: AvailableBed = {
    bedId: 'bed-12',
    bedCode: 'B12',
    roomId: 'room-3',
    roomCode: 'R3',
    wardId: 'ward-med',
    wardCode: 'MED',
    wardNameEn: 'Medical Ward',
    wardNameAr: null,
  };

  const active = {
    id: 'adm-1',
    patientId,
    encounterId: 'enc-1',
    admissionType: 'Emergency',
    source: 'EmergencyDepartment',
    admittingDiagnosisText: 'Community-acquired pneumonia',
    wardId: 'ward-med',
    roomId: 'room-1',
    bedId: 'bed-1',
    wardNameEn: 'Medical Ward',
    roomCode: 'R1',
    bedCode: 'B1',
    admittedAt: '2026-10-08T09:00:00Z',
    status: 'Active',
    plannedDischargeAt: null,
    dischargedAt: null,
    dischargeDisposition: null,
    cancellationReason: null,
  } as Admission;

  let adt: Record<
    'listAdmissionsForPatient' | 'listTransfers' | 'listAvailableBeds' | 'admit' | 'transfer' | 'planDischarge' | 'discharge' | 'cancel',
    jest.Mock
  >;
  let confirm: jest.Mock;
  let tab: ChartTab<AdmissionsTabComponent>;

  async function render(options: { admissions?: Admission[]; openOrders?: number; unsignedNotes?: number; permissions?: string[] } = {}) {
    adt = {
      listAdmissionsForPatient: jest.fn(() => of(options.admissions ?? [])),
      listTransfers: jest.fn(() => of([])),
      listAvailableBeds: jest.fn(() => of([bed])),
      admit: jest.fn(() => of({ id: 'adm-new' })),
      transfer: jest.fn(() => of(undefined)),
      planDischarge: jest.fn(() => of(undefined)),
      discharge: jest.fn(() => of(undefined)),
      cancel: jest.fn(() => of(undefined)),
    };
    confirm = jest.fn(() => Promise.resolve(true));

    const openOrders = Array.from({ length: options.openOrders ?? 0 }, (_, i) => ({ id: `o${i}`, status: 'Placed' }));
    const unsigned = Array.from({ length: options.unsignedNotes ?? 0 }, (_, i) => ({ id: `n${i}`, status: 'Draft' }));

    tab = await renderChartTab(AdmissionsTabComponent, {
      inputs: { patientId },
      permissions: options.permissions ?? ['emr:adt:write'],
      providers: [
        { provide: AdtService, useValue: adt },
        { provide: ClinicalOrderService, useValue: { listForPatient: () => page(openOrders) } },
        { provide: ConsultationService, useValue: { listForPatient: () => page([]) } },
        { provide: LaboratoryResultService, useValue: { listForPatient: () => page([]) } },
        { provide: ClinicalNoteService, useValue: { listForPatient: () => page(unsigned) } },
        { provide: ConfirmDialogService, useValue: { confirm } },
      ],
    });
  }

  function chooseBed(choice: AvailableBed | null) {
    const picker = tab.fixture.debugElement.query(By.directive(BedPickerComponent)).componentInstance as BedPickerComponent;
    picker.bedChange.emit(choice);
  }

  it('admits only once a bed is chosen, with the coded admitting diagnosis', async () => {
    await render();

    expect(buttons(tab.element, 'Admit')[0].disabled).toBe(true);

    chooseBed(bed);
    pick(tab.fixture, { kind: 'diagnoses' }, catalogItem('J18.9', 'Pneumonia, unspecified', 'dx-j18'));
    await tab.settle();
    press(tab.element, 'Admit');
    await tab.settle();

    expect(adt.admit).toHaveBeenCalledWith({
      patientId,
      admissionType: 'Emergency',
      source: 'EmergencyDepartment',
      bedId: 'bed-12',
      admittingDiagnosisId: 'dx-j18',
      admittingDiagnosisText: null,
    });
    expect(tab.toast.success).toHaveBeenCalledWith('Patient admitted.');
  });

  it('transfers to the chosen bed with a coded reason', async () => {
    await render({ admissions: [active] });

    press(tab.element, 'Transfer');
    await tab.settle();
    expect(buttons(tab.element, 'Transfer patient')[0].disabled).toBe(true);

    chooseBed(bed);
    pick(tab.fixture, { kind: 'catalog', catalog: 'reason-transfer' }, catalogItem('STEP-DOWN', 'Step-down care', 'reason-step'));
    await tab.settle();
    press(tab.element, 'Transfer patient');
    await tab.settle();

    expect(adt.transfer).toHaveBeenCalledWith('adm-1', { toBedId: 'bed-12', reasonItemId: 'reason-step', reason: null });
    expect(tab.toast.success).toHaveBeenCalledWith('Patient transferred.');
  });

  it('names what is still outstanding before discharge, and discharges once confirmed', async () => {
    await render({ admissions: [active], openOrders: 2, unsignedNotes: 1 });

    press(tab.element, 'Discharge');
    await tab.settle();
    expect(tab.element.querySelector('.admissions-tab__gap-notice')?.textContent).toContain('2 still in flight');

    press(tab.element, 'Discharge patient');
    await tab.settle();

    const { message } = confirm.mock.calls[0][0] as { message: string };
    expect(message).toContain('2 still in flight');
    expect(message).toContain('1 unsigned');
    expect(adt.discharge).toHaveBeenCalledWith('adm-1', 'Home');
    expect(tab.toast.success).toHaveBeenCalledWith('Patient discharged.');
  });

  it('does not discharge when the confirmation is declined', async () => {
    await render({ admissions: [active] });
    confirm.mockResolvedValue(false);

    press(tab.element, 'Discharge');
    await tab.settle();
    press(tab.element, 'Discharge patient');
    await tab.settle();

    expect(confirm).toHaveBeenCalled();
    expect(adt.discharge).not.toHaveBeenCalled();
  });

  it('cancels an admission only with a reason', async () => {
    await render({ admissions: [active] });

    press(tab.element, 'Cancel admission');
    await tab.settle();
    const submit = buttons(tab.element, 'Cancel admission').at(-1) as HTMLButtonElement;
    expect(submit.disabled).toBe(true);

    type(tab.element, 'gl-input[formControlName="reason"] input', 'Admitted to the wrong patient record');
    await tab.settle();
    submit.click();
    await tab.settle();

    expect(adt.cancel).toHaveBeenCalledWith('adm-1', 'Admitted to the wrong patient record');
    expect(tab.toast.success).toHaveBeenCalledWith('Admission cancelled.');
  });

  it('shows the admission in ward-local time and offers no movement without the ADT permission', async () => {
    await render({ admissions: [active], permissions: [] });

    // 09:00 UTC is 12:00 on the ward (Asia/Hebron, UTC+3 in October).
    expect(tab.element.querySelector('.admissions-tab__detail')?.textContent).toContain('2026-10-08 12:00');
    for (const action of ['Transfer', 'Discharge', 'Cancel admission']) {
      expect(buttons(tab.element, action)).toHaveLength(0);
    }
  });
});
