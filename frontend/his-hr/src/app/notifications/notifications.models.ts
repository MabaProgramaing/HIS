import { OffsetPagedResponse } from '@greenland/his-shared';

/** Matches GreenLand.Application.Features.Hr.Notifications.DTOs.NotificationDto -- `type` is the
 * NotificationType enum's string name (e.g. "WorkflowStepEscalated"), rendered generically here. */
export interface Notification {
  id: string;
  type: string;
  subject: string;
  body: string;
  isRead: boolean;
  readAt: string | null;
  sentAt: string | null;
  referenceEntityType: string | null;
  referenceEntityId: string | null;
  createdAt: string;
}

/** Matches NotificationInboxDto. */
export interface NotificationInbox {
  notifications: OffsetPagedResponse<Notification>;
  unreadCount: number;
}
