/** Matches GreenLand.Domain.Entities.Hr.IntegrationMessageStatus exactly. */
export const INTEGRATION_HUB_STATUSES = ['Delivered', 'Failed', 'DeadLettered'] as const;

export type IntegrationMessageStatus = (typeof INTEGRATION_HUB_STATUSES)[number];

/**
 * The 8 HR domain events wired up to the Integration Hub as of Phase 17 (spec §137). Fixed per the
 * spec -- not fetched from the backend, since the set of event types a MediatR INotificationHandler
 * is wired up for is a compile-time fact, not runtime data.
 */
export const INTEGRATION_HUB_EVENT_TYPES = [
  'EmployeeCreated',
  'EmployeeActivated',
  'EmployeePositionChanged',
  'EmployeeTransferred',
  'EmployeeTerminated',
  'CredentialExpired',
  'PrivilegeSuspended',
  'PayrollFinalized',
] as const;

export type IntegrationHubEventType = (typeof INTEGRATION_HUB_EVENT_TYPES)[number];

/** Mirrors GreenLand.Application.Features.Hr.Integration.DTOs.IntegrationMessageLogDto. */
export interface IntegrationMessageLog {
  id: string;
  sourceSystem: string;
  targetSystem: string;
  eventType: string;
  payload: string;
  status: string;
  retryCount: number;
  errorMessage: string | null;
  correlationId: string;
  occurredAtUtc: string;
}
