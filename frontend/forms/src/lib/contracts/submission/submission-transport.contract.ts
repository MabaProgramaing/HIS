import type { Observable } from 'rxjs';

/** Executes the actual request for a submission -- concrete transport/storage adapters, injected by the host; this layer never knows about HTTP/endpoints itself (architecture: `submission` owns "transmit payload", not "owning primitive field rendering or draft storage"). */
export interface SubmissionTransport<TPayload, TResponse = unknown> {
  submit(payload: TPayload): Observable<TResponse> | Promise<TResponse>;
}

export interface SubmissionResult<TResponse = unknown> {
  readonly success: boolean;
  readonly response?: TResponse;
  readonly error?: unknown;
}
