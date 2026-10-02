import { ChangeDetectionStrategy, Component, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PermissionService } from '@greenland/his-shared';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { TableModule } from 'primeng/table';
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
  imports: [RouterLink, TableModule, TagModule, ButtonModule, TranslatePipe],
  template: `
    <section class="review__section">
      <h2>{{ 'review.dispenseHistory' | translate }}</h2>
      <p-table [value]="dispenses()" dataKey="id" styleClass="pharmacy-table">
        <ng-template #header>
          <tr>
            <th>{{ 'review.dispenseNumber' | translate }}</th>
            <th>{{ 'common.status' | translate }}</th>
            <th>{{ 'review.quantity' | translate }}</th>
            <th>{{ 'review.lot' | translate }}</th>
            <th>{{ 'review.dispensedBy' | translate }}</th>
            <th>{{ 'fulfilment.delivery' | translate }}</th>
            <th>{{ 'common.actions' | translate }}</th>
          </tr>
        </ng-template>
        <ng-template #body let-dispense>
          <tr>
            <td>{{ dispense.number }}</td>
            <td>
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
            </td>
            <td>{{ totalQuantity(dispense) }}</td>
            <td>{{ lotSummary(dispense) }}</td>
            <td>{{ dispense.dispensedByName }}</td>
            <td>
              @if (dispense.deliveredAt) {
                <p-tag severity="success" [value]="'fulfilment.delivered' | translate" />
              } @else {
                <span class="review__meta">{{ 'fulfilment.inPharmacy' | translate }}</span>
              }
            </td>
            <td>
              @if (dispense.status === 'StockIssuePending' && canDispense()) {
                <p-button
                  [text]="true"
                  severity="danger"
                  icon="pi pi-replay"
                  [label]="'review.retryStockIssue' | translate"
                  [disabled]="retryingIssue()"
                  (onClick)="retryStockIssue.emit(dispense)"
                />
              }
              @if (!dispense.deliveredAt && canDeliver()) {
                <p-button
                  [text]="true"
                  [label]="'fulfilment.markDelivered' | translate"
                  (onClick)="markDelivered.emit(dispense)"
                />
              }
              @if (canReturn()) {
                <p-button [text]="true" [label]="'returns.record' | translate" (onClick)="recordReturn.emit(dispense)" />
              }
              @if (canReverse() && isReversible(dispense)) {
                <p-button
                  [text]="true"
                  severity="danger"
                  icon="pi pi-undo"
                  [label]="'reversal.action' | translate"
                  (onClick)="reverse.emit(dispense)"
                />
              }
              @if (canPrintLabels()) {
                <p-button
                  [text]="true"
                  icon="pi pi-print"
                  [label]="'labels.print' | translate"
                  [routerLink]="['/dispenses', dispense.id, 'labels']"
                />
              }
            </td>
          </tr>
        </ng-template>
      </p-table>
    </section>
  `,
  styleUrl: './order-review.page.scss',
})
export class ReviewDispenseHistoryComponent {
  private readonly permissionService = inject(PermissionService);

  readonly dispenses = input.required<Dispense[]>();

  /** Blocks a second click while the page is retrying, which is the page's state, not this one's. */
  readonly retryingIssue = input(false);

  readonly retryStockIssue = output<Dispense>();
  readonly markDelivered = output<Dispense>();
  readonly recordReturn = output<Dispense>();
  readonly reverse = output<Dispense>();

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
