import type { Observable } from 'rxjs';
import type { DraftRecord } from './draft-record.contract';

/** Pushes/pulls a draft to/from a server -- optional; a purely local-only form never provides one (architecture §7.7: "Hybrid means local-first ... server sync is independent"). */
export interface DraftSyncTransport {
  push(record: DraftRecord): Observable<void>;
  pull(draftId: string): Observable<DraftRecord | null>;
}
