import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { InventoryAdjustmentStatus, InventoryAdjustmentSummary } from './adjustment.models';
import { AdjustmentService } from './adjustment.service';

const STATUS_SEVERITY: Record<InventoryAdjustmentStatus, 'secondary' | 'info' | 'success' | 'warn' | 'danger'> = {
  Draft: 'secondary',
  Proposed: 'info',
  PendingExternalApproval: 'warn',
  Authorized: 'info',
  Posted: 'success',
  Rejected: 'danger',
  Cancelled: 'secondary',
};

const STATUS_OPTIONS: (InventoryAdjustmentStatus | null)[] = [
  null,
  'Draft',
  'Proposed',
  'PendingExternalApproval',
  'Authorized',
  'Posted',
  'Rejected',
  'Cancelled',
];

/** P49: inventory adjustments list (spec §24). */
@Component({
  selector: 'his-inventory-adjustment-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    RouterLink,
    InventoryNavComponent,
    DatePipe,
    DecimalPipe,
    FormsModule,
    ButtonModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="adjustment-list">
        <header class="adjustment-list__header">
          <div>
            <h1>{{ 'adjustments.title' | translate }}</h1>
            <p class="adjustment-list__subtitle">{{ 'adjustments.subtitle' | translate }}</p>
          </div>
          @if (permissionService.hasPermission('inventory:adjustments:write')) {
            <p-button icon="pi pi-plus" [label]="'adjustments.newButton' | translate" routerLink="/adjustments/new" />
          }
        </header>

        <label class="adjustment-list__filter" for="adj-status">
          {{ 'common.status' | translate }}
          <p-select
            inputId="adj-status"
            [options]="statusOptions"
            [ngModel]="statusFilter()"
            (ngModelChange)="onStatusChange($event)"
            [placeholder]="'adjustments.allStatuses' | translate"
          >
            <ng-template #selectedItem let-v>{{ v ? ('adjustmentStatus.' + v | translate) : ('adjustments.allStatuses' | translate) }}</ng-template>
            <ng-template #item let-v>{{ v ? ('adjustmentStatus.' + v | translate) : ('adjustments.allStatuses' | translate) }}</ng-template>
          </p-select>
        </label>

        <p-table [value]="adjustments()" dataKey="id" [rowHover]="true" styleClass="inventory-table">
          <ng-template #header>
            <tr>
              <th>{{ 'adjustments.number' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
              <th>{{ 'adjustments.totalDifference' | translate }}</th>
              <th>{{ 'adjustments.valueImpact' | translate }}</th>
              <th>{{ 'common.createdAt' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-a>
            <tr class="adjustment-list__row" (click)="open(a)">
              <td>{{ a.number }}</td>
              <td><p-tag [severity]="severity(a.status)" [value]="'adjustmentStatus.' + a.status | translate" /></td>
              <td>{{ a.totalAbsoluteDifference }}</td>
              <td>{{ a.totalValueImpact | number: '1.2-2' }}</td>
              <td>{{ a.createdAt | date: 'medium' }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="5">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-sliders-h" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'adjustments.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'adjustments.emptySubtitle' | translate }}</p>
                  </div>
                </td>
            </tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './adjustment-list.page.scss',
})
export class AdjustmentListPage {
  private readonly adjustmentService = inject(AdjustmentService);
  private readonly router = inject(Router);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  protected readonly permissionService = inject(PermissionService);

  protected readonly adjustments = signal<InventoryAdjustmentSummary[]>([]);
  protected readonly statusFilter = signal<InventoryAdjustmentStatus | null>(null);
  protected readonly statusOptions = STATUS_OPTIONS;

  constructor() {
    this.load();
  }

  protected severity(s: InventoryAdjustmentStatus) {
    return STATUS_SEVERITY[s];
  }

  protected onStatusChange(s: InventoryAdjustmentStatus | null): void {
    this.statusFilter.set(s);
    this.load();
  }

  protected open(a: InventoryAdjustmentSummary): void {
    this.router.navigate(['/adjustments', a.id]);
  }

  private load(): void {
    this.adjustmentService.list(this.statusFilter()).subscribe({
      next: (list) => this.adjustments.set(list),
      error: () => this.toastService.error(this.translate.instant('adjustments.loadError')),
    });
  }
}
