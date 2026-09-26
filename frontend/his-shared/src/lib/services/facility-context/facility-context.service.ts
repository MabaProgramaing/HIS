import { Injectable, computed, inject, signal } from '@angular/core';
import { catchError, of, shareReplay, type Observable } from 'rxjs';
import { ApiClient } from '../../http/api-client.service';
import { AuthService } from '../../auth/auth.service';
import { PermissionService } from '../permission/permission.service';

export interface FacilityOption {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
}

/** The permission that lets a caller look across facilities in inventory; the backend gates the same way. */
export const INVENTORY_CROSS_FACILITY_PERMISSION = 'inventory:reports:cross-facility:read';

const STORAGE_PREFIX = 'gl-facility-context:';

/**
 * The facility a cross-facility user is working in right now, or null for "all". Chosen once in the
 * module shell, remembered per user in localStorage, and carried to the API by
 * `facilityContextInterceptor` as `facilityId` on inventory GETs -- so every list, report and badge
 * follows it without each page knowing the context exists.
 *
 * A user without the cross-facility permission has no choice to make: the backend scopes them to
 * their own facility whatever the client sends, so for them the context is always null and the shell
 * shows a chip instead of a selector.
 */
@Injectable({ providedIn: 'root' })
export class FacilityContextService {
  private readonly apiClient = inject(ApiClient);
  private readonly authService = inject(AuthService);
  private readonly permissionService = inject(PermissionService);

  private readonly _facilityId = signal<string | null>(this.restore());
  private facilities$?: Observable<FacilityOption[]>;

  /** The chosen facility id, or null for every facility. */
  readonly facilityId = this._facilityId.asReadonly();

  /** Whether the current user may choose at all. */
  readonly canChoose = computed(() => this.permissionService.hasPermission(INVENTORY_CROSS_FACILITY_PERMISSION));

  setFacility(facilityId: string | null): void {
    if (!this.canChoose()) {
      facilityId = null;
    }

    this._facilityId.set(facilityId);

    try {
      const key = this.storageKey();

      if (facilityId) {
        localStorage.setItem(key, facilityId);
      } else {
        localStorage.removeItem(key);
      }
    } catch {
      // localStorage unavailable (private browsing) -- the choice still holds for this session.
    }
  }

  /** The facilities on offer, fetched once; empty when the user may not choose or the call fails. */
  facilities(): Observable<FacilityOption[]> {
    if (!this.canChoose()) {
      return of([]);
    }

    this.facilities$ ??= this.apiClient.get<FacilityOption[]>('/inventory/facilities').pipe(
      catchError(() => of<FacilityOption[]>([])),
      shareReplay(1),
    );

    return this.facilities$;
  }

  private storageKey(): string {
    return STORAGE_PREFIX + (this.authService.currentUser()?.userId ?? 'anonymous');
  }

  private restore(): string | null {
    try {
      return localStorage.getItem(this.storageKey());
    } catch {
      return null;
    }
  }
}
