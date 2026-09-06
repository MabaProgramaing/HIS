import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { FormsModule } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { REQUISITION_PRIORITIES, REQUISITION_STATUS_TRANSLATION_KEYS, REQUISITION_STATUSES, REQUISITION_TYPES, Requisition } from './requisition.models';
import { RequisitionService } from './requisition.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-requisition-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, FormsModule, RouterLink, SelectModule, TableModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-list">
        <header class="contract-list__header">
          <h1>{{ 'requisitions.list.title' | translate }}</h1>
          <gl-button routerLink="/requisitions/new">{{ 'requisitions.list.new' | translate }}</gl-button>
        </header>

        <div class="contract-list__filters">
          <label class="contract-list__field" for="requisition-status-filter">
            {{ 'common.status' | translate }}
            <p-select
              inputId="requisition-status-filter"
              [options]="statusOptions()"
              optionLabel="label"
              optionValue="value"
              [ngModel]="status()"
              (ngModelChange)="onStatusChange($event)"
              [placeholder]="'requisitions.list.allStatuses' | translate"
              [showClear]="true"
              fluid
            />
          </label>
        </div>

        <p-table [value]="requisitions()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'requisitions.list.columnNumber' | translate }}</th>
              <th>{{ 'requisitions.list.columnPosition' | translate }}</th>
              <th>{{ 'common.type' | translate }}</th>
              <th>{{ 'requisitions.list.columnHiringManager' | translate }}</th>
              <th>{{ 'requisitions.list.columnPriority' | translate }}</th>
              <th>{{ 'requisitions.list.columnVacancies' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-req>
            <tr (click)="edit(req)" class="contract-list__row">
              <td class="contract-list__code">{{ req.requisitionNumber }}</td>
              <td>{{ req.positionCode }} ({{ req.jobName }})</td>
              <td>{{ requisitionTypeLabel(req.requisitionType) }}</td>
              <td>{{ req.hiringManagerName }}</td>
              <td>{{ priorityLabel(req.priority) }}</td>
              <td>{{ req.filledCount }} / {{ req.vacancyCount }}</td>
              <td>
                <span class="contract-list__badge" [class]="'contract-list__badge--' + badgeTone(req.status)">{{ statusLabel(req.status) }}</span>
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="7" class="contract-list__loading">{{ 'requisitions.list.noResults' | translate }}</td></tr>
          </ng-template>
        </p-table>

        @if (totalCount() > 0) {
          <div class="contract-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
            <span class="contract-list__pager-label">{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './requisition-list.page.scss',
})
export class RequisitionListPage {
  private readonly requisitionService = inject(RequisitionService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly statusOptions = computed(() => {
    this.translate.currentLang();
    return REQUISITION_STATUSES.map((s) => ({
      value: s,
      label: this.translate.instant(`requisitions.statuses.${REQUISITION_STATUS_TRANSLATION_KEYS[s] ?? s}`),
    }));
  });
  protected readonly requisitions = signal<Requisition[]>([]);
  protected readonly status = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  constructor() {
    this.load();
  }

  protected requisitionTypeLabel(name: string): string {
    const type = REQUISITION_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`requisitions.types.${type.translationKey}`) : name;
  }

  protected priorityLabel(name: string): string {
    const priority = REQUISITION_PRIORITIES.find((p) => p.name === name);
    return priority ? this.translate.instant(`requisitions.priorities.${priority.translationKey}`) : name;
  }

  protected statusLabel(name: string): string {
    const key = REQUISITION_STATUS_TRANSLATION_KEYS[name];
    return key ? this.translate.instant(`requisitions.statuses.${key}`) : name;
  }

  protected onStatusChange(value: string | null | undefined): void {
    this.status.set(value ?? null);
    this.pageNumber.set(1);
    this.load();
  }

  protected previousPage(): void {
    if (this.pageNumber() > 1) {
      this.pageNumber.update((page) => page - 1);
      this.load();
    }
  }

  protected nextPage(): void {
    if (this.pageNumber() < this.totalPages()) {
      this.pageNumber.update((page) => page + 1);
      this.load();
    }
  }

  protected edit(req: Requisition): void {
    this.router.navigate(['/requisitions', req.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.requisitionService.list(this.status(), null, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.requisitions.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('requisitions.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
