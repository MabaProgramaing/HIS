import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AddCommitteeMemberRequest,
  Committee,
  CommitteeDecision,
  CommitteeDetail,
  CommitteeMeeting,
  CommitteeMeetingDetail,
  CreateCommitteeRequest,
  RecordCommitteeDecisionRequest,
  ScheduleCommitteeMeetingRequest,
} from './committee.models';

@Injectable({ providedIn: 'root' })
export class CommitteeService {
  private readonly apiClient = inject(ApiClient);

  list(isActive: boolean | null, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<Committee>> {
    return this.apiClient.get<OffsetPagedResponse<Committee>>('/hr/committees', {
      isActive: isActive ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<CommitteeDetail> {
    return this.apiClient.get<CommitteeDetail>(`/hr/committees/${id}`);
  }

  create(request: CreateCommitteeRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/committees', request, idempotencyKey);
  }

  deactivate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/committees/${id}/deactivate`, {});
  }

  addMember(request: AddCommitteeMemberRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/hr/committees/${request.committeeId}/members`, request, idempotencyKey);
  }

  deactivateMember(memberId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/committees/members/${memberId}/deactivate`, {});
  }

  listMeetings(committeeId: string | null, status: string | null, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<CommitteeMeeting>> {
    return this.apiClient.get<OffsetPagedResponse<CommitteeMeeting>>('/hr/committees/meetings', {
      committeeId: committeeId ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getMeetingById(id: string): Observable<CommitteeMeetingDetail> {
    return this.apiClient.get<CommitteeMeetingDetail>(`/hr/committees/meetings/${id}`);
  }

  scheduleMeeting(request: ScheduleCommitteeMeetingRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/hr/committees/${request.committeeId}/meetings`, request, idempotencyKey);
  }

  recordAttendance(meetingId: string, employeeIds: string[]): Observable<CommitteeMeeting> {
    return this.apiClient.post<CommitteeMeeting>(`/hr/committees/meetings/${meetingId}/attendance`, { employeeIds });
  }

  holdMeeting(meetingId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/committees/meetings/${meetingId}/hold`, {});
  }

  cancelMeeting(meetingId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/committees/meetings/${meetingId}/cancel`, {});
  }

  recordDecision(meetingId: string, request: RecordCommitteeDecisionRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/hr/committees/meetings/${meetingId}/decisions`, request, idempotencyKey);
  }

  listDecisions(committeeMeetingId: string | null, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<CommitteeDecision>> {
    return this.apiClient.get<OffsetPagedResponse<CommitteeDecision>>('/hr/committees/decisions', {
      committeeMeetingId: committeeMeetingId ?? undefined,
      pageNumber,
      pageSize,
    });
  }
}
