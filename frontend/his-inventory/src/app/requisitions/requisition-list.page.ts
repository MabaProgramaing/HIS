import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import {PermissionService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { ListExportRequest } from '../shared/list-export.service';
import { ClickableRowDirective } from '../shared/clickable-row.directive';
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
    ClickableRowDirective,
    InventoryPageComponent,
    InventoryListPageComponent,
    RouterLink,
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
    <his-inventory-page
      [title]="'requisitions.title' | translate"
      [subtitle]="'requisitions.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:requisitions:write')) {
        <p-button
          actions
          icon="pi pi-plus"
          [label]="'requisitions.newButton' | translate"
          routerLink="/requisitions/new"
        />
      }

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="requisitions().length"
        [error]="loadError()"
        [filterSummary]="filterSummary()"
        [exportRequest]="exportRequest()"
        (retry)="reload()"
        (clearFilters)="clearFilters()"
      >
        <ng-container filters>
          <div class="inventory-field">
            <label for="req-status">{{ 'common.status' | translate }}</label>
            <p-select
              inputId="req-status"
              [options]="statusOptions"
              [ngModel]="statusFilter()"
              (ngModelChange)="onStatusChange($event)"
              [placeholder]="'requisitions.allStatuses' | translate"
            >
              <ng-template #selectedItem let-v>{{
                v ? ('requisitionStatus.' + v | translate) : ('requisitions.allStatuses' | translate)
              }}</ng-template>
              <ng-template #item let-v>{{
                v ? ('requisitionStatus.' + v | translate) : ('requisitions.allStatuses' | translate)
              }}</ng-template>
            </p-select>
          </div>

          <div class="inventory-checkbox">
            <p-checkbox inputId="req-mine" [ngModel]="mineOnly()" (ngModelChange)="onMineChange($event)" [binary]="true" />
            <label for="req-mine">{{ 'requisitions.mineOnly' | translate }}</label>
          </div>
        </ng-container>

        <p-table [value]="requisitions()" dataKey="id" [rowHover]="true" styleClass="inventory-table">
          <ng-template #header>
            <tr>
              <th>{{ 'requisitions.number' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
              <th>{{ 'requisitions.priority' | translate }}</th>
              <th>{{ 'requisitions.controlled' | translate }}</th>
              <th class="inventory-numeric">{{ 'requisitions.estimatedTotal' | translate }}</th>
              <th>{{ 'common.createdAt' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-r>
            <tr class="requisitions__row" (click)="open(r)" hisInventoryClickableRow (rowActivate)="open(r)">
              <td class="requisitions__code">{{ r.number }}</td>
              <td><p-tag [severity]="severity(r.status)" [value]="'requisitionStatus.' + r.status | translate" /></td>
              <td>{{ 'requisitionPriority.' + r.priority | translate }}</td>
              <td>
                @if (r.hasControlledItem) {
                  <p-tag severity="warn" [value]="'requisitions.controlled' | translate" />
                }
              </td>
              <td class="inventory-numeric">{{ r.estimatedTotal | number: '1.2-2' }}</td>
              <td>{{ r.createdAt | date: 'medium' }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="6">
                <div class="inventory-empty">
                  <span class="inventory-empty__icon"><i class="pi pi-file-edit" aria-hidden="true"></i></span>
                  <p class="inventory-empty__title">{{ 'requisitions.emptyTitle' | translate }}</p>
                  <p class="inventory-empty__subtitle">{{ 'requisitions.emptySubtitle' | translate }}</p>
                </div>
              </td>
            </tr>
          </ng-template>
        </p-table>
      </his-inventory-list-page>
    </his-inventory-page>
  `,
  styleUrl: './requisitions.page.scss',
})
export class RequisitionListPage {
  private readonly requisitionService = inject(RequisitionService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  protected readonly permissionService = inject(PermissionService);

  protected readonly requisitions = signal<PurchaseRequisitionSummary[]>([]);
  protected readonly statusFilter = signal<PurchaseRequisitionStatus | null>(null);
  protected readonly mineOnly = signal(false);
  protected readonly statusOptions = STATUS_OPTIONS;
  protected readonly loading = signal(false);

  /**
   * A load failure belongs in place of the table. As a toast it vanished after a few seconds and
   * left an empty table behind, which reads exactly like "you have no requisitions".
   */
  protected readonly loadError = signal<string | null>(null);

  /** What is narrowing the list, so a short list is explicable without re-reading each control. */
  protected readonly filterSummary = computed(() => {
    const chips: string[] = [];
    const status = this.statusFilter();

    if (status) {
      chips.push(`${this.translate.instant('common.status')}: ${this.translate.instant('requisitionStatus.' + status)}`);
    }

    if (this.mineOnly()) {
      chips.push(this.translate.instant('requisitions.mineOnly'));
    }

    return chips;
  });

  /** The same list and filters the page loads, for the frame's Export CSV. */
  protected readonly exportRequest = computed<ListExportRequest>(() => ({
    path: '/inventory/requisitions',
    name: 'requisitions',
    params: { status: this.statusFilter() ?? undefined, mineOnly: this.mineOnly() || undefined },
  }));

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

  protected clearFilters(): void {
    this.statusFilter.set(null);
    this.mineOnly.set(false);
    this.load();
  }

  protected reload(): void {
    this.load();
  }

  protected open(r: PurchaseRequisitionSummary): void {
    this.router.navigate(['/requisitions', r.id]);
  }

  private load(): void {
    this.loading.set(true);
    this.loadError.set(null);

    this.requisitionService.list(this.statusFilter(), null, this.mineOnly()).subscribe({
      next: (list) => {
        this.requisitions.set(list);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('requisitions.loadError'));
        this.loading.set(false);
      },
    });
  }
}
