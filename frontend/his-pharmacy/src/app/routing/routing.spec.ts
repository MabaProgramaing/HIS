import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { LocationService } from '../locations/location.service';
import { RoutingOutcome, RoutingRule, describeRule, outcomeTone } from './routing.models';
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
  deactivate(rule: RoutingRule): void;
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
});

describe('RoutingPage (HIS-091)', () => {
  let test: jest.Mock;
  let deactivateRule: jest.Mock;

  function configure(rules: RoutingRule[]) {
    test = jest.fn().mockReturnValue(of(outcome({ wasAfterHoursFallback: true })));
    deactivateRule = jest.fn().mockReturnValue(of({ id: 'rule-1' }));

    TestBed.configureTestingModule({
      imports: [RoutingPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: PharmacyRoutingService,
          useValue: { rules: () => of(rules), afterHours: () => of([]), test, deactivateRule },
        },
        { provide: LocationService, useValue: { list: () => of([]) } },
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

    expect(test).toHaveBeenCalledWith({ encounterType: 'Inpatient', priority: 'Stat' });
    expect(page.outcome()?.wasAfterHoursFallback).toBe(true);
  });

  it('deactivates rather than deletes a rule', async () => {
    configure([rule()]);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(RoutingPage).componentInstance as unknown as PageInternals;

    page.deactivate(page.rules()[0]);

    expect(deactivateRule).toHaveBeenCalledWith('rule-1');
  });
});
