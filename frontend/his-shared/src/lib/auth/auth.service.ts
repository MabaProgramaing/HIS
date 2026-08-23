import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient, HttpContext } from '@angular/common/http';
import { Observable, catchError, map, of, shareReplay, tap } from 'rxjs';
import { ApiConfigService } from '../config/api-config.service';
import { AuthBroadcastService } from './auth-broadcast.service';
import { SKIP_AUTH } from './auth.tokens';
import { readCookie } from './cookie.util';
import { getPermissionsFromToken } from './jwt.util';
import { isMfaChallenge, type AuthSession, type AuthTokensResponse, type LoginResponse, type LoginResult } from './auth.models';
import type { CurrentUser } from '../models/current-user.model';

const CSRF_COOKIE_NAME = 'XSRF-TOKEN';
const CSRF_HEADER_NAME = 'X-XSRF-TOKEN';
/** Refresh this many ms before the access token actually expires. */
const PROACTIVE_REFRESH_SKEW_MS = 60_000;

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly apiConfig = inject(ApiConfigService);
  private readonly broadcast = inject(AuthBroadcastService);

  private readonly _currentUser = signal<CurrentUser | null>(null);
  private readonly _accessToken = signal<string | null>(null);
  private readonly _bootstrapped = signal(false);

  private refreshInFlight$: Observable<CurrentUser | null> | null = null;
  private refreshTimer: ReturnType<typeof setTimeout> | undefined;

  readonly currentUser = this._currentUser.asReadonly();
  readonly isAuthenticated = computed(() => this._currentUser() !== null);
  readonly bootstrapped = this._bootstrapped.asReadonly();

  constructor() {
    this.broadcast.onMessage.subscribe((message) => {
      if (message.type === 'logout' && this._currentUser() !== null) {
        this.clearSession();
        this.redirectToLogin();
      }
    });
  }

  /** Returns the current access token synchronously, for the auth interceptor. */
  get accessTokenSnapshot(): string | null {
    return this._accessToken();
  }

  /**
   * Attempts to restore a session from the shared refresh-token cookie. Routes through the same
   * in-flight dedup as ensureFreshToken() -- authGuard and permissionGuard both call this on the
   * same navigation, and without sharing one HTTP call, the second refresh would arrive after the
   * first already rotated the token server-side and get rejected as reuse of a stale token.
   */
  bootstrap(): Observable<CurrentUser | null> {
    return this.ensureFreshToken().pipe(tap(() => this._bootstrapped.set(true)));
  }

  /** Either completes the session directly, or returns an MFA challenge for the caller to resolve via verifyMfa(). */
  login(username: string, password: string): Observable<LoginResult> {
    return this.http
      .post<LoginResponse>(
        `${this.apiConfig.apiBaseUrl}/auth/login`,
        { username, password },
        { withCredentials: true, context: new HttpContext().set(SKIP_AUTH, true) },
      )
      .pipe(
        map((response): LoginResult => {
          if (isMfaChallenge(response)) {
            return { status: 'mfa-required', mfaChallengeToken: response.mfaChallengeToken };
          }

          const session = this.toSession(response);
          this.applySession(session);
          this.broadcast.postLogin(session.user.userId);
          return { status: 'authenticated', user: session.user };
        }),
      );
  }

  /** Completes a login that was paused for MFA -- same session-completion path as a normal login. */
  verifyMfa(mfaChallengeToken: string, code: string): Observable<CurrentUser> {
    return this.http
      .post<AuthTokensResponse>(
        `${this.apiConfig.apiBaseUrl}/auth/mfa/verify`,
        { mfaChallengeToken, code },
        { withCredentials: true, context: new HttpContext().set(SKIP_AUTH, true) },
      )
      .pipe(
        map((response) => this.toSession(response)),
        tap((session) => {
          this.applySession(session);
          this.broadcast.postLogin(session.user.userId);
        }),
        map((session) => session.user),
      );
  }

  /** Fetches the assertion challenge for a passkey login -- unauthenticated, same as login() itself. */
  beginPasskeyLogin(username: string): Observable<{ challengeToken: string; optionsJson: string }> {
    return this.http.post<{ challengeToken: string; optionsJson: string }>(
      `${this.apiConfig.apiBaseUrl}/auth/passkeys/login/begin`,
      { username },
      { withCredentials: true, context: new HttpContext().set(SKIP_AUTH, true) },
    );
  }

  /** Completes a passkey login -- same session-completion path as a normal login. */
  completePasskeyLogin(challengeToken: string, assertionResponseJson: string): Observable<CurrentUser> {
    return this.http
      .post<AuthTokensResponse>(
        `${this.apiConfig.apiBaseUrl}/auth/passkeys/login/complete`,
        { challengeToken, assertionResponseJson },
        { withCredentials: true, context: new HttpContext().set(SKIP_AUTH, true) },
      )
      .pipe(
        map((response) => this.toSession(response)),
        tap((session) => {
          this.applySession(session);
          this.broadcast.postLogin(session.user.userId);
        }),
        map((session) => session.user),
      );
  }

  logout(): Observable<void> {
    const csrfToken = readCookie(CSRF_COOKIE_NAME);

    return this.http
      .post<void>(
        `${this.apiConfig.apiBaseUrl}/auth/logout`,
        {},
        {
          withCredentials: true,
          headers: csrfToken ? { [CSRF_HEADER_NAME]: csrfToken } : {},
          context: new HttpContext().set(SKIP_AUTH, true),
        },
      )
      .pipe(
        catchError(() => of(void 0)),
        tap(() => {
          this.clearSession();
          this.broadcast.postLogout();
        }),
      );
  }

  /** Shared by proactive refresh and the 401 interceptor -- concurrent callers get one HTTP call. */
  ensureFreshToken(): Observable<CurrentUser | null> {
    if (this.refreshInFlight$) {
      return this.refreshInFlight$;
    }

    const request$ = this.silentRefresh().pipe(
      tap(() => {
        this.refreshInFlight$ = null;
      }),
      shareReplay(1),
    );

    this.refreshInFlight$ = request$;
    return request$;
  }

  redirectToLogin(): void {
    const returnUrl = encodeURIComponent(window.location.href);
    window.location.href = `${this.apiConfig.shellUrl}/login?returnUrl=${returnUrl}`;
  }

  private silentRefresh(): Observable<CurrentUser | null> {
    const csrfToken = readCookie(CSRF_COOKIE_NAME);

    return this.http
      .post<AuthTokensResponse>(
        `${this.apiConfig.apiBaseUrl}/auth/refresh`,
        {},
        {
          withCredentials: true,
          headers: csrfToken ? { [CSRF_HEADER_NAME]: csrfToken } : {},
          context: new HttpContext().set(SKIP_AUTH, true),
        },
      )
      .pipe(
        map((response) => this.toSession(response)),
        tap((session) => this.applySession(session)),
        map((session) => session.user),
        catchError(() => {
          this.clearSession();
          return of(null);
        }),
      );
  }

  private applySession(session: AuthSession): void {
    this._currentUser.set(session.user);
    this._accessToken.set(session.accessToken);
    this.scheduleProactiveRefresh(session.accessTokenExpiresAt);
  }

  private clearSession(): void {
    this._currentUser.set(null);
    this._accessToken.set(null);
    clearTimeout(this.refreshTimer);
  }

  private scheduleProactiveRefresh(expiresAtMs: number): void {
    clearTimeout(this.refreshTimer);

    const delay = Math.max(expiresAtMs - Date.now() - PROACTIVE_REFRESH_SKEW_MS, 0);

    this.refreshTimer = setTimeout(() => {
      this.ensureFreshToken().subscribe();
    }, delay);
  }

  private toSession(response: AuthTokensResponse): AuthSession {
    return {
      user: {
        userId: response.userId,
        username: response.username,
        moduleAccess: response.moduleAccess,
        permissions: getPermissionsFromToken(response.accessToken),
      },
      accessToken: response.accessToken,
      accessTokenExpiresAt: new Date(response.accessTokenExpiresAt).getTime(),
    };
  }
}
