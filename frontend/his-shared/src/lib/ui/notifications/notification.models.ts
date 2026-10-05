/** One row of the caller's inbox, as `GET /notifications` sends it (HIS-066). */
export interface AppNotification {
  id: string;
  title: string;
  body: string;
  category: string;
  deepLink: string | null;
  createdAt: string;
  readAt: string | null;
  /** Message keys and parameters for rendering in the reader's language; absent on older notifications. */
  titleKey?: string | null;
  bodyKey?: string | null;
  messageParams?: string | null;
}

export interface NotificationPage {
  items: AppNotification[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
}

export interface NotificationCategoryCount {
  category: string;
  unread: number;
}

export interface NotificationBadge {
  unread: number;
  byCategory: NotificationCategoryCount[];
}

export interface NotificationPreference {
  category: string;
  inAppEnabled: boolean;
  emailEnabled: boolean;
  /** Escalations cannot be switched off (spec §35). */
  locked: boolean;
}

/** The categories in the order the panel and the settings page show them; the server owns the list. */
export const NOTIFICATION_CATEGORY_ORDER: readonly string[] = [
  'inventory-alert',
  'pharmacy-alert',
  'task-assigned',
  'workflow-outcome',
  'workflow-step',
  'sla-reminder',
  'escalation',
  'system',
];

export function notificationCategoryIcon(category: string): string {
  switch (category) {
    case 'inventory-alert':
      return 'pi-box';
    case 'pharmacy-alert':
      return 'pi-heart';
    case 'task-assigned':
      return 'pi-check-square';
    case 'workflow-outcome':
    case 'workflow-step':
      return 'pi-sitemap';
    case 'sla-reminder':
      return 'pi-clock';
    case 'escalation':
      return 'pi-exclamation-triangle';
    default:
      return 'pi-info-circle';
  }
}

/** The English fallback when the host app's catalog has no `notifications.categories.<x>` key. */
export function notificationCategoryFallback(category: string): string {
  switch (category) {
    case 'inventory-alert':
      return 'Inventory alerts';
    case 'pharmacy-alert':
      return 'Pharmacy alerts';
    case 'task-assigned':
      return 'Tasks';
    case 'workflow-outcome':
      return 'Workflow outcomes';
    case 'workflow-step':
      return 'Workflow steps';
    case 'sla-reminder':
      return 'SLA reminders';
    case 'escalation':
      return 'Escalations';
    case 'system':
      return 'System';
    default:
      return category.replace(/-/g, ' ');
  }
}
