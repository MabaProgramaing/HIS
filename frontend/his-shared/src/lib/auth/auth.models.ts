import type { CurrentUser } from '../models/current-user.model';

export interface AuthTokensResponse {
  userId: string;
  username: string;
  moduleAccess: readonly string[];
  accessToken: string;
  accessTokenExpiresAt: string;
}

export interface MfaChallengeResponse {
  requiresMfa: true;
  mfaChallengeToken: string;
}

/** The backend returns one shape or the other -- a successful login has no `requiresMfa` key at all. */
export type LoginResponse = AuthTokensResponse | MfaChallengeResponse;

export function isMfaChallenge(response: LoginResponse): response is MfaChallengeResponse {
  return 'requiresMfa' in response;
}

export type LoginResult =
  | { status: 'authenticated'; user: CurrentUser }
  | { status: 'mfa-required'; mfaChallengeToken: string };

export interface AuthSession {
  user: CurrentUser;
  accessToken: string;
  accessTokenExpiresAt: number;
}

export interface MfaSetupResponse {
  secret: string;
  provisioningUri: string;
}

export interface EnableMfaResponse {
  recoveryCodes: readonly string[];
}
