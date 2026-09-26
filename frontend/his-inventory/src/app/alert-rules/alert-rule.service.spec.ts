import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ApiConfigService } from '@greenland/his-shared';
import { AlertRuleService } from './alert-rule.service';

/** The five calls behind the rules page, with the query strings and bodies the API expects. */
describe('AlertRuleService', () => {
  let service: AlertRuleService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ApiConfigService, useValue: { apiBaseUrl: 'http://api.test/api/v1' } },
      ],
    });
    service = TestBed.inject(AlertRuleService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('lists rules, narrowed by event when asked', () => {
    service.list('Inventory.Stock.LowDetected.v1', false).subscribe();

    const request = http.expectOne((r) => r.url === 'http://api.test/api/v1/inventory/alert-rules');
    expect(request.request.params.get('eventType')).toBe('Inventory.Stock.LowDetected.v1');
    expect(request.request.params.get('includeInactive')).toBe('false');
    request.flush([]);
  });

  it('reads the catalog from its own endpoint', () => {
    service.catalog().subscribe();

    http.expectOne('http://api.test/api/v1/inventory/alert-rules/catalog').flush({ eventTypes: [], roles: [], facilities: [] });
  });

  it('creates with an idempotency key, toggles active, and deletes', () => {
    service.create({ eventType: 'Inventory.Stock.LowDetected.v1', recipientRoleId: 'role-1', facilityId: null }, 'key-1').subscribe();
    const create = http.expectOne('http://api.test/api/v1/inventory/alert-rules');
    expect(create.request.method).toBe('POST');
    expect(create.request.headers.get('Idempotency-Key')).toBe('key-1');
    expect(create.request.body).toEqual({ eventType: 'Inventory.Stock.LowDetected.v1', recipientRoleId: 'role-1', facilityId: null });
    create.flush({ id: 'rule-1' });

    service.setActive('rule-1', false).subscribe();
    const toggle = http.expectOne('http://api.test/api/v1/inventory/alert-rules/rule-1/active');
    expect(toggle.request.body).toEqual({ isActive: false });
    toggle.flush(null);

    service.delete('rule-1').subscribe();
    expect(http.expectOne('http://api.test/api/v1/inventory/alert-rules/rule-1').request.method).toBe('DELETE');
  });
});
