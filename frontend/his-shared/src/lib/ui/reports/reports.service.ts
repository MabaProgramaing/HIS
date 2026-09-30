import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, finalize } from 'rxjs';
import { ApiConfigService } from '../../config/api-config.service';
import { ApiClient } from '../../http/api-client.service';

export interface ReportDescriptor {
  key: string;
  module: string;
  area: string;
  titleEn: string;
  titleAr: string;
  descriptionEn: string;
  descriptionAr: string;
  /** Absolute app route (`/inventory/stock-overview`). */
  route: string;
  /** The API list path that exports (`/inventory/items`); null when the report has no CSV. */
  exportPath: string | null;
  permissionCode: string;
  supportsPrint: boolean;
}

export interface SavedReportFilter {
  id: string;
  reportKey: string;
  name: string;
  /** The page's query string without the `?`. */
  queryString: string;
  createdAt: string;
}

export type ExportLanguage = 'ar' | 'en';

/**
 * The reports hub's client (HIS-069): the catalogue, the caller's saved filter sets, and the three
 * actions -- run (a navigation, in-app when the route is under this module), export (the list
 * endpoint with `?format=csv` and an explicit `Accept-Language`), print (the report route with
 * `?print=1`, which the shell turns into `window.print()` once the page has loaded).
 */
@Injectable({ providedIn: 'root' })
export class ReportsService {
  private readonly apiClient = inject(ApiClient);
  private readonly http = inject(HttpClient);
  private readonly apiConfig = inject(ApiConfigService);
  private readonly router = inject(Router);

  readonly exporting = signal(false);

  list(module?: string | null): Observable<ReportDescriptor[]> {
    return this.apiClient.get<ReportDescriptor[]>('/reports', { module: module ?? undefined });
  }

  savedFilters(reportKey?: string | null): Observable<SavedReportFilter[]> {
    return this.apiClient.get<SavedReportFilter[]>('/reports/saved-filters', { reportKey: reportKey ?? undefined });
  }

  saveFilter(reportKey: string, name: string, queryString: string): Observable<SavedReportFilter> {
    return this.apiClient.post<SavedReportFilter>('/reports/saved-filters', { reportKey, name, queryString });
  }

  deleteFilter(id: string): Observable<void> {
    return this.apiClient.delete<void>(`/reports/saved-filters/${id}`);
  }

  /** The CSV as a blob, in the language asked for rather than the UI's. */
  exportCsv(exportPath: string, queryString: string, language: ExportLanguage): Observable<Blob> {
    let params = new HttpParams({ fromString: queryString });
    params = params.set('format', 'csv');
    this.exporting.set(true);
    return this.http
      .get(`${this.apiConfig.apiBaseUrl}${exportPath}`, {
        params,
        withCredentials: true,
        responseType: 'blob',
        headers: { 'Accept-Language': language },
      })
      .pipe(finalize(() => this.exporting.set(false)));
  }

  /** A server route under this app's mount becomes a router link; any other is another module. */
  toAppRoute(route: string): string | null {
    const base = `/${this.apiConfig.moduleCode}`;
    if (route === base) {
      return '/';
    }
    return route.startsWith(`${base}/`) ? route.slice(base.length) : null;
  }

  /** The catalogued report whose route the current URL is on, if any. */
  currentReport(reports: ReportDescriptor[], url: string): ReportDescriptor | null {
    const path = url.split('?')[0].split('#')[0];
    return reports.find((r) => this.toAppRoute(r.route) === path) ?? null;
  }

  open(report: ReportDescriptor, queryString = '', print = false): void {
    const query = [queryString.replace(/^\?/, ''), print ? 'print=1' : ''].filter((q) => q).join('&');
    const inApp = this.toAppRoute(report.route);
    if (inApp !== null) {
      void this.router.navigateByUrl(query ? `${inApp}?${query}` : inApp);
    } else {
      this.leaveApp(query ? `${report.route}?${query}` : report.route);
    }
  }

  protected leaveApp(url: string): void {
    window.location.assign(url);
  }

  saveBlob(blob: Blob, filename: string): void {
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = filename;
    anchor.click();
    URL.revokeObjectURL(url);
  }
}
