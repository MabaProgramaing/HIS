import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { BenefitEnrollment, BenefitPlan, CreateBenefitPlanRequest, EnrollBenefitRequest, UpdateBenefitPlanRequest } from './benefits.models';

@Injectable({ providedIn: 'root' })
export class BenefitsService {
  private readonly apiClient = inject(ApiClient);

  listPlans(planType: number | null, isActive: boolean | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<BenefitPlan>> {
    return this.apiClient.get<OffsetPagedResponse<BenefitPlan>>('/hr/benefits/plans', {
      planType: planType ?? undefined,
      isActive: isActive ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  createPlan(request: CreateBenefitPlanRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/benefits/plans', request, idempotencyKey);
  }

  updatePlan(id: string, request: UpdateBenefitPlanRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/benefits/plans/${id}`, request);
  }

  setPlanActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/benefits/plans/${id}/active`, { isActive });
  }

  listEnrollments(employeeId: string | null, status: string | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<BenefitEnrollment>> {
    return this.apiClient.get<OffsetPagedResponse<BenefitEnrollment>>('/hr/benefits/enrollments', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  enroll(request: EnrollBenefitRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/benefits/enrollments', request, idempotencyKey);
  }

  terminateEnrollment(id: string, effectiveTo: string, reason: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/benefits/enrollments/${id}/terminate`, { effectiveTo, reason });
  }

  cancelEnrollment(id: string, reason: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/benefits/enrollments/${id}/cancel`, { reason });
  }
}
