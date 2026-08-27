export interface OutboxMessageSummary {
  eventId: string;
  eventType: string;
  aggregateType: string;
  aggregateId: string;
  correlationId: string;
  status: string;
  attemptCount: number;
  occurredAt: string;
  lastAttemptAt: string | null;
  error: string | null;
}

export interface ExternalProcessReferenceSummary {
  id: string;
  inventoryEntityType: string;
  inventoryEntityId: string;
  processCode: string;
  workflowInstanceId: string | null;
  status: string;
  linkedAt: string;
  outcomeAt: string | null;
}

export interface IntegrationDiagnostics {
  pendingCount: number;
  failedCount: number;
  publishedCount: number;
  recentOutbox: OutboxMessageSummary[];
  failedOutbox: OutboxMessageSummary[];
  externalProcessReferences: ExternalProcessReferenceSummary[];
}
