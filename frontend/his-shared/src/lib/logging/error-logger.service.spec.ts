import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { GREENLAND_APP_CONFIG } from '../config/api-config.token';
import { GlobalErrorHandler, ErrorLoggerService } from './error-logger.service';
import { isAppError } from '../http/app-error.model';

describe('isAppError', () => {
  it('recognizes a normalized AppError', () => {
    expect(isAppError({ status: 403, title: 'Auth.Forbidden', detail: 'Missing permission.', correlationId: null })).toBe(true);
  });

  it('rejects a genuine JS Error', () => {
    expect(isAppError(new TypeError('boom'))).toBe(false);
  });

  it('rejects a plain string or null', () => {
    expect(isAppError('boom')).toBe(false);
    expect(isAppError(null)).toBe(false);
  });
});

describe('GlobalErrorHandler', () => {
  function create(): { handler: GlobalErrorHandler; logger: ErrorLoggerService } {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        { provide: GREENLAND_APP_CONFIG, useValue: { apiBaseUrl: '/api/v1', shellUrl: '/', moduleCode: 'hr', production: false } },
        GlobalErrorHandler,
      ],
    });

    return { handler: TestBed.inject(GlobalErrorHandler), logger: TestBed.inject(ErrorLoggerService) };
  }

  it('does not set hasFatalError for an AppError (an unhandled failed HTTP call)', () => {
    const { handler, logger } = create();

    handler.handleError({ status: 403, title: 'Auth.Forbidden', detail: 'Missing permission.', correlationId: null });

    expect(logger.hasFatalError()).toBe(false);
  });

  it('sets hasFatalError for a genuine uncaught JS exception', () => {
    const { handler, logger } = create();

    handler.handleError(new TypeError('a real render bug'));

    expect(logger.hasFatalError()).toBe(true);
  });
});
