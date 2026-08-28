import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { RfqStatus, RfqSummary } from './rfq.models';
import { RfqService } from './rfq.service';

const STATUS_SEVERITY: Record<RfqStatus, 'secondary' | 'info' | 'success' | 'warn' | 'danger'> = {
  Draft: 'secondary',
  Sent: 'info',
  Closed: 'warn',
  Awarded: 'success',
  Cancelled: 'secondary',
};

const STATUS_OPTIONS: (RfqStatus | null)[] = [null, 'Draft', 'Sent', 'Closed', 'Awarded', 'Cancelled'];

/** P52: requests for quotation list (spec §6.3). */
@Component({
  selector: 'his-inventory-rfq-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    RouterLink,
    InventoryNavComponent,
    DatePipe,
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

      <div class="rfq-list">
        <header class="rfq-list__header">
          <div>
            <h1>{{ 'rfqs.title' | translate }}</h1>
            <p class="rfq-list__subtitle">{{ 'rfqs.subtitle' | translate }}</p>
          </div>
          @if (permissionService.hasPermission('inventory:rfqs:write')) {
            <p-button icon="pi pi-plus" [label]="'rfqs.newButton' | translate" routerLink="/rfqs/new" />
          }
        </header>

        <label class="rfq-list__filter" for="rfq-status">
          {{ 'common.status' | translate }}
          <p-select
            inputId="rfq-status"
            [options]="statusOptions"
            [ngModel]="statusFilter()"
            (ngModelChange)="onStatusChange($event)"
            [placeholder]="'rfqs.allStatuses' | translate"
          >
            <ng-template #selectedItem let-v>{{ v ? ('rfqStatus.' + v | translate) : ('rfqs.allStatuses' | translate) }}</ng-template>
            <ng-template #item let-v>{{ v ? ('rfqStatus.' + v | translate) : ('rfqs.allStatuses' | translate) }}</ng-template>
          </p-select>
        </label>

        <p-table [value]="rfqs()" dataKey="id" [rowHover]="true" styleClass="inventory-table">
          <ng-template #header>
            <tr>
              <th>{{ 'rfqs.number' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
              <th>{{ 'rfqs.version' | translate }}</th>
              <th>{{ 'rfqs.lineCount' | translate }}</th>
              <th>{{ 'rfqs.responses' | translate }}</th>
              <th>{{ 'rfqs.responseDue' | translate }}</th>
              <th>{{ 'common.createdAt' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-r>
            <tr class="rfq-list__row" (click)="open(r)">
              <td>{{ r.number }}</td>
              <td><p-tag [severity]="severity(r.status)" [value]="'rfqStatus.' + r.status | translate" /></td>
              <td>v{{ r.version }}</td>
              <td>{{ r.lineCount }}</td>
              <td>{{ r.respondedCount }} / {{ r.invitedCount }}</td>
              <td>{{ r.responseDueDate ? (r.responseDueDate | date: 'yyyy-MM-dd') : '—' }}</td>
              <td>{{ r.createdAt | date: 'medium' }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="7">{{ 'common.noResults' | translate }}</td>
            </tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
})
export class RfqListPage {
  private readonly rfqService = inject(RfqService);
  private readonly router = inject(Router);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  protected readonly permissionService = inject(PermissionService);

  protected readonly rfqs = signal<RfqSummary[]>([]);
  protected readonly statusFilter = signal<RfqStatus | null>(null);
  protected readonly statusOptions = STATUS_OPTIONS;

  constructor() {
    this.load();
  }

  protected severity(s: RfqStatus) {
    return STATUS_SEVERITY[s];
  }

  protected onStatusChange(s: RfqStatus | null): void {
    this.statusFilter.set(s);
    this.load();
  }

  protected open(r: RfqSummary): void {
    this.router.navigate(['/rfqs', r.id]);
  }

  private load(): void {
    this.rfqService.list(this.statusFilter()).subscribe({
      next: (list) => this.rfqs.set(list),
      error: () => this.toastService.error(this.translate.instant('rfqs.loadError')),
    });
  }
}
