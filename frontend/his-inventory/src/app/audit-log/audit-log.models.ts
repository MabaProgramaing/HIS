export interface AuditLogEntry {
  id: string;
  occurredAtUtc: string;
  userId: string | null;
  userName: string | null;
  action: string;
  entityName: string | null;
  entityId: string | null;
  summary: string;
  oldValueJson: string | null;
  newValueJson: string | null;
}

export interface AuditLogFilters {
  fromDate?: string | null;
  toDate?: string | null;
  userId?: string | null;
  entityName?: string | null;
  action?: string | null;
}
