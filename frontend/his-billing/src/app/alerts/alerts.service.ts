import { Injectable, inject, signal } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable, tap } from 'rxjs';

export interface BillingAlertItem {
  label: string;
  detail: string;
  amount: number | null;
  referenceType: string;
  referenceId: string | null;
}

export interface BillingAlert {
  type: string;
  severity: 'High' | 'Medium';
  title: string;
  detail: string;
  count: number;
  amount: number | null;
  items: BillingAlertItem[];
}

export interface BillingAlerts {
  generatedAt: string;
  total: number;
  alerts: BillingAlert[];
}

/** How long the navigation badge trusts what it last read before asking again. */
const BADGE_MAX_AGE_MS = 60_000;

@Injectable({ providedIn: 'root' })
export class BillingAlertsService {
  private readonly apiClient = inject(ApiClient);
  private lastLoadedAt = 0;

  /** Open alerts, for the navigation badge. Zero until first read, and never shown as "0". */
  readonly total = signal(0);

  load(): Observable<BillingAlerts> {
    return this.apiClient.get<BillingAlerts>('/billing/alerts').pipe(
      tap((result) => {
        this.total.set(result.total);
        this.lastLoadedAt = Date.now();
      }),
    );
  }

  /** Refreshes the badge unless it was read recently; a failure leaves it as it was. */
  refreshBadge(): void {
    if (Date.now() - this.lastLoadedAt < BADGE_MAX_AGE_MS) {
      return;
    }

    this.lastLoadedAt = Date.now();
    this.load().subscribe({ error: () => undefined });
  }
}
