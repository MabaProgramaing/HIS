import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { PharmaceuticalAcceptanceService } from '../acceptance/acceptance.service';
import { PharmaceuticalAcceptancePolicy } from '../acceptance/acceptance.models';
import { OutpatientPrescriptionService } from '../outpatient/outpatient.service';
import { OutpatientDispensingPolicy } from '../outpatient/outpatient.models';
import { PickupService } from '../pickup/pickup.service';
import { CounselingPolicy } from '../pickup/pickup.models';
import { ReturnEligibilityPolicy } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { PharmacyReferenceService } from '../shared/pharmacy-reference.service';
import { CounterPoliciesPage } from './counter-policies.page';
import { PharmacySettingsPage } from './pharmacy-settings.page';
import { ReceivingPoliciesPage } from './receiving-policies.page';

interface ReceivingInternals {
  acceptanceForm: { patchValue: (v: Record<string, unknown>) => void; getRawValue: () => Record<string, unknown> };
  returnsForm: { patchValue: (v: Record<string, unknown>) => void; getRawValue: () => Record<string, unknown> };
  acceptancePolicy: () => PharmaceuticalAcceptancePolicy | null;
  returnsPolicy: () => ReturnEligibilityPolicy | null;
  saveAcceptance: () => void;
  saveReturns: () => void;
}

interface CounterInternals {
  counselingForm: { patchValue: (v: Record<string, unknown>) => void };
  outpatientForm: { patchValue: (v: Record<string, unknown>) => void };
  saveCounseling: () => void;
  saveOutpatient: () => void;
}

interface SettingsInternals {
  visibleGroups: () => { key: string; entries: { key: string; routerLink: string }[] }[];
}

const translate = {
  provide: TranslateService,
  useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
};

const acceptancePolicy: PharmaceuticalAcceptancePolicy = {
  id: 'a-1',
  facilityId: null,
  scope: 'ColdChainOnly' as PharmaceuticalAcceptancePolicy['scope'],
  requireColdChainEvidence: true,
  requireCertificateOfAnalysis: false,
  source: 'Enterprise',
};

const returnsPolicy: ReturnEligibilityPolicy = {
  id: 'r-1',
  facilityId: null,
  maxMinutesOutOfStorage: 60,
  returnWindowHours: 24,
  requirePackagingIntact: true,
  scopeSource: 'BuiltIn',
};

describe('ReceivingPoliciesPage (HIS-107)', () => {
  let saveAcceptance: jest.Mock;
  let saveReturns: jest.Mock;

  function configure() {
    saveAcceptance = jest.fn().mockReturnValue(of({ id: 'a-1' }));
    saveReturns = jest.fn().mockReturnValue(of({ id: 'r-1' }));

    TestBed.configureTestingModule({
      imports: [ReceivingPoliciesPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: PharmaceuticalAcceptanceService, useValue: { policy: () => of(acceptancePolicy), savePolicy: saveAcceptance } },
        {
          provide: QueueService,
          useValue: { returnEligibilityPolicy: () => of(returnsPolicy), saveReturnEligibilityPolicy: saveReturns },
        },
        { provide: PharmacyReferenceService, useValue: { facilities: () => of([]) } },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: ToastService, useValue: { error: jest.fn(), success: jest.fn() } },
        translate,
      ],
    }).overrideComponent(ReceivingPoliciesPage, { set: { template: '', imports: [] } });
  }

  it('loads both policies and keeps where each one came from', async () => {
    configure();
    await TestBed.compileComponents();
    const page = TestBed.createComponent(ReceivingPoliciesPage).componentInstance as unknown as ReceivingInternals;

    // The provenance is the point of the page: a manager has to know whether they are looking at
    // this facility's own rule or the enterprise default they are about to diverge from.
    expect(page.acceptancePolicy()?.source).toBe('Enterprise');
    expect(page.returnsPolicy()?.scopeSource).toBe('BuiltIn');
    expect(page.returnsForm.getRawValue()['returnWindowHours']).toBe(24);
  });

  it('carries the acceptance scope back unchanged, because this page does not re-scope a policy', async () => {
    configure();
    await TestBed.compileComponents();
    const page = TestBed.createComponent(ReceivingPoliciesPage).componentInstance as unknown as ReceivingInternals;

    page.acceptanceForm.patchValue({ requireCertificateOfAnalysis: true });
    page.saveAcceptance();

    expect(saveAcceptance).toHaveBeenCalledWith({
      facilityId: null,
      scope: 'ColdChainOnly',
      requireColdChainEvidence: true,
      requireCertificateOfAnalysis: true,
    });
  });

  it('sends the return rule as three structured values, never as free text', async () => {
    configure();
    await TestBed.compileComponents();
    const page = TestBed.createComponent(ReceivingPoliciesPage).componentInstance as unknown as ReceivingInternals;

    page.returnsForm.patchValue({ maxMinutesOutOfStorage: 30 });
    page.saveReturns();

    expect(saveReturns).toHaveBeenCalledWith({
      facilityId: null,
      maxMinutesOutOfStorage: 30,
      returnWindowHours: 24,
      requirePackagingIntact: true,
    });
  });
});

describe('CounterPoliciesPage (HIS-107)', () => {
  let saveCounseling: jest.Mock;
  let saveOutpatient: jest.Mock;

  const counseling: CounselingPolicy = {
    id: 'c-1',
    facilityId: null,
    requireForControlled: true,
    requireForHighAlert: true,
    requireForHazardous: true,
    requireForFirstFill: false,
    blocksHandover: false,
    source: 'BuiltIn',
  };

  const outpatient: OutpatientDispensingPolicy = {
    id: 'o-1',
    facilityId: null,
    refillTolerancePercent: 20,
    duplicateWindowDays: 7,
    defaultValidityDays: 180,
    maxRefills: 6,
    allowPharmacistOverride: true,
    allowExternalPrescriptionEntry: false,
    source: 'Enterprise',
  };

  function configure() {
    saveCounseling = jest.fn().mockReturnValue(of({ id: 'c-1' }));
    saveOutpatient = jest.fn().mockReturnValue(of({ id: 'o-1' }));

    TestBed.configureTestingModule({
      imports: [CounterPoliciesPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: PickupService, useValue: { counselingPolicy: () => of(counseling), saveCounselingPolicy: saveCounseling } },
        { provide: OutpatientPrescriptionService, useValue: { policy: () => of(outpatient), savePolicy: saveOutpatient } },
        { provide: PharmacyReferenceService, useValue: { facilities: () => of([]) } },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: ToastService, useValue: { error: jest.fn(), success: jest.fn() } },
        translate,
      ],
    }).overrideComponent(CounterPoliciesPage, { set: { template: '', imports: [] } });
  }

  it('sends the whole counselling rule when one class is changed', async () => {
    configure();
    await TestBed.compileComponents();
    const page = TestBed.createComponent(CounterPoliciesPage).componentInstance as unknown as CounterInternals;

    page.counselingForm.patchValue({ requireForFirstFill: true });
    page.saveCounseling();

    // The command replaces the policy, so a partial send would silently drop the classes the
    // pharmacy had already turned on.
    expect(saveCounseling).toHaveBeenCalledWith({
      facilityId: null,
      requireForControlled: true,
      requireForHighAlert: true,
      requireForHazardous: true,
      requireForFirstFill: true,
      blocksHandover: false,
    });
  });

  it('sends the whole outpatient rule when one number is changed', async () => {
    configure();
    await TestBed.compileComponents();
    const page = TestBed.createComponent(CounterPoliciesPage).componentInstance as unknown as CounterInternals;

    page.outpatientForm.patchValue({ maxRefills: 3 });
    page.saveOutpatient();

    expect(saveOutpatient).toHaveBeenCalledWith({
      facilityId: null,
      refillTolerancePercent: 20,
      duplicateWindowDays: 7,
      defaultValidityDays: 180,
      maxRefills: 3,
      allowPharmacistOverride: true,
      allowExternalPrescriptionEntry: false,
    });
  });
});

describe('PharmacySettingsPage (HIS-107)', () => {
  function configure(hasPermission: (code: string) => boolean) {
    TestBed.configureTestingModule({
      imports: [PharmacySettingsPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: PermissionService, useValue: { hasPermission } },
        translate,
      ],
    }).overrideComponent(PharmacySettingsPage, { set: { template: '', imports: [] } });
  }

  it('gathers every settings page without owning any of them', async () => {
    configure(() => true);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(PharmacySettingsPage).componentInstance as unknown as SettingsInternals;

    const links = page.visibleGroups().flatMap((group) => group.entries.map((entry) => entry.routerLink));

    // Every card routes somewhere else: the hub must not grow a second editor for a policy that
    // already has one, or the two could disagree.
    expect(links).toContain('/settings/dispensing');
    expect(links).toContain('/settings/receiving');
    expect(links).toContain('/settings/counter');
    expect(links).toContain('/settings/label-templates');
    expect(links).not.toContain('/settings');
  });

  it('hides a card the user has no grant for, and drops a group that empties', async () => {
    configure((code) => code !== 'pharmacy:labels:govern' && code !== 'pharmacy:locations:write');
    await TestBed.compileComponents();
    const page = TestBed.createComponent(PharmacySettingsPage).componentInstance as unknown as SettingsInternals;

    const links = page.visibleGroups().flatMap((group) => group.entries.map((entry) => entry.routerLink));

    expect(links).not.toContain('/settings/label-templates');
    expect(links).not.toContain('/settings/dispensing');

    // The dispensing group still has the parameter-policies card, so it survives; a group whose
    // every card is hidden is not worth a heading.
    expect(page.visibleGroups().map((g) => g.key)).toContain('dispensing');
  });
});
