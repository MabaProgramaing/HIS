import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ConfirmDialogService, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { LocationService } from '../locations/location.service';
import { QueueService } from '../queue/queue.service';
import { RoutingOutcome, RoutingRule, describeRule, outcomeTone, targetHoldsClass } from './routing.models';
import { RoutingPage } from './routing.page';
import { PharmacyRoutingService } from './routing.service';

function rule(overrides: Partial<RoutingRule> = {}): RoutingRule {
  return {
    id: 'rule-1',
    facilityId: null,
    sequence: 10,
    name: 'Cytotoxics to theatre',
    encounterType: null,
    priority: null,
    medicationClass: 'Any',
    wardId: null,
    wardName: null,
    targetPharmacyLocationId: 'location-1',
    targetPharmacyLocationName: 'Theatre Satellite',
    requiresTargetOpen: true,
    isActive: true,
    notes: null,
    ...overrides,
  };
}

function outcome(overrides: Partial<RoutingOutcome> = {}): RoutingOutcome {
  return {
    pharmacyLocationId: 'location-1',
    pharmacyLocationName: 'Theatre Satellite',
    routingRuleId: 'rule-1',
    routingRuleName: 'Cytotoxics to theatre',
    reason: 'Rule 10: Cytotoxics to theatre',
    wasAfterHoursFallback: false,
    ...overrides,
  };
}

interface PageInternals {
  rules(): RoutingRule[];
  outcome(): RoutingOutcome | null;
  testEncounterType: string | null;
  testPriority: string;
  test(): void;
  deactivate(rule: RoutingRule): Promise<void>;
  openEditor(rule: RoutingRule | null): void;
  ruleName: { set(v: string): void };
  ruleClass(): string;
  onClassChange(v: string): void;
  ruleTargetId: { (): string | null; set(v: string | null): void };
  targetOptions(): { id: string }[];
  canSave(): boolean;
  save(): void;
}

describe('routing rule descriptions (HIS-091)', () => {
  it('reads a rule as one sentence rather than six nullable columns', () => {
    expect(describeRule(rule())).toBe('anything → Theatre Satellite');

    expect(describeRule(rule({ medicationClass: 'Hazardous' }))).toBe('Hazardous → Theatre Satellite');

    expect(describeRule(rule({ encounterType: 'Inpatient', priority: 'Stat', wardName: 'ICU' }))).toBe(
      'Inpatient + Stat + ICU → Theatre Satellite',
    );
  });

  it('tones the outcome by whether the location took its own orders', () => {
    expect(outcomeTone(outcome())).toBe('success');

    // Amber for a fallback: the order is routed, but not where the rule meant it to go.
    expect(outcomeTone(outcome({ wasAfterHoursFallback: true }))).toBe('warn');

    expect(outcomeTone(outcome({ pharmacyLocationId: null }))).toBe('secondary');
    expect(outcomeTone(null)).toBe('secondary');
  });

  it('only lets a location hold the classes it is authorised for', () => {
    const satellite = { allowsControlledDrugs: false, allowsHazardous: true, allowsCompounding: false };
    expect(targetHoldsClass(satellite, 'Hazardous')).toBe(true);
    expect(targetHoldsClass(satellite, 'Controlled')).toBe(false);
    expect(targetHoldsClass(satellite, 'Compounded')).toBe(false);
    expect(targetHoldsClass(satellite, 'HighAlert')).toBe(true);
    expect(targetHoldsClass(satellite, 'Any')).toBe(true);
  });
});

describe('RoutingPage (HIS-091)', () => {
  let test: jest.Mock;
  let deactivateRule: jest.Mock;
  let saveRule: jest.Mock;
  let confirm: jest.Mock;

  function configure(rules: RoutingRule[]) {
    test = jest.fn().mockReturnValue(of(outcome({ wasAfterHoursFallback: true })));
    deactivateRule = jest.fn().mockReturnValue(of({ id: 'rule-1' }));
    saveRule = jest.fn().mockReturnValue(of({ id: 'rule-2' }));
    confirm = jest.fn().mockResolvedValue(true);
    const locations = [
      { id: 'main', nameEn: 'Main', allowsControlledDrugs: false, allowsHazardous: false, allowsCompounding: false },
      { id: 'cupboard', nameEn: 'CD cupboard', allowsControlledDrugs: true, allowsHazardous: false, allowsCompounding: false },
    ];

    TestBed.configureTestingModule({
      imports: [RoutingPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: PharmacyRoutingService,
          useValue: { rules: () => of(rules), afterHours: () => of([]), test, deactivateRule, saveRule },
        },
        { provide: LocationService, useValue: { list: () => of(locations) } },
        { provide: QueueService, useValue: { wards: () => of([]) } },
        { provide: ConfirmDialogService, useValue: { confirm } },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: ToastService, useValue: { error: jest.fn(), success: jest.fn() } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    }).overrideComponent(RoutingPage, { set: { template: '', imports: [] } });
  }

  it('tries an order against the rules without changing anything', async () => {
    configure([rule()]);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(RoutingPage).componentInstance as unknown as PageInternals;

    expect(page.rules()).toHaveLength(1);

    page.testEncounterType = 'Inpatient';
    page.testPriority = 'Stat';
    page.test();

    expect(test).toHaveBeenCalledWith({ encounterType: 'Inpatient', priority: 'Stat', medicationConceptId: null, wardId: null });
    expect(page.outcome()?.wasAfterHoursFallback).toBe(true);
  });

  it('deactivates rather than deletes a rule', async () => {
    configure([rule()]);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(RoutingPage).componentInstance as unknown as PageInternals;

    await page.deactivate(page.rules()[0]);

    expect(confirm).toHaveBeenCalled();
    expect(deactivateRule).toHaveBeenCalledWith('rule-1');
  });

  it('does nothing when the deactivation is not confirmed', async () => {
    configure([rule()]);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(RoutingPage).componentInstance as unknown as PageInternals;
    confirm.mockResolvedValue(false);

    await page.deactivate(page.rules()[0]);

    expect(deactivateRule).not.toHaveBeenCalled();
  });

  it('writes a rule, offering only targets that may hold its class', async () => {
    configure([rule()]);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(RoutingPage).componentInstance as unknown as PageInternals;

    page.openEditor(null);
    page.ruleName.set('Controlled to the cupboard');
    page.ruleTargetId.set('main');
    page.onClassChange('Controlled');

    // Main cannot hold controlled drugs: it is no longer offered, and the choice is cleared.
    expect(page.targetOptions().map((l) => l.id)).toEqual(['cupboard']);
    expect(page.ruleTargetId()).toBeNull();
    expect(page.canSave()).toBe(false);

    page.ruleTargetId.set('cupboard');
    page.save();

    expect(saveRule).toHaveBeenCalledWith(
      expect.objectContaining({ id: null, sequence: 20, name: 'Controlled to the cupboard', medicationClass: 'Controlled', targetPharmacyLocationId: 'cupboard', requiresTargetOpen: true }),
    );
  });
});
