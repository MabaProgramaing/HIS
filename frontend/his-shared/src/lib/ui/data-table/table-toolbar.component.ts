import { ChangeDetectionStrategy, Component, TemplateRef, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgTemplateOutlet } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { TranslateService } from '@ngx-translate/core';
import { Subject, debounceTime } from 'rxjs';
import { translateFallback } from './table-i18n.util';
import { TableColumnPickerComponent } from './table-column-picker.component';
import { TableExportService } from './table-export.service';
import { TableFilterPanelComponent } from './table-filter-panel.component';
import { TableStatusFilterComponent } from './table-status-filter.component';
import type { DataTableColumn, RecordStatusFilter, TableExportRequest } from './data-table.models';

const SEARCH_DEBOUNCE_MS = 300;

/**
 * The header bar `gl-data-table` renders above the `p-table` itself: title, search, and the
 * Filters/Columns/Export/status-filter buttons. Each feature is only shown when the host opts in,
 * so a table that doesn't need, say, export just never renders the button.
 */
@Component({
  selector: 'gl-table-toolbar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ButtonModule,
    FormsModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    NgTemplateOutlet,
    TableColumnPickerComponent,
    TableFilterPanelComponent,
    TableStatusFilterComponent,
  ],
  template: `
    <div class="gl-table-toolbar">
      @if (title()) {
        <div class="gl-table-toolbar__heading">
          <h2 class="gl-table-toolbar__title">{{ title() }}</h2>
          @if (description()) {
            <p class="gl-table-toolbar__description">{{ description() }}</p>
          }
        </div>
      }

      <div class="gl-table-toolbar__controls">
        @if (searchable()) {
          <p-iconfield class="gl-table-toolbar__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="searchPlaceholder()"
              [ngModel]="search()"
              (ngModelChange)="onSearchInput($event)"
              [ngModelOptions]="{ standalone: true }"
            />
          </p-iconfield>
        }

        <div class="gl-table-toolbar__actions">
          @if (statusFilter()) {
            <gl-table-status-filter [value]="statusFilter()!" (valueChange)="statusFilterChange.emit($event)" />
          }

          @if (showFiltersButton()) {
            <span class="gl-table-toolbar__filters-btn">
              <p-button
                type="button"
                [text]="true"
                severity="secondary"
                icon="pi pi-filter"
                [attr.aria-label]="filtersLabel()"
                [title]="filtersLabel()"
                (onClick)="filtersOpen.set(true)"
              />
              @if (activeFilterSummary().length) {
                <span class="gl-table-toolbar__filters-count">{{ activeFilterSummary().length }}</span>
              }
            </span>
          }

          @if (showColumnPicker()) {
            <gl-table-column-picker
              [columns]="columns()"
              [visibleKeys]="visibleKeys()"
              (visibleKeysChange)="visibleKeysChange.emit($event)"
            />
          }

          @if (exportRequest()) {
            <p-button
              type="button"
              [text]="true"
              severity="secondary"
              icon="pi pi-download"
              [attr.aria-label]="exportLabel()"
              [title]="exportLabel()"
              [loading]="exportService.exporting()"
              (onClick)="exportService.download(exportRequest()!)"
            />
          }

          <!-- The page's own primary action, if it has one. It belongs in here rather than floating
               above the card: "Create user" acts on the list it sits over, and a button outside the
               card reads as belonging to the page instead of to the table. Last in the row, so the
               icon buttons stay grouped and the commitment sits at the end. -->
          <span class="gl-table-toolbar__cta">
            <ng-content select="[toolbar-actions]" />
          </span>
        </div>
      </div>
    </div>

    @if (showFiltersButton()) {
      <gl-table-filter-panel
        [open]="filtersOpen()"
        (openChange)="filtersOpen.set($event)"
        [activeFilterSummary]="activeFilterSummary()"
        (clearFilters)="clearFilters.emit()"
      >
        @if (filtersTemplate(); as template) {
          <ng-container [ngTemplateOutlet]="template" />
        }
      </gl-table-filter-panel>
    }
  `,
  styleUrl: './table-toolbar.component.scss',
})
export class TableToolbarComponent<T> {
  readonly title = input<string | null>(null);
  readonly description = input<string | null>(null);

  readonly searchable = input(false);
  readonly search = input('');
  readonly searchChange = output<string>();

  readonly showFiltersButton = input(false);
  readonly filtersTemplate = input<TemplateRef<unknown> | null>(null);
  readonly activeFilterSummary = input<readonly string[]>([]);
  readonly clearFilters = output<void>();

  readonly showColumnPicker = input(false);
  readonly columns = input<readonly DataTableColumn<T>[]>([]);
  readonly visibleKeys = input<ReadonlySet<string>>(new Set());
  readonly visibleKeysChange = output<ReadonlySet<string>>();

  readonly exportRequest = input<TableExportRequest | null>(null);

  readonly statusFilter = input<RecordStatusFilter | null>(null);
  readonly statusFilterChange = output<RecordStatusFilter>();

  protected readonly exportService = inject(TableExportService);
  protected readonly filtersOpen = signal(false);

  private readonly translate = inject(TranslateService);
  private readonly searchInput = new Subject<string>();

  constructor() {
    this.searchInput.pipe(debounceTime(SEARCH_DEBOUNCE_MS), takeUntilDestroyed()).subscribe((value) => this.searchChange.emit(value));
  }

  protected readonly filtersLabel = computed(() => {
    this.translate.currentLang();
    return translateFallback(this.translate, 'common.table.filters', 'Filters');
  });

  protected readonly exportLabel = computed(() => {
    this.translate.currentLang();
    return translateFallback(this.translate, 'common.exportCsv', 'Export CSV');
  });

  protected readonly searchPlaceholder = computed(() => {
    this.translate.currentLang();
    return translateFallback(this.translate, 'common.table.searchPlaceholder', 'Search...');
  });

  protected onSearchInput(value: string): void {
    this.searchInput.next(value);
  }
}
