import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { LanguageService } from '../services/language/language.service';

/**
 * Every API request says which language the UI is in (HIS-069): a CSV export comes back with headers
 * and enum cells in that language, and any endpoint that localises follows the same rule. A request
 * that already set the header keeps it -- the reports hub sets it explicitly for "export in Arabic /
 * in English".
 */
export const languageInterceptor: HttpInterceptorFn = (request, next) => {
  if (request.headers.has('Accept-Language')) {
    return next(request);
  }
  const language = inject(LanguageService).language();
  return next(request.clone({ setHeaders: { 'Accept-Language': language === 'ar' ? 'ar' : 'en' } }));
};
