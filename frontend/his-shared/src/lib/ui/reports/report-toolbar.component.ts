import { localDateKey } from '../local-date.util';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { NavigationEnd, Router } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { filter } from 'rxjs';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { FormDialogComponent } from '../form-dialog/form-dialog.component';
import { ToastService } from '../toast/toast.service';
import { ExportLanguage, ReportDescriptor, ReportsService } from './reports.service';

/**
 * The report page's own actions (HIS-069), drawn in the shell header whenever the current URL is a
 * catalogued report: save the page's current filters (its query string) under a name, export the
 * list behind the page as CSV in Arabic or English with those same filters, and print. Lives in the
 * shell so no report page has to know it is a report.
 */
@Component({
  selector: 'gl-report-toolbar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, ButtonModule, InputTextModule, FormDialogComponent],
  template: `
    @if (report(); as report) {
      <div class="gl-report-toolbar" role="group" [attr.aria-label]="t('reports.toolbar', 'Report actions')">
        <p-button size="small" [text]="true" icon="pi pi-bookmark" [label]="t('reports.saveFilters', 'Save filters')" (onClick)="openSave()" />
        @if (report.exportPath) {
          <p-button size="small" [text]="true" icon="pi pi-download" label="CSV · EN" [disabled]="reports.exporting()" (onClick)="exportCsv(report, 'en')" />
          <p-button size="small" [text]="true" icon="pi pi-download" label="CSV · AR" [disabled]="reports.exporting()" (onClick)="exportCsv(report, 'ar')" />
        }
        @if (report.supportsPrint) {
          <p-button size="small" [text]="true" icon="pi pi-print" [label]="t('reports.print', 'Print')" (onClick)="print()" />
        }
      </div>

      <gl-form-dialog
        [visible]="saveOpen()"
        [header]="t('reports.saveFilters', 'Save filters')"
        [saveDisabled]="!filterName().trim()"
        [saving]="saving()"
        [saveLabel]="t('common.save', 'Save')"
        [cancelLabel]="t('common.cancel', 'Cancel')"
        (visibleChange)="saveOpen.set($event)"
        (save)="saveFilters(report)"
        (cancelled)="saveOpen.set(false)"
      >
        <label class="gl-report-toolbar__field" for="gl-report-filter-name">
          {{ t('reports.filterName', 'Name') }}
          <input pInputText id="gl-report-filter-name" [ngModel]="filterName()" (ngModelChange)="filterName.set($event)" maxlength="120" />
        </label>
        <p class="gl-report-toolbar__hint">{{ t('reports.saveFiltersHint', 'The filters currently in the address bar are kept under this name.') }}</p>
      </gl-form-dialog>
    }
  `,
  styles: [
    `
      .gl-report-toolbar {
        display: inline-flex;
        align-items: center;
        gap: var(--gl-space-1);
      }

      .gl-report-toolbar__field {
        display: flex;
        flex-direction: column;
        gap: var(--gl-space-1);
        font-size: var(--gl-font-size-sm);
      }

      .gl-report-toolbar__hint {
        margin: var(--gl-space-2) 0 0;
        color: var(--gl-color-text-muted);
        font-size: var(--gl-font-size-xs);
      }
    `,
  ],
})
export class ReportToolbarComponent {
  protected readonly reports = inject(ReportsService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly toast = inject(ToastService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly catalogue = signal<ReportDescriptor[]>([]);
  private readonly url = signal(this.router.url);

  protected readonly report = computed(() => this.reports.currentReport(this.catalogue(), this.url()));
  protected readonly saveOpen = signal(false);
  protected readonly saving = signal(false);
  protected readonly filterName = signal('');

  constructor() {
    this.reports.list().subscribe({ next: (rows) => this.catalogue.set(rows), error: () => undefined });
    this.router.events
      .pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd), takeUntilDestroyed(this.destroyRef))
      .subscribe((e) => this.url.set(e.urlAfterRedirects));
  }

  protected t(key: string, fallback: string): string {
    this.translate.currentLang();
    const translated = this.translate.instant(key);
    return translated === key ? fallback : translated;
  }

  /** The page's filters: whatever is in the address bar, minus the print flag. */
  protected currentQueryString(): string {
    const query = this.url().split('?')[1] ?? '';
    return query
      .split('&')
      .filter((p) => p && !p.startsWith('print='))
      .join('&');
  }

  protected openSave(): void {
    this.filterName.set('');
    this.saveOpen.set(true);
  }

  protected saveFilters(report: ReportDescriptor): void {
    const name = this.filterName().trim();
    if (!name) {
      return;
    }
    this.saving.set(true);
    this.reports.saveFilter(report.key, name, this.currentQueryString()).subscribe({
      next: () => {
        this.saving.set(false);
        this.saveOpen.set(false);
        this.toast.success(this.t('reports.filtersSaved', 'Filters saved.'));
      },
      error: () => {
        this.saving.set(false);
        this.toast.error(this.t('reports.saveFailed', 'The filters could not be saved.'));
      },
    });
  }

  protected exportCsv(report: ReportDescriptor, language: ExportLanguage): void {
    if (!report.exportPath) {
      return;
    }
    this.reports.exportCsv(report.exportPath, this.currentQueryString(), language).subscribe({
      next: (blob) => {
        const title = language === 'ar' ? report.titleAr : report.titleEn;
        this.reports.saveBlob(blob, `${title}-${localDateKey()}.csv`);
        this.toast.success(this.t('reports.exportReady', 'The export is ready.'));
      },
      error: () => this.toast.error(this.t('reports.exportFailed', 'The export could not be produced.')),
    });
  }

  protected print(): void {
    window.print();
  }
}
