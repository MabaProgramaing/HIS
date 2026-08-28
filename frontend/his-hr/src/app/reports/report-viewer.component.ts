import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { ButtonComponent, DataTableComponent, type DataTableColumn } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ReportColumn } from './report.models';

type ReportRow = Record<string, string | number | boolean | null>;

function formatReportCellValue(value: string | number | boolean | null | undefined, yesLabel: string, noLabel: string): string {
  if (value === null || value === undefined) {
    return '—';
  }

  if (typeof value === 'boolean') {
    return value ? yesLabel : noLabel;
  }

  if (typeof value === 'number') {
    return Number.isInteger(value) ? String(value) : value.toFixed(2);
  }

  return value;
}

/**
 * Shared presentational report table -- driven entirely by ReportResultDto's dynamic columns/rows, so it
 * renders any of the nine HR report families the same way. Owns only pagination display and the Export CSV
 * button; the parent page owns the actual query/filters and performs the CSV download (it's the one that
 * knows the current filter state to resend).
 */
@Component({
  selector: 'his-hr-report-viewer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DataTableComponent, ButtonComponent, TranslatePipe],
  template: `
    <div class="report-viewer">
      <div class="report-viewer__toolbar">
        <span class="report-viewer__count">{{ translate.instant('reports.viewer.rowCount', { count: totalCount() }) }}</span>
        <gl-button variant="secondary" [disabled]="totalCount() === 0" (pressed)="exportCsv.emit()">{{ 'reports.viewer.exportCsv' | translate }}</gl-button>
      </div>

      <gl-data-table
        [items]="rows()"
        [columns]="tableColumns()"
        [totalCount]="totalCount()"
        [pageSize]="pageSize()"
        [pageIndex]="pageIndexZeroBased()"
        [loading]="loading()"
        (pageChange)="onPageChange($event)"
      />
    </div>
  `,
  styleUrl: './report-viewer.component.scss',
})
export class ReportViewerComponent {
  protected readonly translate = inject(TranslateService);

  readonly columns = input<readonly ReportColumn[]>([]);
  readonly rows = input<readonly ReportRow[]>([]);
  readonly totalCount = input(0);
  readonly pageNumber = input(1);
  readonly pageSize = input(50);
  readonly loading = input(false);

  readonly pageChange = output<number>();
  readonly exportCsv = output<void>();

  protected readonly pageIndexZeroBased = computed(() => Math.max(this.pageNumber() - 1, 0));

  protected readonly tableColumns = computed<DataTableColumn<ReportRow>[]>(() => {
    this.translate.currentLang();
    const yesLabel = this.translate.instant('reports.viewer.yes');
    const noLabel = this.translate.instant('reports.viewer.no');

    return this.columns().map((column) => ({
      key: column.key,
      header: column.label,
      cell: (row: ReportRow) => formatReportCellValue(row[column.key], yesLabel, noLabel),
    }));
  });

  protected onPageChange(pageIndex: number): void {
    this.pageChange.emit(pageIndex + 1);
  }
}
