import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { ListExportRequest, ListExportService } from './list-export.service';
import { ButtonModule } from 'primeng/button';

/**
 * The body of a list screen: filters, a result bar, the table, and whatever comes after it.
 *
 * Twenty-two list pages plus a dozen report screens all assemble the same five things in the same
 * order, and every one of them did it slightly differently -- which is the bulk of the 5,600 lines
 * of page-local SCSS. A mixin could not fix that because a mixin can be forgotten; that lesson is
 * already written into `inventory-page.component.ts`, and this applies it one level down.
 *
 * Slot-based rather than schema-based, deliberately. A `columns: ColumnDef[]` API would need a
 * template escape hatch on nearly every column here -- two-line identity cells, status tags,
 * right-aligned numerics, row kebabs -- and would end up more complex than the markup it replaced.
 * So the page keeps its own `<p-table>` and this owns everything around it.
 *
 * What it owns, and why each one was worth centralising:
 *
 * - **The result bar.** Count, active filters, and a way to clear them. No page had all three, and
 *   several had none, so "why is this list empty" was only answerable by re-reading every control.
 * - **The empty / loading / error triad.** Empty was the one state pages did consistently; loading
 *   was improvised three ways and error was usually a toast that vanished, leaving a blank table
 *   indistinguishable from "no results".
 * - **Cursor paging.** `hasMore` plus a Load more button, never a page number -- the API returns a
 *   cursor and no total, so numbered pages would be a fiction.
 *
 * Usage:
 *
 *   <his-inventory-list-page [loading]="loading()" [isEmpty]="!rows().length"
 *                            [resultCount]="rows().length" [hasMore]="hasMore()"
 *                            (loadMore)="load(false)" (retry)="load(true)">
 *     <ng-container filters>...</ng-container>
 *     <ng-container kpis>...</ng-container>
 *     <p-table ...>...</p-table>
 *   </his-inventory-list-page>
 */
@Component({
  selector: 'his-inventory-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule, TranslatePipe],
  template: `
    <ng-content select="[kpis]" />

    <div class="inventory-list__filters">
      <ng-content select="[filters]" />
    </div>

    <!-- The result bar answers three questions no page answered together: how many came back, what
         is narrowing it, and how do I undo that. -->
    @if (!error()) {
      <div class="inventory-list__results">
        <p class="inventory-list__count" aria-live="polite">
          @if (loading()) {
            &nbsp;
          } @else {
            <!-- "20 of 143" when the endpoint counts, a plain count when it does not. The two are
                 different statements and the bar must not blur them: a loaded count presented as a
                 total is the defect this whole change exists to remove. -->
            @if (totalCount() !== undefined && totalCount()! > resultCount()) {
              {{ 'common.resultsOfTotal' | translate: { count: resultCount(), total: totalCount() } }}
            } @else if (totalCount() !== undefined) {
              {{ 'common.resultsFiltered' | translate: { count: totalCount() } }}
            } @else {
              {{ 'common.resultsLoaded' | translate: { count: resultCount() } }}
            }
          }
        </p>

        @if (filterSummary().length) {
          <div class="inventory-list__chips">
            @for (chip of filterSummary(); track chip) {
              <span class="inventory-list__chip">{{ chip }}</span>
            }
            <p-button
              type="button"
              severity="secondary"
              [text]="true"
              size="small"
              [label]="'common.clearFilters' | translate"
              (onClick)="clearFilters.emit()"
            />
          </div>
        }

        @if (exportRequest(); as request) {
          <!-- The whole filtered list from the server, not the rows on screen: see ListExportService. -->
          <p-button
            type="button"
            severity="secondary"
            [outlined]="true"
            size="small"
            icon="pi pi-download"
            [label]="'common.exportCsv' | translate"
            [loading]="exportService.exporting()"
            [disabled]="loading() || resultCount() === 0"
            (onClick)="exportService.download(request)"
          />
        }
      </div>
    }

    @if (error()) {
      <!-- An inline error rather than a toast. A toast disappears and leaves an empty table behind
           it, which reads exactly like "no results" -- the one thing it must not be mistaken for. -->
      <div class="inventory-empty">
        <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
        <p class="inventory-empty__title">{{ 'common.loadFailedTitle' | translate }}</p>
        <p class="inventory-empty__subtitle">{{ error() }}</p>
        <p-button
          type="button"
          severity="secondary"
          [outlined]="true"
          [label]="'common.retry' | translate"
          (onClick)="retry.emit()"
        />
      </div>
    } @else {
      <div class="inventory-list__card">
        <ng-content />
      </div>

      @if (hasMore() && !loading()) {
        <div class="inventory-list__more">
          <p-button
            type="button"
            severity="secondary"
            [outlined]="true"
            [label]="'common.loadMore' | translate"
            (onClick)="loadMore.emit()"
          />
        </div>
      }
    }
  `,
  styleUrl: './inventory-list-page.component.scss',
})
export class InventoryListPageComponent {
  readonly loading = input(false);

  /** Rows currently held. Deliberately not a total -- the API has no total to report. */
  readonly resultCount = input(0);

  /**
   * How many rows match the filters in total, when the endpoint reports it.
   *
   * Left undefined the bar says "N loaded" instead of "N results", because under cursor paging a
   * count of the rows on screen is not a total and must not be dressed as one.
   */
  readonly totalCount = input<number | undefined>(undefined);

  readonly hasMore = input(false);

  /** Message to show inline when the load failed. Null when it did not. */
  readonly error = input<string | null>(null);

  /**
   * Human-readable descriptions of the filters currently narrowing the list, shown as chips. This
   * is what makes an unexpectedly short list explicable rather than alarming.
   */
  readonly filterSummary = input<readonly string[]>([]);

  /** When set, the result bar offers Export CSV: the same list, every row, from the server. */
  readonly exportRequest = input<ListExportRequest | null>(null);

  protected readonly exportService = inject(ListExportService);

  readonly loadMore = output<void>();
  readonly retry = output<void>();
  readonly clearFilters = output<void>();

  protected readonly hasFilters = computed(() => this.filterSummary().length > 0);
}
