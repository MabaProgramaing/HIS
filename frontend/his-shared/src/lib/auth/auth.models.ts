import type { CurrentUser } from '../models/current-user.model';

export interface LoginResponse {
  userId: string;
  username: string;
  moduleAccess: readonly string[];
  accessToken: string;
  accessTokenExpiresAt: string;
}

export interface AuthSession {
  user: CurrentUser;
  accessToken: string;
  accessTokenExpiresAt: number;
}
