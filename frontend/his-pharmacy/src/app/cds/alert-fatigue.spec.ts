import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AuthService, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { AlertFatiguePage, isoDate } from './alert-fatigue.page';
import { AlertFatigueReport, CdsDemotionProposal, RuleFatigueRow, isQuieter } from './cds.models';
import { CdsService } from './cds.service';

function row(overrides: Partial<RuleFatigueRow> = {}): RuleFatigueRow {
  return {
    kind: 'Interaction',
    cdsRuleId: 'rule-1',
    cdsRuleVersion: 3,
    severity: 'Significant',
    isInterruptive: true,
    fireCount: 400,
    overriddenCount: 380,
    overrideRate: 95,
    hasData: true,
    hasAlertStream: true,
    overrideReasons: [{ reasonItemId: 'r1', reasonName: 'Clinically appropriate', count: 300, share: 79 }],
    topReasonShare: 79,
    proposesDemotion: true,
    explanation: 'Overridden 95% of 400 fires; the commonest reason accounts for 79%.',
    ...overrides,
  };
}

function proposal(overrides: Partial<CdsDemotionProposal> = {}): CdsDemotionProposal {
  return {
    id: 'proposal-1',
    kind: 'Interaction',
    cdsRuleId: 'rule-1',
    cdsRuleVersion: 3,
    observedSeverity: 'Significant',
    observedInterruptive: true,
    proposedSeverity: 'Monitor',
    proposedInterruptive: false,
    fromDate: '2026-05-01',
    toDate: '2026-05-31',
    fireCount: 400,
    overriddenCount: 380,
    overrideRate: 95,
    topReasonShare: 79,
    status: 'Proposed',
    proposedByUserId: 'lead-1',
    proposedByName: 'Pat Lead',
    proposedAt: '2026-06-01T09:00:00Z',
    decidedByUserId: null,
    decidedByName: null,
    decidedAt: null,
    decisionNotes: null,
    resultingCdsRuleId: null,
    ...overrides,
  };
}

const report: AlertFatigueReport = {
  fromDate: '2026-05-01',
  toDate: '2026-05-31',
  overrideRateThreshold: 80,
  minimumFires: 20,
  rulesWithData: 2,
  rulesWithoutData: 10,
  demotionCandidates: 1,
  rows: [row(), row({ kind: 'Allergy', severity: 'Contraindicated', overrideRate: null, hasData: false, fireCount: 0, overriddenCount: 0, proposesDemotion: false, overrideReasons: [], topReasonShare: null })],
};

describe('isQuieter (HIS-168)', () => {
  it('accepts a lower severity', () => {
    expect(isQuieter('Significant', true, 'Monitor', true)).toBe(true);
    expect(isQuieter('Contraindicated', false, 'Informational', false)).toBe(true);
  });

  it('accepts dropping the interruption at the same severity', () => {
    expect(isQuieter('Significant', true, 'Significant', false)).toBe(true);
  });

  it('refuses anything that is not actually quieter', () => {
    // A "demotion" that raises the severity, or that adds an interruption, is not a demotion -- and the
    // aggregate refuses it, so offering it would mean a round trip to be told no.
    expect(isQuieter('Monitor', false, 'Significant', false)).toBe(false);
    expect(isQuieter('Significant', false, 'Significant', true)).toBe(false);
    expect(isQuieter('Significant', false, 'Significant', false)).toBe(false);
  });
});

describe('isoDate (HIS-168)', () => {
  it('keeps the local date instead of shifting it to UTC', () => {
    // An override rate read over "this month" must not quietly start on the last day of the last one.
    expect(isoDate(new Date(2026, 4, 1, 0, 30))).toBe('2026-05-01');
    expect(isoDate(null)).toBeNull();
  });
});

describe('AlertFatiguePage (HIS-168)', () => {
  const cdsService = {
    alertFatigue: jest.fn(() => of(report)),
    demotions: jest.fn(() => of([proposal()])),
    proposeDemotion: jest.fn(() => of('new-proposal')),
    decideDemotion: jest.fn(() => of(undefined)),
  };

  const currentUser = { userId: 'someone-else' };

  async function setup(): Promise<void> {
    cdsService.alertFatigue.mockClear();
    cdsService.demotions.mockClear();
    cdsService.proposeDemotion.mockClear();
    cdsService.decideDemotion.mockClear();

    await TestBed.configureTestingModule({
      imports: [AlertFatiguePage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: CdsService, useValue: cdsService },
        { provide: AuthService, useValue: { currentUser: () => currentUser } },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: ToastService, useValue: { error: jest.fn(), success: jest.fn() } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    })
      .overrideComponent(AlertFatiguePage, { set: { template: '', imports: [] } })
      .compileComponents();
  }

  beforeEach(async () => {
    currentUser.userId = 'someone-else';
    await setup();
  });

  it('consumes the rollup and the proposal list on open', () => {
    TestBed.createComponent(AlertFatiguePage);

    expect(cdsService.alertFatigue).toHaveBeenCalled();
    // Undecided-only by default: the list exists to be acted on, and a settled proposal needs nothing.
    expect(cdsService.demotions).toHaveBeenCalledWith(true);
  });

  it('keeps "no data" distinct from an override rate of zero', () => {
    // The distinction the backend went to trouble to make: a rule nobody has triggered is not a rule
    // nobody minds. Collapsing the two would make every unused rule a demotion candidate.
    const fixture = TestBed.createComponent(AlertFatiguePage);
    const component = fixture.componentInstance as unknown as { report: () => AlertFatigueReport | null };

    const rows = component.report()?.rows ?? [];

    expect(rows[1].overrideRate).toBeNull();
    expect(rows[1].hasData).toBe(false);
    expect(rows[1].proposesDemotion).toBe(false);
  });

  it('opens the proposal form on an option that is actually quieter than what is in force', () => {
    // Opening on the current setting would offer a proposal the server must refuse, and the person would
    // learn that only after submitting.
    const fixture = TestBed.createComponent(AlertFatiguePage);
    const component = fixture.componentInstance as unknown as {
      openPropose: (row: RuleFatigueRow) => void;
      proposalIsQuieter: () => boolean;
    };

    component.openPropose(row());

    expect(component.proposalIsQuieter()).toBe(true);
  });

  it('sends no evidence with a proposal, because the server re-measures it', () => {
    // A proposal whose numbers came from a form is a proposal whose numbers can be typed.
    const fixture = TestBed.createComponent(AlertFatiguePage);
    const component = fixture.componentInstance as unknown as {
      openPropose: (row: RuleFatigueRow) => void;
      propose: () => void;
    };

    component.openPropose(row());
    component.propose();

    const sent = cdsService.proposeDemotion.mock.calls[0][0] as Record<string, unknown>;

    expect(Object.keys(sent).sort()).toEqual(
      ['facilityId', 'fromDate', 'kind', 'proposedInterruptive', 'proposedSeverity', 'toDate'].sort(),
    );
    expect(sent['fireCount']).toBeUndefined();
    expect(sent['overrideRate']).toBeUndefined();
  });

  it('warns when the decider is the proposer, and still allows the decision', async () => {
    // THE maker-checker surface, and the shape of it matters. The backend records the two separately but
    // CdsDemotionProposal.Decide does NOT refuse a self-decision -- it checks only that the proposal is
    // open, that a decider is named and that notes were given. Blocking here would be a rule this page
    // invented, invisible to every other caller of the same endpoint.
    currentUser.userId = 'lead-1';
    await setup();

    const fixture = TestBed.createComponent(AlertFatiguePage);
    const component = fixture.componentInstance as unknown as {
      openDecide: (proposal: CdsDemotionProposal) => void;
      decidingOwnProposal: () => boolean;
      decisionNotes: { set: (value: string) => void };
      decide: (accept: boolean) => void;
    };

    component.openDecide(proposal());

    expect(component.decidingOwnProposal()).toBe(true);

    component.decisionNotes.set('Reviewed the override reasons; agreed.');
    component.decide(true);

    expect(cdsService.decideDemotion).toHaveBeenCalledWith(
      'proposal-1',
      true,
      'Reviewed the override reasons; agreed.',
    );
  });

  it('does not warn when somebody else proposed it', () => {
    const fixture = TestBed.createComponent(AlertFatiguePage);
    const component = fixture.componentInstance as unknown as {
      openDecide: (proposal: CdsDemotionProposal) => void;
      decidingOwnProposal: () => boolean;
    };

    component.openDecide(proposal());

    expect(component.decidingOwnProposal()).toBe(false);
  });

  it('re-reads the rollup after an acceptance, because a new rule version was cut', () => {
    const fixture = TestBed.createComponent(AlertFatiguePage);
    const component = fixture.componentInstance as unknown as {
      openDecide: (proposal: CdsDemotionProposal) => void;
      decisionNotes: { set: (value: string) => void };
      decide: (accept: boolean) => void;
    };

    expect(cdsService.alertFatigue).toHaveBeenCalledTimes(1);

    component.openDecide(proposal());
    component.decisionNotes.set('Agreed.');
    component.decide(true);

    // The "shown as" column is stale the moment a demotion is accepted.
    expect(cdsService.alertFatigue).toHaveBeenCalledTimes(2);
  });

  it('does not re-read the rollup after a decline, because nothing changed', () => {
    const fixture = TestBed.createComponent(AlertFatiguePage);
    const component = fixture.componentInstance as unknown as {
      openDecide: (proposal: CdsDemotionProposal) => void;
      decisionNotes: { set: (value: string) => void };
      decide: (accept: boolean) => void;
    };

    component.openDecide(proposal());
    component.decisionNotes.set('Kept as is: the overrides are appropriate but the alert is still wanted.');
    component.decide(false);

    expect(cdsService.alertFatigue).toHaveBeenCalledTimes(1);
  });

  it('refuses to send a decision with no reason, which the server requires for both answers', () => {
    const fixture = TestBed.createComponent(AlertFatiguePage);
    const component = fixture.componentInstance as unknown as {
      openDecide: (proposal: CdsDemotionProposal) => void;
      decide: (accept: boolean) => void;
    };

    component.openDecide(proposal());
    component.decide(true);

    expect(cdsService.decideDemotion).not.toHaveBeenCalled();
  });
});
