import { Injectable, computed, inject } from '@angular/core';
import { AuthService } from '../../auth/auth.service';

/**
 * Client-side permission awareness for gating UI affordances (buttons, menu items, etc.) based on
 * the current user's permission set -- the same codes the backend's `IRequirePermission` pipeline
 * enforces server-side. This is a UX convenience only: the server remains the source of truth and
 * re-checks every request, so a mismatch here only ever costs a click, never a security bypass.
 *
 * Reads permissions from `AuthService.currentUser().permissions`, which is already decoded fresh
 * from the access token on every login, MFA completion, passkey login, and silent/proactive
 * refresh (see `AuthService.applySession` / `toSession`). Because `currentUser` is a signal, this
 * service re-derives its permission set automatically whenever that token-driven data changes --
 * no separate refresh hook or caching layer is needed here.
 *
 * Template usage (this codebase's `@if` idiom, no structural directive):
 *   @if (permissionService.hasPermission('inventory:items:write')) { <gl-button>Edit</gl-button> }
 */
@Injectable({ providedIn: 'root' })
export class PermissionService {
  private readonly authService = inject(AuthService);

  /** Full permission set for the current user, or an empty set if not logged in. */
  readonly permissions = computed<ReadonlySet<string>>(() => new Set(this.authService.currentUser()?.permissions ?? []));

  /** Returns false (never throws) when there is no logged-in user or the code is absent. */
  hasPermission(code: string): boolean {
    return this.permissions().has(code);
  }
}
