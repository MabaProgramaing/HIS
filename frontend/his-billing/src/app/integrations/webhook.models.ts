export interface WebhookSubscription {
  id: string;
  clientApplicationId: string;
  applicationName: string;
  url: string;
  description: string | null;
  isActive: boolean;
  eventTypes: string[];
  secretVersion: number;
  pending: number;
  delivered: number;
  failed: number;
  lastDeliveredAt: string | null;
}

/** An event an application can subscribe to, and the scope it must hold to be told about it (spec §98). */
export interface WebhookEventType {
  type: string;
  description: string;
  requiredScope: string;
}

export type WebhookDeliveryStatus = 'Pending' | 'Delivered' | 'Failed';

/** The payload is deliberately absent: this is for seeing what happened, not for re-reading business data. */
export interface WebhookDelivery {
  id: string;
  eventId: string;
  eventType: string;
  status: WebhookDeliveryStatus;
  attempts: number;
  nextAttemptAt: string;
  lastAttemptAt: string | null;
  deliveredAt: string | null;
  lastStatusCode: number | null;
  lastError: string | null;
}

export interface CreateWebhookRequest {
  clientApplicationId: string;
  url: string;
  description: string | null;
  eventTypes: string[];
}

export interface UpdateWebhookRequest {
  url: string;
  description: string | null;
  eventTypes: string[];
}

/** The signing secret exists in this response and nowhere else, ever again. */
export interface CreatedWebhook {
  id: string;
  signingSecret: string;
}

export interface RotatedWebhookSecret {
  secretVersion: number;
  signingSecret: string;
}
