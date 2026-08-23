export interface AppUserSummary {
  id: string;
  username: string;
  firstName: string;
  lastName: string;
  email: string;
  phoneNumber: string | null;
  isActive: boolean;
  createdAt: string;
  roles: readonly string[];
}

export interface RoleSummary {
  id: string;
  name: string;
  description: string;
  permissionCodes: readonly string[];
}

export interface PermissionSummary {
  code: string;
  description: string;
}

export interface AuditEvent {
  id: string;
  occurredAt: string;
  eventType: string;
  actorUserId: string | null;
  actorUsername: string | null;
  subjectUserId: string | null;
  result: string;
  ipAddress: string | null;
  metadata: string | null;
}

export interface CreateAppUserRequest {
  username: string;
  password: string;
  firstName: string;
  lastName: string;
  email: string;
  phoneNumber?: string;
  roleNames?: readonly string[];
}

export interface CreateRoleRequest {
  name: string;
  description: string;
  permissionCodes: readonly string[];
}

export interface UpdateAppUserRequest {
  firstName: string;
  lastName: string;
  email: string;
  phoneNumber?: string;
}

export interface UpdateRoleRequest {
  name: string;
  description: string;
  permissionCodes: readonly string[];
}

export interface Session {
  familyId: string;
  startedAt: string;
  expiresAt: string;
  lastKnownIp: string | null;
}
