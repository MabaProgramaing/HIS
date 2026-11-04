import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { GREENLAND_APP_CONFIG, PermissionService, type GreenLandAppConfig } from '@greenland/his-shared';
import { MessageService } from 'primeng/api';
import { provideTranslateService } from '@ngx-translate/core';
import { Dispense } from './queue.models';
import { ReviewDispenseHistoryComponent } from './review-dispense-history.component';

const testConfig: GreenLandAppConfig = {
  apiBaseUrl: 'http://localhost:5080/api/v1',
  shellUrl: 'http://localhost:4200',
  moduleCode: 'test',
  production: false,
};

function dispense(overrides: Partial<Dispense> = {}): Dispense {
  return {
    id: 'disp-1',
    number: 'D-0001',
    status: 'Finalized',
    dispensedByName: 'Sara',
    deliveredAt: null,
    reversedByName: null,
    reversalReason: null,
    reversalWitnessName: null,
    stockCommitError: null,
    stockIssueAttemptCount: 0,
    lines: [
      { quantity: 2, lotNumber: 'LOT-A' },
      { quantity: 3, lotNumber: null },
    ],
    ...overrides,
  } as unknown as Dispense;
}

/**
 * The table raises events and the page still does the work, so the failure this guards against is a
 * button wired to the wrong handler -- reverse firing a return, say, which no type would catch
 * because both take a Dispense. Every action is therefore named with the row it emits.
 */
describe('ReviewDispenseHistoryComponent', () => {
  let permissions: Set<string>;

  function create(rows: Dispense[] = [dispense()]) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: GREENLAND_APP_CONFIG, useValue: testConfig },
        MessageService,
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: PermissionService, useValue: { hasPermission: (code: string) => permissions.has(code) } },
      ],
    });

    const fixture = TestBed.createComponent(ReviewDispenseHistoryComponent);
    fixture.componentRef.setInput('dispenses', rows);
    fixture.detectChanges();
    return fixture;
  }

  function buttonLabelled(fixture: ReturnType<typeof create>, label: string) {
    return fixture.debugElement.query(By.css(`p-button[aria-label="${label}"]`)) ?? undefined;
  }

  /** `gl-data-table`'s row-action handler calls `stopPropagation` before the row-click output. */
  function click(button: ReturnType<typeof buttonLabelled>) {
    button?.triggerEventHandler('onClick', { stopPropagation: jest.fn() });
  }

  beforeEach(() => {
    permissions = new Set([
      'pharmacy:dispensing:dispense',
      'pharmacy:dispensing:deliver',
      'pharmacy:returns:record',
      'pharmacy:dispense:reverse',
      'pharmacy:dispense:label',
    ]);
  });

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  it('totals the quantity across the lines and lists their lots', () => {
    const text = (create().nativeElement as HTMLElement).textContent ?? '';

    expect(text).toContain('D-0001');
    expect(text).toContain('5');
    expect(text).toContain('LOT-A');
    // A line with no lot shows a dash rather than disappearing from the summary.
    expect(text).toContain('—');
  });

  it('raises each action against the row it was clicked on', () => {
    const row = dispense({ status: 'StockIssuePending', stockCommitError: 'no stock' });
    const fixture = create([row]);

    const seen: string[] = [];
    fixture.componentInstance.retryStockIssue.subscribe((d) => seen.push(`retry:${d.id}`));
    fixture.componentInstance.markDelivered.subscribe((d) => seen.push(`deliver:${d.id}`));
    fixture.componentInstance.recordReturn.subscribe((d) => seen.push(`return:${d.id}`));
    fixture.componentInstance.reverse.subscribe((d) => seen.push(`reverse:${d.id}`));

    click(buttonLabelled(fixture, 'review.retryStockIssue'));
    click(buttonLabelled(fixture, 'fulfilment.markDelivered'));
    click(buttonLabelled(fixture, 'returns.record'));

    expect(seen).toEqual(['retry:disp-1', 'deliver:disp-1', 'return:disp-1']);
  });

  it('offers a reversal only for a dispense the server would accept one for', () => {
    // StockIssuePending is not finalized, so reversing it is not a thing that can happen.
    const pending = create([dispense({ status: 'StockIssuePending' })]);
    expect(buttonLabelled(pending, 'reversal.action')).toBeUndefined();

    TestBed.resetTestingModule();

    const finalized = create([dispense({ status: 'Finalized' })]);
    const seen: string[] = [];
    finalized.componentInstance.reverse.subscribe((d) => seen.push(d.id));
    click(buttonLabelled(finalized, 'reversal.action'));

    expect(seen).toEqual(['disp-1']);
  });

  it('shows who reversed a dispense and why, instead of a bare status', () => {
    const text =
      (
        create([
          dispense({ status: 'Reversed', reversedByName: 'Sara', reversalReason: 'Wrong patient' }),
        ]).nativeElement as HTMLElement
      ).textContent ?? '';

    expect(text).toContain('reversal.statusTag');
  });

  it('offers no action a user lacks the permission for', () => {
    permissions = new Set();
    const fixture = create([dispense({ status: 'StockIssuePending' })]);

    for (const label of ['review.retryStockIssue', 'fulfilment.markDelivered', 'returns.record', 'reversal.action', 'labels.print']) {
      expect(buttonLabelled(fixture, label)).toBeUndefined();
    }
  });

  it('does not offer delivery for something already delivered', () => {
    const fixture = create([dispense({ deliveredAt: '2026-03-01T10:00:00Z' })]);

    expect(buttonLabelled(fixture, 'fulfilment.markDelivered')).toBeUndefined();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('fulfilment.delivered');
  });

  it('blocks a second retry while the page is already retrying', () => {
    const fixture = create([dispense({ status: 'StockIssuePending' })]);
    fixture.componentRef.setInput('retryingIssue', true);
    fixture.detectChanges();

    const button = buttonLabelled(fixture, 'review.retryStockIssue');
    // PrimeNG 22 declares disabled as a signal input, so the value is behind a call.
    expect(button?.componentInstance.disabled()).toBe(true);
  });
});
