import { TestBed } from '@angular/core/testing';
import { AuthService, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { SubstitutionAcknowledgement } from './substitution.models';
import { SubstitutionPage } from './substitution.page';
import { SubstitutionService } from './substitution.service';

function ack(overrides: Partial<SubstitutionAcknowledgement> = {}): SubstitutionAcknowledgement {
  return {
    id: 'ack-1',
    pharmacyOrderId: 'order-1',
    orderedConceptId: 'c1',
    orderedName: 'Ordered',
    proposedConceptId: 'c2',
    proposedName: 'Proposed',
    alternativeType: 'TherapeuticInterchange',
    patientId: 'p1',
    patientName: 'Pat',
    status: 'Pending',
    prescriberClarificationId: null,
    requestedAt: '2026-10-05T05:00:00Z',
    decidedAt: null,
    decisionNote: null,
    requestedByUserId: 'pharmacist',
    ...overrides,
  };
}

type Internals = {
  canAcknowledge(): boolean;
  isOwnRequest(item: SubstitutionAcknowledgement): boolean;
  startDecline(item: SubstitutionAcknowledgement): void;
  declineNote: { set(v: string): void };
  decide(item: SubstitutionAcknowledgement, acknowledged: boolean): void;
};

describe('SubstitutionPage — the prescriber answers (HIS-097)', () => {
  const decide = jest.fn();

  function create(userId: string): Internals {
    decide.mockReset().mockReturnValue(of(undefined));
    TestBed.configureTestingModule({
      imports: [SubstitutionPage],
      providers: [
        { provide: SubstitutionService, useValue: { rules: () => of([]), acknowledgements: () => of([ack()]), decide } },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: AuthService, useValue: { currentUser: () => ({ userId }) } },
        { provide: ToastService, useValue: { success: jest.fn(), error: jest.fn() } },
        { provide: TranslateService, useValue: { instant: (key: string) => key, get: (key: string) => of(key), onLangChange: of() } },
      ],
    });
    TestBed.overrideComponent(SubstitutionPage, { set: { template: '', imports: [] } });
    return TestBed.createComponent(SubstitutionPage).componentInstance as unknown as Internals;
  }

  it('never offers the pharmacist who asked the answer to their own question', () => {
    const page = create('pharmacist');
    expect(page.canAcknowledge()).toBe(true);
    expect(page.isOwnRequest(ack())).toBe(true);
  });

  it('offers the answer to anyone else holding the permission', () => {
    expect(create('prescriber').isOwnRequest(ack())).toBe(false);
  });

  it('agrees without a note, and declines only with a reason', () => {
    const page = create('prescriber');

    page.decide(ack(), true);
    expect(decide).toHaveBeenCalledWith('ack-1', true, null);

    decide.mockClear();
    page.startDecline(ack());
    page.declineNote.set('   ');
    page.decide(ack(), false);
    expect(decide).not.toHaveBeenCalled();

    page.declineNote.set('  Renal function does not allow it  ');
    page.decide(ack(), false);
    expect(decide).toHaveBeenCalledWith('ack-1', false, 'Renal function does not allow it');
  });
});
