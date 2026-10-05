import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { AuthService, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { LocationService } from '../locations/location.service';
import { ProductService } from '../products/product.service';
import { QueueService } from '../queue/queue.service';
import { CaseSupply } from './case-supply.models';
import { CaseSupplyPage } from './case-supply.page';
import { CaseSupplyService } from './case-supply.service';

function supply(overrides: Partial<CaseSupply> = {}): CaseSupply {
  return {
    id: 'cs-1',
    surgeryCaseId: 'case-1',
    pharmacyLocationId: 'loc-1',
    locationName: 'Theatre store',
    status: 'Open',
    openedAt: '2026-10-05T07:00:00Z',
    openedByUserId: 'opener',
    openedByName: 'Opener',
    reconciledAt: null,
    countedByUserId: null,
    countedByName: null,
    witnessUserId: null,
    witnessName: null,
    closedAt: null,
    hasControlledLine: true,
    unexplainedVarianceCount: 0,
    notes: null,
    lines: [],
    givenButNotIssued: [],
    ...overrides,
  };
}

type Internals = {
  notOpened(): boolean;
  openLocationId: { set(v: string | null): void };
  openSupply(): void;
  supply(): CaseSupply | null;
  witness: { set(v: { id: string; name: string; username: string } | null): void };
  canReconcile(): boolean;
  reconcile(): void;
  searchStaff(event: { query: string }): void;
  staff(): { id: string }[];
  onIssueProduct(v: unknown): void;
  issueQuantity: { set(v: number | null): void };
  issue(): void;
};

describe('CaseSupplyPage (spec §14; HIS-126)', () => {
  const service = { forCase: jest.fn(), open: jest.fn(), issue: jest.fn(), reconcile: jest.fn(), account: jest.fn(), close: jest.fn() };

  function create(): Internals {
    TestBed.configureTestingModule({
      imports: [CaseSupplyPage],
      providers: [
        provideRouter([]),
        { provide: CaseSupplyService, useValue: service },
        {
          provide: QueueService,
          useValue: {
            searchStaff: () => of([{ id: 'me', name: 'Me', username: 'me' }, { id: 'nurse', name: 'Nurse', username: 'n' }]),
            dispensableLots: () => of([{ stockLotId: 'lot-1', lotNumber: 'L1', expiryDate: null, availableQuantity: 5, isFefoSuggestion: true }]),
          },
        },
        { provide: LocationService, useValue: { list: () => of([{ id: 'loc-1', nameEn: 'Theatre store' }]) } },
        { provide: ProductService, useValue: { list: () => of([]) } },
        { provide: AuthService, useValue: { currentUser: () => ({ userId: 'me' }) } },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: ToastService, useValue: { success: jest.fn(), error: jest.fn() } },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ surgeryCaseId: 'case-1' }) } } },
        { provide: TranslateService, useValue: { instant: (k: string) => k, get: (k: string) => of(k), onLangChange: of() } },
      ],
    });
    TestBed.overrideComponent(CaseSupplyPage, { set: { template: '', imports: [] } });
    return TestBed.createComponent(CaseSupplyPage).componentInstance as unknown as Internals;
  }

  beforeEach(() => {
    Object.values(service).forEach((fn) => fn.mockReset());
  });

  it('offers to open a record for a case nobody has supplied yet, then reads it', () => {
    service.forCase.mockReturnValueOnce(throwError(() => ({ title: 'CaseSupply.NotFound', message: 'This case has no supply record.' })));
    service.forCase.mockReturnValue(of(supply()));
    service.open.mockReturnValue(of({ id: 'cs-1' }));
    const page = create();

    expect(page.notOpened()).toBe(true);
    page.openLocationId.set('loc-1');
    page.openSupply();

    expect(service.open).toHaveBeenCalledWith('case-1', 'loc-1', null);
    expect(page.supply()?.id).toBe('cs-1');
    expect(page.notOpened()).toBe(false);
  });

  it('issues a product with the FEFO lot of the supplying store', () => {
    service.forCase.mockReturnValue(of(supply()));
    service.issue.mockReturnValue(of({ id: 'line-1' }));
    const page = create();

    page.onIssueProduct({ id: 'prod-1', brandNameEn: 'Fentanyl' });
    page.issueQuantity.set(3);
    page.issue();

    expect(service.issue).toHaveBeenCalledWith('cs-1', 'prod-1', 3, 'lot-1');
  });

  it('records the person signed in as the one counting, never the opener, and never offers them as witness', () => {
    service.forCase.mockReturnValue(of(supply()));
    service.reconcile.mockReturnValue(of(undefined));
    const page = create();

    page.searchStaff({ query: 'n' });
    expect(page.staff().map((s) => s.id)).toEqual(['nurse']);

    page.witness.set({ id: 'me', name: 'Me', username: 'me' });
    expect(page.canReconcile()).toBe(false);

    page.witness.set({ id: 'nurse', name: 'Nurse', username: 'n' });
    expect(page.canReconcile()).toBe(true);
    page.reconcile();

    expect(service.reconcile).toHaveBeenCalledWith('cs-1', 'me', 'nurse');
  });
});
