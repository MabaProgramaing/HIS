import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AuthService } from '../../auth/auth.service';
import { PermissionService } from './permission.service';
import type { CurrentUser } from '../../models/current-user.model';

describe('PermissionService', () => {
  function create(currentUser: CurrentUser | null): PermissionService {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [{ provide: AuthService, useValue: { currentUser: signal(currentUser) } }],
    });
    return TestBed.inject(PermissionService);
  }

  it('returns true only for permission codes present on the current user', () => {
    const service = create({
      userId: 'u1',
      username: 'alice',
      moduleAccess: ['module:inventory'],
      permissions: ['inventory:items:read', 'inventory:items:write'],
    });

    expect(service.hasPermission('inventory:items:read')).toBe(true);
    expect(service.hasPermission('inventory:items:write')).toBe(true);
    expect(service.hasPermission('inventory:items:delete')).toBe(false);
  });

  it('returns false for every permission when there is no logged-in user, without throwing', () => {
    const service = create(null);

    expect(() => service.hasPermission('inventory:items:read')).not.toThrow();
    expect(service.hasPermission('inventory:items:read')).toBe(false);
    expect(service.permissions().size).toBe(0);
  });
});
