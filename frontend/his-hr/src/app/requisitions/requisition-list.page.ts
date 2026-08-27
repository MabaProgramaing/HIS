import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { REQUISITION_STATUSES, Requisition } from './requisition.models';
import { RequisitionService } from './requisition.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-requisition-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, FormsModule, RouterLink, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-list">
        <header class="contract-list__header">
          <h1>Requisitions</h1>
          <gl-button routerLink="/requisitions/new">+ New Requisition</gl-button>
        </header>

        <div class="contract-list__filters">
          <label class="contract-list__field" for="requisition-status-filter">
            Status
            <p-select
              inputId="requisition-status-filter"
              [options]="statuses"
              [ngModel]="status()"
              (ngModelChange)="onStatusChange($event)"
              placeholder="All statuses"
              [showClear]="true"
              fluid
            />
          </label>
        </div>

        <p-table [value]="requisitions()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>Requisition #</th>
              <th>Position</th>
              <th>Type</th>
              <th>Hiring Manager</th>
              <th>Priority</th>
              <th>Vacancies</th>
              <th>Status</th>
            </tr>
          </ng-template>
          <ng-template #body let-req>
            <tr (click)="edit(req)" class="contract-list__row">
              <td class="contract-list__code">{{ req.requisitionNumber }}</td>
              <td>{{ req.positionCode }} ({{ req.jobName }})</td>
              <td>{{ req.requisitionType }}</td>
              <td>{{ req.hiringManagerName }}</td>
              <td>{{ req.priority }}</td>
              <td>{{ req.filledCount }} / {{ req.vacancyCount }}</td>
              <td>
                <span class="contract-list__status" [attr.data-status]="req.status">{{ req.status }}</span>
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="7" class="contract-list__loading">No requisitions found.</td></tr>
          </ng-template>
        </p-table>

        @if (totalCount() > 0) {
          <div class="contract-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">Previous</gl-button>
            <span class="contract-list__pager-label">Page {{ pageNumber() }} of {{ totalPages() }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">Next</gl-button>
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

  protected readonly statuses = REQUISITION_STATUSES;
  protected readonly requisitions = signal<Requisition[]>([]);
  protected readonly status = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  constructor() {
    this.load();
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
        this.toastService.error('Failed to load requisitions.');
        this.loading.set(false);
      },
    });
  }
}
