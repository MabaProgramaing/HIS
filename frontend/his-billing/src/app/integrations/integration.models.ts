export type ApiKeyStatus = 'Active' | 'Revoked' | 'Expired';

/** Never carries a secret or a hash -- only what a person needs to recognise and manage a key (spec §99). */
export interface ApiKeySummary {
  id: string;
  keyPrefix: string;
  label: string | null;
  issuedAt: string;
  expiresAt: string | null;
  revokedAt: string | null;
  revokedReason: string | null;
  lastUsedAt: string | null;
  status: ApiKeyStatus;
}

export interface ClientApplication {
  id: string;
  name: string;
  description: string | null;
  isActive: boolean;
  scopes: string[];
  keys: ApiKeySummary[];
  /** Canonical CIDR ranges the application may call from; empty means from anywhere. */
  allowedIpRanges: string[];
  /** Requests a minute all its keys share; null means the server default (600). */
  rateLimitPerMinute: number | null;
}

/** A permission an external application may be granted: Billing only, never the human-in-the-loop ones. */
export interface GrantableScope {
  code: string;
  description: string;
}

export interface CreateClientApplicationRequest {
  name: string;
  description: string | null;
  scopes: string[];
}

export interface UpdateClientApplicationRequest {
  description: string | null;
  scopes: string[];
}

/** The full key exists in this response and nowhere else, ever again. */
export interface IssuedApiKey {
  keyId: string;
  keyPrefix: string;
  apiKey: string;
  expiresAt: string | null;
}

export interface IntegrationAuditEntry {
  id: string;
  clientApplicationId: string | null;
  apiKeyId: string | null;
  event: string;
  detail: string;
  actor: string | null;
  ipAddress: string | null;
  occurredAt: string;
}
