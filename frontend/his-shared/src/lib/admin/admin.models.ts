export interface AppUserSummary {
  id: string;
  username: string;
  firstName: string;
  lastName: string;
  email: string;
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
