import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AuthService } from '../../auth/auth.service';
import { ApiConfigService } from '../../config/api-config.service';
import type { CurrentUser } from '../../models/current-user.model';
import { facilityContextInterceptor } from './facility-context.interceptor';
import { FacilityContextService, INVENTORY_CROSS_FACILITY_PERMISSION } from './facility-context.service';

/**
 * The contract that lets every inventory page ignore the facility context: choosing a site adds
 * `facilityId` to inventory GETs and nothing else, an explicit one on a request wins, "all" sends
 * nothing, and a user who may not choose never has a context at all.
 */
describe('FacilityContext', () => {
  const chooser: CurrentUser = { userId: 'u1', username: 'alice', moduleAccess: ['module:inventory'], permissions: [INVENTORY_CROSS_FACILITY_PERMISSION] };
  const restricted: CurrentUser = { userId: 'u2', username: 'bob', moduleAccess: ['module:inventory'], permissions: ['inventory:items:read'] };

  function setUp(user: CurrentUser, options: { keepStorage?: boolean } = {}) {
    if (!options.keepStorage) {
      localStorage.clear();
    }

    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([facilityContextInterceptor])),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { currentUser: signal(user) } },
        { provide: ApiConfigService, useValue: { apiBaseUrl: 'http://api.test/api/v1' } },
      ],
    });

    return {
      service: TestBed.inject(FacilityContextService),
      http: TestBed.inject(HttpClient),
      backend: TestBed.inject(HttpTestingController),
    };
  }

  it('adds the chosen facility to inventory GETs and to nothing else', () => {
    const { service, http, backend } = setUp(chooser);
    service.setFacility('fac-1');

    http.get('http://api.test/api/v1/inventory/purchase-orders').subscribe();
    http.post('http://api.test/api/v1/inventory/purchase-orders', {}).subscribe();
    http.get('http://api.test/api/v1/hr/employees').subscribe();

    expect(backend.expectOne((r) => r.method === 'GET' && r.url.includes('/inventory/')).request.params.get('facilityId')).toBe('fac-1');
    expect(backend.expectOne((r) => r.method === 'POST').request.params.has('facilityId')).toBe(false);
    expect(backend.expectOne((r) => r.url.includes('/hr/')).request.params.has('facilityId')).toBe(false);
  });

  it('leaves a facility the request already names alone', () => {
    const { service, http, backend } = setUp(chooser);
    service.setFacility('fac-1');

    http.get('http://api.test/api/v1/inventory/reports/stock-valuation', { params: { facilityId: 'fac-9' } }).subscribe();

    expect(backend.expectOne(() => true).request.params.get('facilityId')).toBe('fac-9');
  });

  it('sends nothing for "all", which is exactly today\'s behaviour', () => {
    const { service, http, backend } = setUp(chooser);
    service.setFacility('fac-1');
    service.setFacility(null);

    http.get('http://api.test/api/v1/inventory/items').subscribe();

    expect(backend.expectOne(() => true).request.params.has('facilityId')).toBe(false);
  });

  it('remembers the choice per user', () => {
    const first = setUp(chooser);
    first.service.setFacility('fac-1');

    // A new injector for the same user restores it; another user does not inherit it.
    expect(setUp(chooser, { keepStorage: true }).service.facilityId()).toBe('fac-1');
    expect(setUp({ ...chooser, userId: 'u9' }, { keepStorage: true }).service.facilityId()).toBeNull();
  });

  it('gives a user without the cross-facility permission no context to set', () => {
    const { service, http, backend } = setUp(restricted);
    service.setFacility('fac-1');

    expect(service.canChoose()).toBe(false);
    expect(service.facilityId()).toBeNull();

    http.get('http://api.test/api/v1/inventory/items').subscribe();
    expect(backend.expectOne(() => true).request.params.has('facilityId')).toBe(false);

    service.facilities().subscribe((list) => expect(list).toEqual([]));
    backend.expectNone((r) => r.url.includes('/inventory/facilities'));
  });
});
