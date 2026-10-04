import { localDateKey } from '../local-date.util';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { LanguageService } from '../../services/language/language.service';
import { ConfirmDialogService } from '../confirm-dialog/confirm-dialog.service';
import { ToastService } from '../toast/toast.service';
import { ExportLanguage, ReportDescriptor, ReportsService, SavedReportFilter } from './reports.service';

export interface ReportGroup {
  area: string;
  reports: ReportDescriptor[];
}

/** Reports grouped by area in the catalogue's order, the area of the first report first. */
export function groupReports(reports: ReportDescriptor[]): ReportGroup[] {
  const groups = new Map<string, ReportDescriptor[]>();
  for (const report of reports) {
    groups.set(report.area, [...(groups.get(report.area) ?? []), report]);
  }
  return [...groups.entries()].map(([area, rows]) => ({ area, reports: rows }));
}

/**
 * The reports hub (HIS-069): one catalogue of every report the caller may open, per module, with
 * a description, the caller's saved filter sets, and the three actions -- run, export CSV in
 * Arabic or English (when the report has a list behind it), print. A saved filter runs the report
 * with its query string; the filters themselves are saved from the report page's toolbar.
 */
@Component({
  selector: 'gl-reports-hub',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule],
  template: `
    <div class="gl-reports">
      @if (loading()) {
        <p class="gl-reports__muted">{{ t('reports.loading', 'Loading…') }}</p>
      } @else if (loadError()) {
        <p class="gl-reports__muted">{{ t('reports.loadError', 'The report catalogue could not be loaded.') }}</p>
        <p-button severity="secondary" [outlined]="true" size="small" [label]="t('common.retry', 'Retry')" (onClick)="load()" />
      } @else {
        @for (group of groups(); track group.area) {
          <section class="gl-reports__group" [attr.aria-labelledby]="'gl-reports-area-' + group.area">
            <h2 class="gl-reports__area" [id]="'gl-reports-area-' + group.area">{{ areaLabel(group.area) }}</h2>
            <div class="gl-reports__grid">
              @for (report of group.reports; track report.key) {
                <article class="gl-reports__card">
                  <h3 class="gl-reports__title">{{ title(report) }}</h3>
                  <p class="gl-reports__description">{{ description(report) }}</p>

                  @if (filtersFor(report.key); as filters) {
                    @if (filters.length) {
                      <ul class="gl-reports__filters" [attr.aria-label]="t('reports.savedFilters', 'Saved filters')">
                        @for (filter of filters; track filter.id) {
                          <li class="gl-reports__filter">
                            <button type="button" class="gl-reports__filter-run" (click)="run(report, filter.queryString)">
                              <i class="pi pi-filter" aria-hidden="true"></i> {{ filter.name }}
                            </button>
                            <button
                              type="button"
                              class="gl-reports__filter-delete"
                              [attr.aria-label]="t('reports.deleteFilter', 'Delete saved filter') + ' ' + filter.name"
                              (click)="deleteFilter(filter)"
                            >
                              <i class="pi pi-times" aria-hidden="true"></i>
                            </button>
                          </li>
                        }
                      </ul>
                    }
                  }

                  <div class="gl-reports__actions">
                    <p-button size="small" icon="pi pi-play" [label]="t('reports.run', 'Run')" (onClick)="run(report)" />
                    @if (report.exportPath) {
                      <p-button size="small" severity="secondary" [outlined]="true" icon="pi pi-download" label="CSV · EN" [disabled]="reports.exporting()" (onClick)="exportCsv(report, 'en')" />
                      <p-button size="small" severity="secondary" [outlined]="true" icon="pi pi-download" label="CSV · AR" [disabled]="reports.exporting()" (onClick)="exportCsv(report, 'ar')" />
                    }
                    @if (report.supportsPrint) {
                      <p-button size="small" [text]="true" icon="pi pi-print" [label]="t('reports.print', 'Print')" (onClick)="print(report)" />
                    }
                  </div>
                </article>
              }
            </div>
          </section>
        } @empty {
          <p class="gl-reports__muted">{{ t('reports.empty', 'No reports are available to you.') }}</p>
        }
      }
    </div>
  `,
  styleUrl: './reports-hub.component.scss',
})
export class ReportsHubComponent {
  protected readonly reports = inject(ReportsService);
  private readonly translate = inject(TranslateService);
  private readonly languageService = inject(LanguageService);
  private readonly toast = inject(ToastService);
  private readonly confirm = inject(ConfirmDialogService);

  /** Which module's reports; omit for every module the caller may open. */
  readonly module = input<string | null>(null);

  protected readonly loading = signal(true);
  protected readonly loadError = signal(false);
  protected readonly catalogue = signal<ReportDescriptor[]>([]);
  protected readonly saved = signal<SavedReportFilter[]>([]);

  protected readonly groups = computed(() => groupReports(this.catalogue()));

  constructor() {
    this.load();
  }

  protected t(key: string, fallback: string): string {
    this.translate.currentLang();
    const translated = this.translate.instant(key);
    return translated === key ? fallback : translated;
  }

  protected areaLabel(area: string): string {
    return this.t(`reports.areas.${area}`, area.replace(/-/g, ' '));
  }

  protected title(report: ReportDescriptor): string {
    return this.languageService.language() === 'ar' ? report.titleAr : report.titleEn;
  }

  protected description(report: ReportDescriptor): string {
    return this.languageService.language() === 'ar' ? report.descriptionAr : report.descriptionEn;
  }

  protected filtersFor(reportKey: string): SavedReportFilter[] {
    return this.saved().filter((f) => f.reportKey === reportKey);
  }

  protected run(report: ReportDescriptor, queryString = ''): void {
    this.reports.open(report, queryString);
  }

  protected print(report: ReportDescriptor): void {
    this.reports.open(report, '', true);
  }

  protected exportCsv(report: ReportDescriptor, language: ExportLanguage): void {
    if (!report.exportPath) {
      return;
    }
    this.reports.exportCsv(report.exportPath, '', language).subscribe({
      next: (blob) => {
        this.reports.saveBlob(blob, `${report.key}-${language}-${localDateKey()}.csv`);
        this.toast.success(this.t('reports.exportReady', 'The export is ready.'));
      },
      error: () => this.toast.error(this.t('reports.exportFailed', 'The export could not be produced.')),
    });
  }

  protected async deleteFilter(filter: SavedReportFilter): Promise<void> {
    const ok = await this.confirm.confirm({
      title: this.t('reports.deleteFilter', 'Delete saved filter'),
      message: filter.name,
      variant: 'danger',
    });
    if (!ok) {
      return;
    }
    this.reports.deleteFilter(filter.id).subscribe({
      next: () => this.saved.update((rows) => rows.filter((r) => r.id !== filter.id)),
      error: () => this.toast.error(this.t('reports.deleteFailed', 'The saved filter could not be deleted.')),
    });
  }

  protected load(): void {
    this.loading.set(true);
    this.loadError.set(false);
    this.reports.list(this.module()).subscribe({
      next: (catalogue) => {
        this.catalogue.set(catalogue);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(true);
        this.loading.set(false);
      },
    });
    this.reports.savedFilters().subscribe({ next: (rows) => this.saved.set(rows), error: () => undefined });
  }
}
