import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { FacilityContextService } from './facility-context.service';

/**
 * Carries the shell's facility context to the inventory API: every GET under `/inventory/` gets
 * `facilityId=<chosen>` unless the request already names one (an explicit override on a page wins).
 * The backend's RequestedFacilityBehavior fills a blank FacilityId on any facility-scoped query
 * from it, and its FacilityScopeBehavior still overrides for a restricted caller, so this can only
 * narrow, never widen. Nothing is added for "all", so today's behaviour is exactly what "all" means.
 */
export const facilityContextInterceptor: HttpInterceptorFn = (request, next) => {
  if (request.method !== 'GET' || !request.url.includes('/inventory/') || request.params.has('facilityId')) {
    return next(request);
  }

  const facilityId = inject(FacilityContextService).facilityId();

  if (!facilityId) {
    return next(request);
  }

  return next(request.clone({ params: request.params.set('facilityId', facilityId) }));
};
