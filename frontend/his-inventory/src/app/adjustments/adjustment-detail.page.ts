import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { SkeletonModule } from 'primeng/skeleton';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Observable } from 'rxjs';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { RecordActionsComponent } from '../shared/record-actions.component';
import { RecordActions } from '../shared/record-actions';
import { InventoryAdjustment } from './adjustment.models';
import { AdjustmentService } from './adjustment.service';

/** P49: inventory adjustment detail + lifecycle actions (propose / authorize / post / cancel). */
@Component({
  selector: 'his-inventory-adjustment-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    InventoryPageComponent,
    InventoryDetailPageComponent,
    RecordActionsComponent,
    SkeletonModule,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <his-inventory-page bare>
      @if (adjustment(); as a) {
        <his-inventory-detail-page
          [title]="a.number"
          [subtitle]="a.note || ''"
          backLink="/adjustments"
          [backLabel]="'adjustments.backToList' | translate"
        >
          <p-tag detail-status [value]="'adjustmentStatus.' + a.status | translate" />

          <his-inventory-record-actions detail-actions [actions]="actions()" />

          <ng-container detail-facts>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'adjustments.totalDifference' | translate }}</span>
              <span class="inventory-facts__value">{{ a.totalAbsoluteDifference }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'adjustments.valueImpact' | translate }}</span>
              <span class="inventory-facts__value">{{ a.totalValueImpact | number: '1.2-2' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'common.createdAt' | translate }}</span>
              <span class="inventory-facts__value">{{ a.createdAt | date: 'medium' }}</span>
            </div>
            @if (a.postedAt) {
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'adjustments.postedAt' | translate }}</span>
                <span class="inventory-facts__value">{{ a.postedAt | date: 'medium' }}</span>
              </div>
            }
          </ng-container>

          <p-table [value]="a.lines" styleClass="inventory-table">
            <ng-template #header>
              <tr>
                <th>{{ 'common.item' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th class="inventory-numeric">{{ 'adjustments.before' | translate }}</th>
                <th class="inventory-numeric">{{ 'adjustments.after' | translate }}</th>
                <th class="inventory-numeric">{{ 'adjustments.difference' | translate }}</th>
                <th>{{ 'adjustments.reasonCode' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-line>
              <tr>
                <td>{{ line.itemCode }}</td>
                <td>{{ line.stockStatus }}</td>
                <td class="inventory-numeric">{{ line.beforeQuantity }}</td>
                <td class="inventory-numeric">{{ line.afterQuantity }}</td>
                <td class="inventory-numeric">{{ line.differenceQuantity }}</td>
                <td>{{ 'adjustmentReason.' + line.reasonCode | translate }}</td>
              </tr>
            </ng-template>
          </p-table>
        </his-inventory-detail-page>
      } @else if (loadError(); as error) {
        <div class="inventory-empty">
          <p class="inventory-empty__title">{{ error }}</p>
          <a routerLink="/adjustments">{{ 'adjustments.backToList' | translate }}</a>
        </div>
      } @else {
        <div class="inventory-skeleton" aria-busy="true">
          <p-skeleton height="2rem" width="18rem" />
          <p-skeleton height="4rem" />
          <p-skeleton height="20rem" />
        </div>
      }
    </his-inventory-page>
  `,
  styleUrl: './adjustment-detail.page.scss',
})
export class AdjustmentDetailPage {
  private readonly adjustmentService = inject(AdjustmentService);
  private readonly route = inject(ActivatedRoute);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  protected readonly permissionService = inject(PermissionService);

  protected readonly adjustment = signal<InventoryAdjustment | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly acting = signal(false);

  private id = '';

  constructor() {
    this.id = this.route.snapshot.paramMap.get('id') ?? '';
    if (this.id) {
      this.load();
    }
  }

  /**
   * An adjustment moves Draft -> Proposed -> Authorized -> Posted, and each stop has exactly one
   * expected next step. The page used to render whichever transitions the status allowed as
   * equal-weight peers, so a Draft showed Propose and Cancel side by side with nothing saying which
   * one the person was there to do.
   */
  protected readonly actions = computed<RecordActions>(() => {
    const a = this.adjustment();

    if (!a) {
      return { primary: null, overflow: [] };
    }

    const canWrite = this.permissionService.hasPermission('inventory:adjustments:write');
    const canAuthorize = this.permissionService.hasPermission('inventory:adjustments:authorize');
    const busy = this.acting();

    switch (a.status) {
      case 'Draft':
        return {
          primary: canWrite ? { labelKey: 'adjustments.propose', busy, run: () => this.act('propose') } : null,
          // Cancelling discards the adjustment, so it goes in the overflow rather than beside the
          // action the person actually came here for.
          overflow: canWrite
            ? [
                {
                  label: this.translate.instant('adjustments.cancel'),
                  icon: 'pi pi-times',
                  styleClass: 'inventory-menu-item--danger',
                  command: () => this.act('cancel'),
                },
              ]
            : [],
        };

      case 'Proposed':
      case 'PendingExternalApproval':
        return {
          primary: canAuthorize ? { labelKey: 'adjustments.authorize', busy, run: () => this.act('authorize') } : null,
          overflow: [],
        };

      case 'Authorized':
        return {
          primary: canAuthorize ? { labelKey: 'adjustments.postToLedger', busy, run: () => this.act('post') } : null,
          overflow: [],
        };

      default:
        // Posted and Cancelled are terminal. A filled button that does nothing is worse than none.
        return { primary: null, overflow: [] };
    }
  });

  protected act(action: 'propose' | 'authorize' | 'post' | 'cancel'): void {
    this.acting.set(true);
    const call: Record<typeof action, () => Observable<void>> = {
      propose: () => this.adjustmentService.propose(this.id),
      authorize: () => this.adjustmentService.authorize(this.id),
      post: () => this.adjustmentService.post(this.id),
      cancel: () => this.adjustmentService.cancel(this.id),
    };
    call[action]().subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('adjustments.actionSuccess'));
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('adjustments.actionError'));
        this.acting.set(false);
      },
    });
  }

  private load(): void {
    this.adjustmentService.getById(this.id).subscribe({
      next: (a) => {
        this.adjustment.set(a);
        this.loadError.set(null);
      },
      error: () => {
        this.toastService.error(this.translate.instant('adjustments.loadError'));
        this.loadError.set(this.translate.instant('adjustments.loadError'));
      },
    });
  }
}
