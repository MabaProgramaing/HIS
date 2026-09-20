import { Injectable, inject } from '@angular/core';
import { ApiClient, AvailabilityPanelLabels } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { Observable, shareReplay, tap } from 'rxjs';
import { PharmacyAvailability, PharmacyWorklistCounts, PharmacyWorklistItem, PharmacyWorklistKind, WORKLIST_ROUTES } from './stock.models';

/**
 * Pharmacy stock read models (spec §8.1, §9; HIS-072). Read only: there is no method here that
 * changes a quantity. Availability for one (location, medication) pair is shared for a few seconds
 * so a board that renders forty cards for the same medication asks once, not forty times -- the
 * server keeps its own 30-second cache behind that.
 */
@Injectable({ providedIn: 'root' })
export class PharmacyStockService {
  private static readonly SHARE_MS = 15_000;

  private readonly apiClient = inject(ApiClient);
  private readonly translate = inject(TranslateService);
  private readonly inFlight = new Map<string, { at: number; request: Observable<PharmacyAvailability> }>();

  availability(locationId: string, options: { conceptId?: string; productId?: string }): Observable<PharmacyAvailability> {
    const key = `${locationId}|${options.conceptId ?? ''}|${options.productId ?? ''}`;
    const existing = this.inFlight.get(key);
    const now = Date.now();

    if (existing && now - existing.at < PharmacyStockService.SHARE_MS) {
      return existing.request;
    }

    const request = this.apiClient
      .get<PharmacyAvailability>(`/pharmacy/locations/${locationId}/availability`, {
        conceptId: options.conceptId ?? undefined,
        productId: options.productId ?? undefined,
      })
      .pipe(
        tap({ error: () => this.inFlight.delete(key) }),
        shareReplay({ bufferSize: 1, refCount: false }),
      );

    this.inFlight.set(key, { at: now, request });
    return request;
  }

  /** Drops the client-side share, e.g. right after a dispense the user just made. */
  forget(): void {
    this.inFlight.clear();
  }

  worklist(kind: PharmacyWorklistKind, options: { locationId?: string | null; includeResolved?: boolean } = {}): Observable<PharmacyWorklistItem[]> {
    return this.apiClient.get<PharmacyWorklistItem[]>(`/pharmacy/stock/worklists/${WORKLIST_ROUTES[kind]}`, {
      locationId: options.locationId ?? undefined,
      includeResolved: options.includeResolved ?? false,
      limit: 200,
    });
  }

  worklistCounts(locationId: string | null = null): Observable<PharmacyWorklistCounts> {
    return this.apiClient.get<PharmacyWorklistCounts>('/pharmacy/stock/worklists', { locationId: locationId ?? undefined });
  }

  /** The panel's captions, translated once per render. */
  panelLabels(): AvailabilityPanelLabels {
    const t = (key: string) => this.translate.instant(`stock.panel.${key}`);
    return {
      available: t('available'),
      reserved: t('reserved'),
      quarantined: t('quarantined'),
      damaged: t('damaged'),
      expired: t('expired'),
      inTransit: t('inTransit'),
      lots: t('lots'),
      lot: t('lot'),
      expiry: t('expiry'),
      manufacturer: t('manufacturer'),
      quantity: t('quantity'),
      fefo: t('fefo'),
      nearExpiry: t('nearExpiry'),
      noLots: t('noLots'),
      alternatives: t('alternatives'),
      noAlternatives: t('noAlternatives'),
      asOf: t('asOf'),
      reservedFor: t('reservedFor'),
    };
  }
}
