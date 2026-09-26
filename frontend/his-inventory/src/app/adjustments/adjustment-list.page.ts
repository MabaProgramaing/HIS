import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import {PermissionService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { ListExportRequest } from '../shared/list-export.service';
import { ClickableRowDirective } from '../shared/clickable-row.directive';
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
    ClickableRowDirective,
    RouterLink,
    InventoryPageComponent,
    InventoryListPageComponent,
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
    <his-inventory-page [title]="'adjustments.title' | translate" [subtitle]="'adjustments.subtitle' | translate">
      @if (permissionService.hasPermission('inventory:adjustments:write')) {
        <p-button
          actions
          icon="pi pi-plus"
          [label]="'adjustments.newButton' | translate"
          routerLink="/adjustments/new"
        />
      }

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="adjustments().length"
        [error]="loadError()"
        [filterSummary]="filterSummary()"
        [exportRequest]="exportRequest()"
        (retry)="reload()"
        (clearFilters)="clearFilters()"
      >
        <ng-container filters>
          <label class="inventory-field" for="adj-status">
            {{ 'common.status' | translate }}
            <p-select
              inputId="adj-status"
              [options]="statusOptions"
              [ngModel]="statusFilter()"
              (ngModelChange)="onStatusChange($event)"
              [placeholder]="'adjustments.allStatuses' | translate"
            >
              <ng-template #selectedItem let-v>
                {{ v ? ('adjustmentStatus.' + v | translate) : ('adjustments.allStatuses' | translate) }}
              </ng-template>
              <ng-template #item let-v>
                {{ v ? ('adjustmentStatus.' + v | translate) : ('adjustments.allStatuses' | translate) }}
              </ng-template>
            </p-select>
          </label>
        </ng-container>

        <p-table [value]="adjustments()" dataKey="id" [rowHover]="true" styleClass="inventory-table">
          <ng-template #header>
            <tr>
              <th>{{ 'adjustments.number' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
              <th class="inventory-numeric">{{ 'adjustments.totalDifference' | translate }}</th>
              <th class="inventory-numeric">{{ 'adjustments.valueImpact' | translate }}</th>
              <th>{{ 'common.createdAt' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-a>
            <tr class="adjustment-list__row" (click)="open(a)" hisInventoryClickableRow (rowActivate)="open(a)">
              <td>{{ a.number }}</td>
              <td><p-tag [severity]="severity(a.status)" [value]="'adjustmentStatus.' + a.status | translate" /></td>
              <td class="inventory-numeric">{{ a.totalAbsoluteDifference }}</td>
              <td class="inventory-numeric">{{ a.totalValueImpact | number: '1.2-2' }}</td>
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
      </his-inventory-list-page>
    </his-inventory-page>
  `,
  styleUrl: './adjustment-list.page.scss',
})
export class AdjustmentListPage {
  private readonly adjustmentService = inject(AdjustmentService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  protected readonly permissionService = inject(PermissionService);

  protected readonly adjustments = signal<InventoryAdjustmentSummary[]>([]);
  protected readonly statusFilter = signal<InventoryAdjustmentStatus | null>(null);
  protected readonly statusOptions = STATUS_OPTIONS;
  protected readonly loading = signal(false);

  /** A load failure belongs in place of the table; as a toast it left an empty table behind. */
  protected readonly loadError = signal<string | null>(null);

  /** What is narrowing the list, so a short list is explicable without re-reading the control. */
  protected readonly filterSummary = computed(() => {
    const status = this.statusFilter();

    return status
      ? [`${this.translate.instant('common.status')}: ${this.translate.instant('adjustmentStatus.' + status)}`]
      : [];
  });

  /** The same list and filters the page loads, for the frame's Export CSV. */
  protected readonly exportRequest = computed<ListExportRequest>(() => ({
    path: '/inventory/adjustments',
    name: 'adjustments',
    params: { status: this.statusFilter() ?? undefined },
  }));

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

  protected clearFilters(): void {
    this.statusFilter.set(null);
    this.load();
  }

  protected reload(): void {
    this.load();
  }

  protected open(a: InventoryAdjustmentSummary): void {
    this.router.navigate(['/adjustments', a.id]);
  }

  private load(): void {
    this.loading.set(true);
    this.loadError.set(null);

    this.adjustmentService.list(this.statusFilter()).subscribe({
      next: (list) => {
        this.adjustments.set(list);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('adjustments.loadError'));
        this.loading.set(false);
      },
    });
  }
}
