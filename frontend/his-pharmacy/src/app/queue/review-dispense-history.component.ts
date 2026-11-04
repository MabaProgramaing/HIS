import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { Router } from '@angular/router';
import { DataTableCellDirective, DataTableComponent, PermissionService, type DataTableColumn, type DataTableRowAction } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { TagModule } from 'primeng/tag';
import { isDispenseReversible } from './dispense-reversal';
import { Dispense } from './queue.models';

/**
 * What has already been dispensed against this order, and what can still be done about each one.
 *
 * Lifted out of `order-review.page.ts` alongside the returns table. Every action here stays the
 * page's: this renders the row and raises an event, and the page still owns the reversal reason,
 * the witness, the retry and the delivery record. Nothing is decided here, so what could go wrong
 * in the move is a button wired to the wrong handler -- which is why every one of the five has a
 * test naming the dispense it emits.
 */
@Component({
  selector: 'his-pharmacy-review-dispense-history',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DataTableCellDirective, DataTableComponent, TagModule, TranslatePipe],
  template: `
    <section class="review__section">
      <h2>{{ 'review.dispenseHistory' | translate }}</h2>
      <gl-data-table [items]="dispenses()" [columns]="columns()" [lazy]="false" [rowKey]="'id'" [rowActions]="rowActions()">
        <ng-template glCell="status" let-dispense>
          @if (dispense.status === 'Reversed') {
            <p-tag severity="danger" [value]="'reversal.statusTag' | translate" />
            <div class="review__meta">
              {{
                'reversal.statusLine'
                  | translate: { by: dispense.reversedByName ?? '', reason: dispense.reversalReason ?? '' }
              }}
              @if (dispense.reversalWitnessName) {
                · {{ 'reversal.witnessedBy' | translate: { witness: dispense.reversalWitnessName } }}
              }
            </div>
          } @else if (dispense.status === 'StockIssuePending') {
            <p-tag severity="danger" [value]="'review.stockIssuePending' | translate" />
            <div class="review__meta">
              {{ dispense.stockCommitError }}
              · {{ 'review.stockIssueAttempts' | translate: { count: dispense.stockIssueAttemptCount } }}
            </div>
          } @else {
            {{ dispense.status }}
          }
        </ng-template>
        <ng-template glCell="delivery" let-dispense>
          @if (dispense.deliveredAt) {
            <p-tag severity="success" [value]="'fulfilment.delivered' | translate" />
          } @else {
            <span class="review__meta">{{ 'fulfilment.inPharmacy' | translate }}</span>
          }
        </ng-template>
      </gl-data-table>
    </section>
  `,
  styleUrl: './order-review.page.scss',
})
export class ReviewDispenseHistoryComponent {
  private readonly permissionService = inject(PermissionService);
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);

  readonly dispenses = input.required<Dispense[]>();

  /** Blocks a second click while the page is retrying, which is the page's state, not this one's. */
  readonly retryingIssue = input(false);

  readonly retryStockIssue = output<Dispense>();
  readonly markDelivered = output<Dispense>();
  readonly recordReturn = output<Dispense>();
  readonly reverse = output<Dispense>();

  protected readonly columns = computed<DataTableColumn<Dispense>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('review.dispenseNumber'), alwaysVisible: true, cell: (row) => row.number },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'quantity', header: this.translate.instant('review.quantity'), cell: (row) => String(this.totalQuantity(row)) },
      { key: 'lot', header: this.translate.instant('review.lot'), cell: (row) => this.lotSummary(row) },
      { key: 'dispensedBy', header: this.translate.instant('review.dispensedBy'), cell: (row) => row.dispensedByName },
      { key: 'delivery', header: this.translate.instant('fulfilment.delivery'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<Dispense>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-replay',
        label: this.translate.instant('review.retryStockIssue'),
        severity: 'danger',
        visible: (row) => row.status === 'StockIssuePending' && this.canDispense(),
        disabled: () => this.retryingIssue(),
        onClick: (row) => this.retryStockIssue.emit(row),
      },
      {
        icon: 'pi pi-check',
        label: this.translate.instant('fulfilment.markDelivered'),
        visible: (row) => !row.deliveredAt && this.canDeliver(),
        onClick: (row) => this.markDelivered.emit(row),
      },
      {
        icon: 'pi pi-inbox',
        label: this.translate.instant('returns.record'),
        visible: () => this.canReturn(),
        onClick: (row) => this.recordReturn.emit(row),
      },
      {
        icon: 'pi pi-undo',
        label: this.translate.instant('reversal.action'),
        severity: 'danger',
        visible: (row) => this.canReverse() && this.isReversible(row),
        onClick: (row) => this.reverse.emit(row),
      },
      {
        icon: 'pi pi-print',
        label: this.translate.instant('labels.print'),
        visible: () => this.canPrintLabels(),
        onClick: (row) => this.router.navigate(['/dispenses', row.id, 'labels']),
      },
    ];
  });

  protected canDispense(): boolean {
    return this.permissionService.hasPermission('pharmacy:dispensing:dispense');
  }

  protected canDeliver(): boolean {
    return this.permissionService.hasPermission('pharmacy:dispensing:deliver');
  }

  protected canReturn(): boolean {
    return this.permissionService.hasPermission('pharmacy:returns:record');
  }

  protected canReverse(): boolean {
    return this.permissionService.hasPermission('pharmacy:dispense:reverse');
  }

  protected canPrintLabels(): boolean {
    return this.permissionService.hasPermission('pharmacy:dispense:label');
  }

  /** The same rule the server applies: only a finalized dispense can be reversed. */
  protected isReversible(dispense: Dispense): boolean {
    return isDispenseReversible(dispense);
  }

  protected totalQuantity(dispense: Dispense): number {
    return dispense.lines.reduce((sum, line) => sum + line.quantity, 0);
  }

  protected lotSummary(dispense: Dispense): string {
    return dispense.lines.map((line) => line.lotNumber ?? '—').join(', ');
  }
}
