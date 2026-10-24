import { Injectable, signal } from '@angular/core';
import { OutcomeTimepoint } from './outcome-measure.models';

/** A request, from another part of the chart, to take an outcome measure (e.g. one a follow-up asks for). */
export interface OutcomeRecordRequest {
  instrumentCode: string;
  timepoint?: OutcomeTimepoint;
  followUpId?: string | null;
}

/**
 * Hands a "record this measure" request from the follow-ups or care-plans tab to the outcome measures tab,
 * which opens the form for it. One pending request at a time; taking it clears it.
 */
@Injectable({ providedIn: 'root' })
export class OutcomeRecordRequests {
  private readonly pending = signal<OutcomeRecordRequest | null>(null);

  request(request: OutcomeRecordRequest): void {
    this.pending.set(request);
  }

  take(): OutcomeRecordRequest | null {
    const request = this.pending();
    this.pending.set(null);
    return request;
  }
}
