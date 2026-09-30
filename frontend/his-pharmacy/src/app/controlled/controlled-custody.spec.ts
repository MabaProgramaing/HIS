import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { ControlledCustodyPage } from './controlled-custody.page';
import {
  ControlledAuthorization,
  ControlledDestruction,
  destructionNextStep,
  destructionTone,
} from './controlled.models';
import { ControlledDrugService } from './controlled.service';

function authorization(overrides: Partial<ControlledAuthorization> = {}): ControlledAuthorization {
  return {
    id: 'auth-1',
    pharmacyLocationId: null,
    pharmacyLocationName: null,
    roleId: 'role-1',
    roleName: 'Pharmacist',
    controlledCategoryItemId: null,
    controlledCategoryName: null,
    effectiveFrom: '2026-01-01',
    effectiveTo: null,
    isActive: true,
    notes: null,
    ...overrides,
  };
}

function destruction(overrides: Partial<ControlledDestruction> = {}): ControlledDestruction {
  return {
    id: 'destruction-1',
    pharmacyLocationId: 'location-1',
    pharmacyLocationName: 'Controlled Cupboard',
    medicationConceptId: 'concept-1',
    medicationName: 'Morphine 10 mg',
    medicationProductId: 'product-1',
    stockLotId: 'lot-1',
    quantity: 5,
    status: 'Collected',
    collectedAt: '2026-06-01T08:00:00Z',
    collectedByUserId: 'user-1',
    collectedByName: 'Pat Pharm',
    collectionWitnessUserId: 'user-2',
    collectionWitnessName: 'Wit Ness',
    heldAt: null,
    destructionStoreReference: null,
    destroyedAt: null,
    destroyedByUserId: null,
    destroyedByName: null,
    destructionWitnessUserId: null,
    destructionWitnessName: null,
    methodItemId: null,
    methodName: null,
    certificateReference: null,
    isWitnessedEndToEnd: false,
    notes: null,
    ...overrides,
  };
}

interface PageInternals {
  authorizations(): ControlledAuthorization[];
  destructions(): ControlledDestruction[];
  withdraw(row: ControlledAuthorization): void;
}

describe('controlled custody helpers (HIS-090)', () => {
  it('tones a destruction by how far along the chain it is', () => {
    // Red while it is off the shelf and not yet destroyed: that is the state worth seeing.
    expect(destructionTone('Collected')).toBe('danger');
    expect(destructionTone('HeldInDestructionStore')).toBe('warn');
    expect(destructionTone('Destroyed')).toBe('success');
    expect(destructionTone('Cancelled')).toBe('secondary');
  });

  it('names the step still outstanding, and says nothing when the chain is complete', () => {
    expect(destructionNextStep(destruction())).toBe('moveToStore');
    expect(destructionNextStep(destruction({ status: 'HeldInDestructionStore' }))).toBe('destroy');
    expect(destructionNextStep(destruction({ status: 'Destroyed' }))).toBeNull();
    expect(destructionNextStep(destruction({ status: 'Cancelled' }))).toBeNull();
  });
});

describe('ControlledCustodyPage (HIS-090)', () => {
  let withdrawAuthorization: jest.Mock;

  function configure(rows: ControlledAuthorization[], destructions: ControlledDestruction[]) {
    withdrawAuthorization = jest.fn().mockReturnValue(of({ id: 'auth-1' }));

    TestBed.configureTestingModule({
      imports: [ControlledCustodyPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: ControlledDrugService,
          useValue: {
            authorizations: () => of(rows),
            destructions: () => of(destructions),
            accessLog: () => of([]),
            withdrawAuthorization,
          },
        },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: ToastService, useValue: { error: jest.fn(), success: jest.fn() } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    }).overrideComponent(ControlledCustodyPage, { set: { template: '', imports: [] } });
  }

  it('loads the matrix and the destruction chain', async () => {
    configure([authorization()], [destruction()]);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(ControlledCustodyPage).componentInstance as unknown as PageInternals;

    expect(page.authorizations()).toHaveLength(1);
    expect(page.destructions()).toHaveLength(1);
  });

  it('withdraws rather than deletes — who was authorized last March is a question somebody asks', async () => {
    configure([authorization()], []);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(ControlledCustodyPage).componentInstance as unknown as PageInternals;

    page.withdraw(page.authorizations()[0]);

    expect(withdrawAuthorization).toHaveBeenCalledWith('auth-1');
  });
});
