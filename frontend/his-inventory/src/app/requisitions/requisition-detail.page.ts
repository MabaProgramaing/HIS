import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { PurchaseRequisition, RequisitionDecision } from './requisition.models';
import { RequisitionService } from './requisition.service';

/** P51: purchase requisition detail + lifecycle actions (submit / approval decision / cancel). */
@Component({
  selector: 'his-inventory-requisition-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    RouterLink,
    InventoryNavComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      @if (requisition(); as r) {
        <div class="requisition-detail">
          <p-button
            severity="secondary"
            [text]="true"
            icon="pi pi-arrow-left"
            [label]="'requisitions.backToList' | translate"
            routerLink="/requisitions"
          />

          <header class="requisition-detail__header">
            <div class="requisition-detail__title-row">
              <h1>{{ r.number }}</h1>
              <p-tag [value]="'requisitionStatus.' + r.status | translate" />
              @if (r.hasControlledItem) {
                <p-tag severity="warn" [value]="'requisitions.controlled' | translate" />
              }
            </div>
            @if (r.businessPurpose) {
              <p class="requisition-detail__purpose">{{ r.businessPurpose }}</p>
            }
            <dl class="requisition-detail__meta">
              <dt>{{ 'requisitions.priority' | translate }}</dt>
              <dd>{{ 'requisitionPriority.' + r.priority | translate }}</dd>
              <dt>{{ 'requisitions.estimatedTotal' | translate }}</dt>
              <dd>{{ r.estimatedTotal | number: '1.2-2' }}</dd>
              <dt>{{ 'common.createdAt' | translate }}</dt>
              <dd>{{ r.createdAt | date: 'medium' }}</dd>
              @if (r.submittedAt) {
                <dt>{{ 'requisitions.submittedAt' | translate }}</dt>
                <dd>{{ r.submittedAt | date: 'medium' }}</dd>
              }
              @if (r.approvalNote) {
                <dt>{{ 'requisitions.approvalNote' | translate }}</dt>
                <dd>{{ r.approvalNote }}</dd>
              }
            </dl>
          </header>

          <div class="requisition-detail__actions">
            @if (r.status === 'Draft') {
              @if (permissionService.hasPermission('inventory:requisitions:submit')) {
                <p-button [label]="'requisitions.submit' | translate" (onClick)="submit()" [loading]="acting()" />
              }
              @if (permissionService.hasPermission('inventory:requisitions:write')) {
                <p-button
                  severity="secondary"
                  [outlined]="true"
                  [label]="'requisitions.cancel' | translate"
                  (onClick)="cancel()"
                  [loading]="acting()"
                />
              }
            }
            @if (
              (r.status === 'Submitted' || r.status === 'PendingExternalApproval') &&
              permissionService.hasPermission('inventory:requisitions:approve')
            ) {
              <p-button [label]="'requisitions.approve' | translate" (onClick)="decide('Approve')" [loading]="acting()" />
              <p-button
                severity="danger"
                [outlined]="true"
                [label]="'requisitions.reject' | translate"
                (onClick)="decide('Reject')"
                [loading]="acting()"
              />
              <p-button
                severity="secondary"
                [outlined]="true"
                [label]="'requisitions.return' | translate"
                (onClick)="decide('Return')"
                [loading]="acting()"
              />
            }
          </div>

          <p-table [value]="r.lines" styleClass="inventory-table">
            <ng-template #header>
              <tr>
                <th>{{ 'common.item' | translate }}</th>
                <th>{{ 'requisitions.quantity' | translate }}</th>
                <th>{{ 'requisitions.urgency' | translate }}</th>
                <th>{{ 'requisitions.requiredBy' | translate }}</th>
                <th>{{ 'requisitions.justification' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-line>
              <tr>
                <td>{{ line.itemCode }} — {{ line.itemName }}</td>
                <td>{{ line.quantity }}</td>
                <td>{{ 'requisitionUrgency.' + line.urgency | translate }}</td>
                <td>{{ line.requiredByDate ? (line.requiredByDate | date: 'yyyy-MM-dd') : '—' }}</td>
                <td>{{ line.justification || '—' }}</td>
                <td>{{ 'requisitionLineStatus.' + line.lineStatus | translate }}</td>
              </tr>
            </ng-template>
          </p-table>
        </div>
      } @else if (loadError()) {
        <p class="requisition-detail__error">{{ loadError() }}</p>
      } @else {
        <p>{{ 'common.loading' | translate }}</p>
      }
    </gl-app-shell-layout>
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
