import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CompleteEnrollmentRequest,
  CreateTrainingCourseRequest,
  CreateTrainingSessionRequest,
  ExpiringMandatoryTraining,
  FailEnrollmentRequest,
  TrainingComplianceRow,
  TrainingCourse,
  TrainingEnrollment,
  TrainingSession,
  UpdateTrainingCourseRequest,
} from './training.models';

@Injectable({ providedIn: 'root' })
export class TrainingCourseService {
  private readonly apiClient = inject(ApiClient);

  list(
    category: number | null,
    isMandatory: boolean | null,
    isActive: boolean | null,
    pageNumber = 1,
    pageSize = 50,
  ): Observable<OffsetPagedResponse<TrainingCourse>> {
    return this.apiClient.get<OffsetPagedResponse<TrainingCourse>>('/hr/training-courses', {
      category: category ?? undefined,
      isMandatory: isMandatory ?? undefined,
      isActive: isActive ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<TrainingCourse> {
    return this.apiClient.get<TrainingCourse>(`/hr/training-courses/${id}`);
  }

  create(request: CreateTrainingCourseRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/training-courses', request, idempotencyKey);
  }

  update(request: UpdateTrainingCourseRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/training-courses/${request.id}`, request);
  }

  activate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/training-courses/${id}/activate`, {});
  }

  deactivate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/training-courses/${id}/deactivate`, {});
  }
}

@Injectable({ providedIn: 'root' })
export class TrainingSessionService {
  private readonly apiClient = inject(ApiClient);

  list(
    courseId: string | null,
    status: number | null,
    deliveryMode: number | null,
    pageNumber = 1,
    pageSize = 50,
  ): Observable<OffsetPagedResponse<TrainingSession>> {
    return this.apiClient.get<OffsetPagedResponse<TrainingSession>>('/hr/training-sessions', {
      courseId: courseId ?? undefined,
      status: status ?? undefined,
      deliveryMode: deliveryMode ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<TrainingSession> {
    return this.apiClient.get<TrainingSession>(`/hr/training-sessions/${id}`);
  }

  create(request: CreateTrainingSessionRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/training-sessions', request, idempotencyKey);
  }

  complete(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/training-sessions/${id}/complete`, {});
  }

  cancel(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/training-sessions/${id}/cancel`, {});
  }

  listEnrollmentsForSession(sessionId: string, status: number | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<TrainingEnrollment>> {
    return this.apiClient.get<OffsetPagedResponse<TrainingEnrollment>>(`/hr/training-sessions/${sessionId}/enrollments`, {
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  enroll(sessionId: string, employeeId: string): Observable<string> {
    return this.apiClient.post<string>(`/hr/training-sessions/${sessionId}/enrollments`, { employeeId });
  }

  completeEnrollment(enrollmentId: string, request: CompleteEnrollmentRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/training-sessions/enrollments/${enrollmentId}/complete`, request);
  }

  failEnrollment(enrollmentId: string, request: FailEnrollmentRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/training-sessions/enrollments/${enrollmentId}/fail`, request);
  }

  markEnrollmentNoShow(enrollmentId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/training-sessions/enrollments/${enrollmentId}/no-show`, {});
  }

  cancelEnrollment(enrollmentId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/training-sessions/enrollments/${enrollmentId}/cancel`, {});
  }
}

@Injectable({ providedIn: 'root' })
export class TrainingComplianceService {
  private readonly apiClient = inject(ApiClient);

  expiringMandatory(daysAhead: number, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<ExpiringMandatoryTraining>> {
    return this.apiClient.get<OffsetPagedResponse<ExpiringMandatoryTraining>>('/hr/training-compliance/expiring-mandatory', {
      daysAhead,
      pageNumber,
      pageSize,
    });
  }

  matrix(orgUnitId: string | null, facilityId: string | null, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<TrainingComplianceRow>> {
    return this.apiClient.get<OffsetPagedResponse<TrainingComplianceRow>>('/hr/training-compliance/matrix', {
      orgUnitId: orgUnitId ?? undefined,
      facilityId: facilityId ?? undefined,
      pageNumber,
      pageSize,
    });
  }
}
