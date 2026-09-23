import { AsnStatus } from './asn.models';

export type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const STATUS_SEVERITY: Record<AsnStatus, TagSeverity> = {
  Draft: 'secondary',
  Announced: 'info',
  Received: 'success',
  Cancelled: 'danger',
};

export function asnStatusSeverity(status: AsnStatus): TagSeverity {
  return STATUS_SEVERITY[status];
}

/**
 * Calendar date in the local zone, as the API takes it. toISOString() would shift a late-evening
 * pick to the next day in UTC.
 */
export function toDateOnly(date: Date): string {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');

  return `${year}-${month}-${day}`;
}
