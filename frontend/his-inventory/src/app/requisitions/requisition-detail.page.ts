import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { MessageModule } from 'primeng/message';
import { SkeletonModule } from 'primeng/skeleton';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { RecordActionsComponent } from '../shared/record-actions.component';
import { RecordActions } from '../shared/record-actions';
import { PurchaseRequisition, RequisitionDecision } from './requisition.models';
import { RequisitionService } from './requisition.service';

/** P51: purchase requisition detail + lifecycle actions (submit / approval decision / cancel). */
@Component({
  selector: 'his-inventory-requisition-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    InventoryPageComponent,
    InventoryDetailPageComponent,
    RecordActionsComponent,
    MessageModule,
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
      @if (requisition(); as r) {
        <his-inventory-detail-page
          [title]="r.number"
          backLink="/requisitions"
          [backLabel]="'requisitions.backToList' | translate"
        >
          <ng-container detail-status>
            <p-tag severity="secondary" [value]="'requisitionStatus.' + r.status | translate" />
            @if (r.hasControlledItem) {
              <p-tag severity="warn" [value]="'requisitions.controlled' | translate" />
            }
          </ng-container>

          <his-inventory-record-actions detail-actions [actions]="actions()" />

          <ng-container detail-facts>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'requisitions.priority' | translate }}</span>
              <span class="inventory-facts__value">{{ 'requisitionPriority.' + r.priority | translate }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'requisitions.estimatedTotal' | translate }}</span>
              <span class="inventory-facts__value">{{ r.estimatedTotal | number: '1.2-2' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'common.createdAt' | translate }}</span>
              <span class="inventory-facts__value">{{ r.createdAt | date: 'medium' }}</span>
            </div>
            @if (r.submittedAt) {
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'requisitions.submittedAt' | translate }}</span>
                <span class="inventory-facts__value">{{ r.submittedAt | date: 'medium' }}</span>
              </div>
            }
          </ng-container>

          <!-- The business purpose is the case being made, and an approver reads it before anything
               else; it was a muted line under the title. The approval note is the answer that came
               back, which matters most on a returned or rejected requisition. -->
          <ng-container detail-banners>
            @if (r.businessPurpose) {
              <p-message severity="info" [closable]="false">{{ r.businessPurpose }}</p-message>
            }
            @if (r.approvalNote) {
              <p-message severity="warn" [closable]="false">
                {{ 'requisitions.approvalNote' | translate }}: {{ r.approvalNote }}
              </p-message>
            }
          </ng-container>

          <p-table [value]="r.lines" styleClass="inventory-table">
            <ng-template #header>
              <tr>
                <th>{{ 'common.item' | translate }}</th>
                <th class="inventory-numeric">{{ 'requisitions.quantity' | translate }}</th>
                <th>{{ 'requisitions.urgency' | translate }}</th>
                <th>{{ 'requisitions.requiredBy' | translate }}</th>
                <th>{{ 'requisitions.justification' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-line>
              <tr>
                <td>
                  <div class="inventory-identity">
                    <span class="inventory-identity__primary">{{ line.itemCode }}</span>
                    <span class="inventory-identity__secondary">{{ line.itemName }}</span>
                  </div>
                </td>
                <td class="inventory-numeric">{{ line.quantity }}</td>
                <td>{{ 'requisitionUrgency.' + line.urgency | translate }}</td>
                <td>{{ line.requiredByDate ? (line.requiredByDate | date: 'yyyy-MM-dd') : '&mdash;' }}</td>
                <td>{{ line.justification || '&mdash;' }}</td>
                <td>{{ 'requisitionLineStatus.' + line.lineStatus | translate }}</td>
              </tr>
            </ng-template>
          </p-table>
        </his-inventory-detail-page>
      } @else if (loadError(); as error) {
        <div class="inventory-empty">
          <p class="inventory-empty__title">{{ error }}</p>
          <a routerLink="/requisitions">{{ 'requisitions.backToList' | translate }}</a>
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
  styleUrl: './requisitions.page.scss',
})
export class RequisitionDetailPage {
  private readonly requisitionService = inject(RequisitionService);
  private readonly route = inject(ActivatedRoute);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  protected readonly permissionService = inject(PermissionService);

  protected readonly requisition = signal<PurchaseRequisition | null>(null);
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
   * An approver looking at a submitted requisition had Approve, Reject and Return offered as three
   * buttons of near-equal weight. Approving is the expected outcome and the one the queue is sized
   * for; rejecting and returning are the exceptions, so they move behind the overflow -- with
   * Reject last, since it ends the request.
   */
  protected readonly actions = computed<RecordActions>(() => {
    const r = this.requisition();

    if (!r) {
      return { primary: null, overflow: [] };
    }

    const busy = this.acting();

    if (r.status === 'Draft') {
      return {
        primary: this.permissionService.hasPermission('inventory:requisitions:submit')
          ? { labelKey: 'requisitions.submit', busy, run: () => this.submit() }
          : null,
        overflow: this.permissionService.hasPermission('inventory:requisitions:write')
          ? [
              {
                label: this.translate.instant('requisitions.cancel'),
                icon: 'pi pi-times',
                styleClass: 'inventory-menu-item--danger',
                command: () => this.cancel(),
              },
            ]
          : [],
      };
    }

    const awaitingDecision = r.status === 'Submitted' || r.status === 'PendingExternalApproval';

    if (awaitingDecision && this.permissionService.hasPermission('inventory:requisitions:approve')) {
      return {
        primary: { labelKey: 'requisitions.approve', busy, run: () => this.decide('Approve') },
        overflow: [
          {
            label: this.translate.instant('requisitions.return'),
            icon: 'pi pi-reply',
            command: () => this.decide('Return'),
          },
          {
            label: this.translate.instant('requisitions.reject'),
            icon: 'pi pi-ban',
            styleClass: 'inventory-menu-item--danger',
            command: () => this.decide('Reject'),
          },
        ],
      };
    }

    return { primary: null, overflow: [] };
  });

  protected submit(): void {
    this.run(this.requisitionService.submit(this.id));
  }

  protected cancel(): void {
    this.run(this.requisitionService.cancel(this.id));
  }

  protected decide(decision: RequisitionDecision): void {
    this.run(this.requisitionService.decision(this.id, decision, null));
  }

  private run(call: ReturnType<RequisitionService['submit']>): void {
    this.acting.set(true);
    call.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('requisitions.actionSuccess'));
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('requisitions.actionError'));
        this.acting.set(false);
      },
    });
  }

  private load(): void {
    this.requisitionService.getById(this.id).subscribe({
      next: (r) => {
        this.requisition.set(r);
        this.loadError.set(null);
      },
      error: () => {
        this.toastService.error(this.translate.instant('requisitions.loadError'));
        this.loadError.set(this.translate.instant('requisitions.loadError'));
      },
    });
  }
}
