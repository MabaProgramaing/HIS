import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Observable } from 'rxjs';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { InventoryAdjustment } from './adjustment.models';
import { AdjustmentService } from './adjustment.service';

/** P49: inventory adjustment detail + lifecycle actions (propose / authorize / post / cancel). */
@Component({
  selector: 'his-inventory-adjustment-detail-page',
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

      @if (adjustment(); as a) {
        <div class="adjustment-detail">
          <p-button
            severity="secondary"
            [text]="true"
            icon="pi pi-arrow-left"
            [label]="'adjustments.backToList' | translate"
            routerLink="/adjustments"
          />

          <header class="adjustment-detail__header">
            <div class="adjustment-detail__title-row">
              <h1>{{ a.number }}</h1>
              <p-tag [value]="'adjustmentStatus.' + a.status | translate" />
            </div>
            @if (a.note) {
              <p class="adjustment-detail__note">{{ a.note }}</p>
            }
            <dl class="adjustment-detail__meta">
              <dt>{{ 'adjustments.totalDifference' | translate }}</dt>
              <dd>{{ a.totalAbsoluteDifference }}</dd>
              <dt>{{ 'adjustments.valueImpact' | translate }}</dt>
              <dd>{{ a.totalValueImpact | number: '1.2-2' }}</dd>
              <dt>{{ 'common.createdAt' | translate }}</dt>
              <dd>{{ a.createdAt | date: 'medium' }}</dd>
              @if (a.postedAt) {
                <dt>{{ 'adjustments.postedAt' | translate }}</dt>
                <dd>{{ a.postedAt | date: 'medium' }}</dd>
              }
            </dl>
          </header>

          <div class="adjustment-detail__actions">
            @if (a.status === 'Draft' && permissionService.hasPermission('inventory:adjustments:write')) {
              <p-button [label]="'adjustments.propose' | translate" (onClick)="act('propose')" [loading]="acting()" />
              <p-button
                severity="secondary"
                [outlined]="true"
                [label]="'adjustments.cancel' | translate"
                (onClick)="act('cancel')"
                [loading]="acting()"
              />
            }
            @if (
              (a.status === 'Proposed' || a.status === 'PendingExternalApproval') &&
              permissionService.hasPermission('inventory:adjustments:authorize')
            ) {
              <p-button [label]="'adjustments.authorize' | translate" (onClick)="act('authorize')" [loading]="acting()" />
            }
            @if (a.status === 'Authorized' && permissionService.hasPermission('inventory:adjustments:authorize')) {
              <p-button [label]="'adjustments.postToLedger' | translate" (onClick)="act('post')" [loading]="acting()" />
            }
          </div>

          <p-table [value]="a.lines" styleClass="inventory-table">
            <ng-template #header>
              <tr>
                <th>{{ 'common.item' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th>{{ 'adjustments.before' | translate }}</th>
                <th>{{ 'adjustments.after' | translate }}</th>
                <th>{{ 'adjustments.difference' | translate }}</th>
                <th>{{ 'adjustments.reasonCode' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-line>
              <tr>
                <td>{{ line.itemCode }}</td>
                <td>{{ line.stockStatus }}</td>
                <td>{{ line.beforeQuantity }}</td>
                <td>{{ line.afterQuantity }}</td>
                <td>{{ line.differenceQuantity }}</td>
                <td>{{ 'adjustmentReason.' + line.reasonCode | translate }}</td>
              </tr>
            </ng-template>
          </p-table>
        </div>
      } @else if (loadError()) {
        <p class="adjustment-detail__error">{{ loadError() }}</p>
      } @else {
        <p>{{ 'common.loading' | translate }}</p>
      }
    </gl-app-shell-layout>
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
