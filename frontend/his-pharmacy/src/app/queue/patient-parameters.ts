import { ParameterFreshness, PatientParameter } from './queue.models';

export type FreshnessTone = 'success' | 'warn' | 'danger' | 'secondary';

/** Green for fresh, amber for stale, red for missing -- grey when the order does not need it at all. */
export function freshnessTone(parameter: Pick<PatientParameter, 'freshness' | 'required'>): FreshnessTone {
  if (!parameter.required && parameter.freshness !== 'Fresh') {
    return 'secondary';
  }

  switch (parameter.freshness) {
    case 'Fresh':
      return 'success';
    case 'Stale':
      return 'warn';
    default:
      return 'danger';
  }
}

/** Whole days between a measurement and now; null when there is no measurement. */
export function ageInDays(measuredAt: string | null, now: Date = new Date()): number | null {
  if (!measuredAt) {
    return null;
  }

  const measured = new Date(measuredAt).getTime();
  if (Number.isNaN(measured)) {
    return null;
  }

  return Math.max(0, Math.floor((now.getTime() - measured) / 86_400_000));
}

export function isBlockingFreshness(freshness: ParameterFreshness, required: boolean): boolean {
  return required && freshness !== 'Fresh';
}
