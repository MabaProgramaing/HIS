import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Contract } from './contract.models';
import { ContractService } from './contract.service';

const PAGE_SIZE = 20;
const STATUSES = ['Draft', 'Active', 'Suspended', 'Terminated', 'Expired', 'Superseded'];

@Component({
  selector: 'his-hr-contract-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, FormsModule, RouterLink, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-list">
        <header class="contract-list__header">
          <h1>Contracts</h1>
          <gl-button routerLink="/contracts/new">+ New Contract</gl-button>
        </header>

        <div class="contract-list__filters">
          <label class="contract-list__field">
            Status
            <select class="contract-list__select" [ngModel]="status()" (ngModelChange)="onStatusChange($event)">
              <option [ngValue]="null">All statuses</option>
              @for (s of statuses; track s) {
                <option [ngValue]="s">{{ s }}</option>
              }
            </select>
          </label>

          <gl-button variant="secondary" (pressed)="loadExpiring()">Show expiring (90 days)</gl-button>
          @if (showingExpiring()) {
            <gl-button variant="secondary" (pressed)="clearExpiring()">Clear</gl-button>
          }
        </div>

        <div class="contract-list__table-wrap">
          <table class="contract-list__table">
            <thead>
              <tr>
                <th>Contract #</th>
                <th>Employee</th>
                <th>Type</th>
                <th>Version</th>
                <th>Start</th>
                <th>End</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              @if (loading()) {
                <tr><td colspan="7" class="contract-list__loading">Loading...</td></tr>
              } @else if (contracts().length === 0) {
                <tr><td colspan="7" class="contract-list__loading">No contracts found.</td></tr>
              } @else {
                @for (contract of contracts(); track contract.id) {
                  <tr (click)="edit(contract)" class="contract-list__row">
                    <td class="contract-list__code">{{ contract.contractNumber }}</td>
                    <td>{{ contract.employeeName }} ({{ contract.employeeNumber }})</td>
                    <td>{{ contract.contractType }}</td>
                    <td>v{{ contract.version }}</td>
                    <td>{{ contract.startDate }}</td>
                    <td>{{ contract.endDate ?? '—' }}</td>
                    <td>
                      <span class="contract-list__status" [attr.data-status]="contract.status">{{ contract.status }}</span>
                    </td>
                  </tr>
                }
              }
            </tbody>
          </table>
        </div>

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
  styleUrl: './contract-list.page.scss',
})
export class ContractListPage {
  private readonly contractService = inject(ContractService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly statuses = STATUSES;
  protected readonly contracts = signal<Contract[]>([]);
  protected readonly status = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);
  protected readonly showingExpiring = signal(false);

  constructor() {
    this.load();
  }

  protected onStatusChange(value: string | null): void {
    this.status.set(value);
    this.pageNumber.set(1);
    this.showingExpiring.set(false);
    this.load();
  }

  protected loadExpiring(): void {
    this.showingExpiring.set(true);
    this.pageNumber.set(1);
    this.loading.set(true);

    this.contractService.expiring(90, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.contracts.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load expiring contracts.');
        this.loading.set(false);
      },
    });
  }

  protected clearExpiring(): void {
    this.showingExpiring.set(false);
    this.pageNumber.set(1);
    this.load();
  }

  protected previousPage(): void {
    if (this.pageNumber() > 1) {
      this.pageNumber.update((page) => page - 1);
      if (this.showingExpiring()) {
        this.loadExpiring();
      } else {
        this.load();
      }
    }
  }

  protected nextPage(): void {
    if (this.pageNumber() < this.totalPages()) {
      this.pageNumber.update((page) => page + 1);
      if (this.showingExpiring()) {
        this.loadExpiring();
      } else {
        this.load();
      }
    }
  }

  protected edit(contract: Contract): void {
    this.router.navigate(['/contracts', contract.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.contractService.list(null, this.status(), null, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.contracts.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load contracts.');
        this.loading.set(false);
      },
    });
  }
}
