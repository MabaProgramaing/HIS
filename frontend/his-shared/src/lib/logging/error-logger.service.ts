import { ErrorHandler, Injectable, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { catchError, of } from 'rxjs';
import { ApiConfigService } from '../config/api-config.service';

export interface ClientErrorReport {
  message: string;
  stack?: string;
  url: string;
  moduleCode: string;
  timestamp: string;
}

/**
 * Reports uncaught exceptions and failed HTTP calls to a central backend endpoint so production
 * issues in any module app surface in one place instead of only a user's console.
 *
 * NOTE: `/client-errors` does not exist on the backend yet -- this ships the real client-side
 * mechanism ahead of that endpoint; until it's added, reports are logged to the console instead
 * of silently vanishing. Failures to reach it never throw (a logging call must never itself
 * become the source of another uncaught error).
 */
@Injectable({ providedIn: 'root' })
export class ErrorLoggerService {
  private readonly http = inject(HttpClient);
  private readonly apiConfig = inject(ApiConfigService);

  /** Flipped by GlobalErrorHandler on an uncaught render error, read by ErrorBoundaryComponent. */
  readonly hasFatalError = signal(false);

  report(error: unknown): void {
    const clientError = this.toReport(error);

    if (this.apiConfig.production) {
      this.http
        .post(`${this.apiConfig.apiBaseUrl}/client-errors`, clientError, { withCredentials: true })
        .pipe(catchError(() => of(void 0)))
        .subscribe();
    } else {
      console.error('[ErrorLoggerService]', clientError);
    }
  }

  private toReport(error: unknown): ClientErrorReport {
    const isError = error instanceof Error;

    return {
      message: isError ? error.message : String(error),
      stack: isError ? error.stack : undefined,
      url: window.location.href,
      moduleCode: this.apiConfig.moduleCode,
      timestamp: new Date().toISOString(),
    };
  }
}

@Injectable()
export class GlobalErrorHandler implements ErrorHandler {
  private readonly logger = inject(ErrorLoggerService);

  handleError(error: unknown): void {
    this.logger.report(error);
    this.logger.hasFatalError.set(true);
    console.error(error);
  }
}
