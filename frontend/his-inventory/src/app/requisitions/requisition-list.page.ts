import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { PurchaseRequisitionStatus, PurchaseRequisitionSummary } from './requisition.models';
import { RequisitionService } from './requisition.service';

const STATUS_SEVERITY: Record<PurchaseRequisitionStatus, 'secondary' | 'info' | 'success' | 'warn' | 'danger'> = {
  Draft: 'secondary',
  Submitted: 'info',
  PendingExternalApproval: 'warn',
  Approved: 'success',
  Rejected: 'danger',
  Returned: 'warn',
  Sourcing: 'info',
  Closed: 'secondary',
  Cancelled: 'secondary',
};

const STATUS_OPTIONS: (PurchaseRequisitionStatus | null)[] = [
  null,
  'Draft',
  'Submitted',
  'PendingExternalApproval',
  'Approved',
  'Rejected',
  'Returned',
  'Sourcing',
  'Closed',
  'Cancelled',
];

/** P51: purchase requisitions list (spec §6.1). */
@Component({
  selector: 'his-inventory-requisition-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    RouterLink,
    InventoryNavComponent,
    DatePipe,
    DecimalPipe,
    FormsModule,
    ButtonModule,
    CheckboxModule,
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

      <div class="requisition-list">
        <header class="requisition-list__header">
          <div>
            <h1>{{ 'requisitions.title' | translate }}</h1>
            <p class="requisition-list__subtitle">{{ 'requisitions.subtitle' | translate }}</p>
          </div>
          @if (permissionService.hasPermission('inventory:requisitions:write')) {
            <p-button icon="pi pi-plus" [label]="'requisitions.newButton' | translate" routerLink="/requisitions/new" />
          }
        </header>

        <div class="requisition-list__filters">
          <label class="requisition-list__filter" for="req-status">
            {{ 'common.status' | translate }}
            <p-select
              inputId="req-status"
              [options]="statusOptions"
              [ngModel]="statusFilter()"
              (ngModelChange)="onStatusChange($event)"
              [placeholder]="'requisitions.allStatuses' | translate"
            >
              <ng-template #selectedItem let-v>{{ v ? ('requisitionStatus.' + v | translate) : ('requisitions.allStatuses' | translate) }}</ng-template>
              <ng-template #item let-v>{{ v ? ('requisitionStatus.' + v | translate) : ('requisitions.allStatuses' | translate) }}</ng-template>
            </p-select>
          </label>
          <label class="requisition-list__filter" for="req-mine">
            <p-checkbox inputId="req-mine" [ngModel]="mineOnly()" (ngModelChange)="onMineChange($event)" [binary]="true" />
            {{ 'requisitions.mineOnly' | translate }}
          </label>
        </div>

        <p-table [value]="requisitions()" dataKey="id" [rowHover]="true" styleClass="inventory-table">
          <ng-template #header>
            <tr>
              <th>{{ 'requisitions.number' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
              <th>{{ 'requisitions.priority' | translate }}</th>
              <th>{{ 'requisitions.controlled' | translate }}</th>
              <th>{{ 'requisitions.estimatedTotal' | translate }}</th>
              <th>{{ 'common.createdAt' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-r>
            <tr class="requisition-list__row" (click)="open(r)">
              <td>{{ r.number }}</td>
              <td><p-tag [severity]="severity(r.status)" [value]="'requisitionStatus.' + r.status | translate" /></td>
              <td>{{ 'requisitionPriority.' + r.priority | translate }}</td>
              <td>
                @if (r.hasControlledItem) {
                  <p-tag severity="warn" [value]="'requisitions.controlled' | translate" />
                }
              </td>
              <td>{{ r.estimatedTotal | number: '1.2-2' }}</td>
              <td>{{ r.createdAt | date: 'medium' }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="6">{{ 'common.noResults' | translate }}</td>
            </tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
})
export class RequisitionListPage {
  private readonly requisitionService = inject(RequisitionService);
  private readonly router = inject(Router);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  protected readonly permissionService = inject(PermissionService);

  protected readonly requisitions = signal<PurchaseRequisitionSummary[]>([]);
  protected readonly statusFilter = signal<PurchaseRequisitionStatus | null>(null);
  protected readonly mineOnly = signal(false);
  protected readonly statusOptions = STATUS_OPTIONS;

  constructor() {
    this.load();
  }

  protected severity(s: PurchaseRequisitionStatus) {
    return STATUS_SEVERITY[s];
  }

  protected onStatusChange(s: PurchaseRequisitionStatus | null): void {
    this.statusFilter.set(s);
    this.load();
  }

  protected onMineChange(v: boolean): void {
    this.mineOnly.set(v);
    this.load();
  }

  protected open(r: PurchaseRequisitionSummary): void {
    this.router.navigate(['/requisitions', r.id]);
  }

  private load(): void {
    this.requisitionService.list(this.statusFilter(), null, this.mineOnly()).subscribe({
      next: (list) => this.requisitions.set(list),
      error: () => this.toastService.error(this.translate.instant('requisitions.loadError')),
    });
  }
}
