import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, retry, timer } from 'rxjs';
import { ApiConfigService } from '../config/api-config.service';

const IDEMPOTENT_GET_RETRY_COUNT = 2;
const IDEMPOTENT_GET_RETRY_BASE_DELAY_MS = 300;

export type ApiParamValue = string | number | boolean | readonly string[] | undefined;

function toHttpParams(params?: Record<string, ApiParamValue>): HttpParams {
  let httpParams = new HttpParams();

  for (const [key, value] of Object.entries(params ?? {})) {
    if (value === undefined) {
      continue;
    }

    if (Array.isArray(value)) {
      for (const item of value) {
        httpParams = httpParams.append(key, item);
      }
      continue;
    }

    httpParams = httpParams.set(key, value as string | number | boolean);
  }

  return httpParams;
}

/**
 * Typed wrapper around HttpClient. GETs get an automatic exponential-backoff retry since they're
 * idempotent by definition; writes never do, to avoid accidentally double-submitting a command.
 */
@Injectable({ providedIn: 'root' })
export class ApiClient {
  private readonly http = inject(HttpClient);
  private readonly apiConfig = inject(ApiConfigService);

  get<T>(path: string, params?: Record<string, ApiParamValue>): Observable<T> {
    return this.http.get<T>(this.url(path), { params: toHttpParams(params), withCredentials: true }).pipe(
      retry({
        count: IDEMPOTENT_GET_RETRY_COUNT,
        delay: (_error, attempt) => timer(IDEMPOTENT_GET_RETRY_BASE_DELAY_MS * 2 ** (attempt - 1)),
      }),
    );
  }

  post<T>(path: string, body: unknown, idempotencyKey?: string): Observable<T> {
    return this.http.post<T>(this.url(path), body, {
      withCredentials: true,
      headers: idempotencyKey ? { 'Idempotency-Key': idempotencyKey } : {},
    });
  }

  postFormData<T>(path: string, formData: FormData): Observable<T> {
    return this.http.post<T>(this.url(path), formData, { withCredentials: true });
  }

  getBlob(path: string, params?: Record<string, ApiParamValue>): Observable<Blob> {
    return this.http.get(this.url(path), { params: toHttpParams(params), withCredentials: true, responseType: 'blob' });
  }

  put<T>(path: string, body: unknown): Observable<T> {
    return this.http.put<T>(this.url(path), body, { withCredentials: true });
  }

  patch<T>(path: string, body: unknown): Observable<T> {
    return this.http.patch<T>(this.url(path), body, { withCredentials: true });
  }

  delete<T>(path: string): Observable<T> {
    return this.http.delete<T>(this.url(path), { withCredentials: true });
  }

  private url(path: string): string {
    return `${this.apiConfig.apiBaseUrl}${path.startsWith('/') ? path : `/${path}`}`;
  }
}
