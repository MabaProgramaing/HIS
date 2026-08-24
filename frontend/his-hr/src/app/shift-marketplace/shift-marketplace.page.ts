import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { RosterEntry, RosterPeriod } from '../rostering/roster.models';
import { RosterPeriodService } from '../rostering/roster.service';
import { SHIFT_SWAP_TYPES, ShiftSwapRequest } from './shift-marketplace.models';
import { ShiftMarketplaceService } from './shift-marketplace.service';

@Component({
  selector: 'his-hr-shift-marketplace-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Shift Marketplace</h1>

        <section class="master-data-page__card">
          <h2 class="master-data-page__card-title">New Request</h2>

          <label class="master-data-page__field">
            Roster Period <span aria-hidden="true">*</span>
            <select class="master-data-page__select" [ngModel]="selectedPeriodId()" (ngModelChange)="onPeriodChange($event)" [ngModelOptions]="{ standalone: true }">
              <option [ngValue]="null">Select a roster period...</option>
              @for (p of periods(); track p.id) {
                <option [ngValue]="p.id">{{ p.orgUnitName }} ({{ p.periodStart }} – {{ p.periodEnd }})</option>
              }
            </select>
          </label>

          @if (selectedPeriodId()) {
            <div class="eval-page__row">
              <label class="master-data-page__field">
                Type <span aria-hidden="true">*</span>
                <select class="master-data-page__select" [(ngModel)]="typeInput" [ngModelOptions]="{ standalone: true }">
                  @for (t of types; track t.value) {
                    <option [ngValue]="t.value">{{ t.label }}</option>
                  }
                </select>
              </label>
              <label class="master-data-page__field">
                Requester Entry <span aria-hidden="true">*</span>
                <select class="master-data-page__select" [(ngModel)]="requesterEntryIdInput" [ngModelOptions]="{ standalone: true }">
                  <option [ngValue]="null">Select entry...</option>
                  @for (e of entries(); track e.id) {
                    <option [ngValue]="e.id">{{ e.entryDate }} — {{ e.shiftCode }} ({{ e.employeeName ?? 'open' }})</option>
                  }
                </select>
              </label>
            </div>
            <div class="eval-page__row">
              <label class="master-data-page__field">
                Target Employee <span aria-hidden="true">*</span>
                <select class="master-data-page__select" [(ngModel)]="targetEmployeeIdInput" [ngModelOptions]="{ standalone: true }">
                  <option [ngValue]="null">Select employee...</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.fullName }}</option>
                  }
                </select>
              </label>
              @if (typeInput === 1) {
                <label class="master-data-page__field">
                  Target Entry (given in exchange) <span aria-hidden="true">*</span>
                  <select class="master-data-page__select" [(ngModel)]="targetEntryIdInput" [ngModelOptions]="{ standalone: true }">
                    <option [ngValue]="null">Select entry...</option>
                    @for (e of entries(); track e.id) {
                      <option [ngValue]="e.id">{{ e.entryDate }} — {{ e.shiftCode }} ({{ e.employeeName ?? 'open' }})</option>
                    }
                  </select>
                </label>
              }
            </div>
            <gl-input label="Reason" [(ngModel)]="reasonInput" [ngModelOptions]="{ standalone: true }" />
            <div class="master-data-page__form-actions">
              <gl-button [loading]="creating()" [disabled]="!requesterEntryIdInput || !targetEmployeeIdInput" (pressed)="create()">
                Create Request
              </gl-button>
            </div>
          }
        </section>

        <section class="master-data-page__card">
          <h2 class="master-data-page__card-title">Requests</h2>

          @if (requests().length === 0) {
            <p class="master-data-page__empty">No shift marketplace requests yet.</p>
          } @else {
            <div class="eval-page__list">
              @for (r of requests(); track r.id) {
                <div class="eval-page__item">
                  <button type="button" class="eval-page__item-header" (click)="toggleExpanded(r.id)">
                    <span>{{ r.type }}: {{ r.requesterEmployeeName }} → {{ r.targetEmployeeName }}</span>
                    <span>{{ r.requesterEntryDate }} ({{ r.requesterShiftName }})</span>
                    <span>{{ r.targetEntryDate ? r.targetEntryDate + ' (' + r.targetShiftName + ')' : '—' }}</span>
                    <span class="eval-page__status-badge">{{ r.status }}</span>
                  </button>

                  @if (expandedId() === r.id) {
                    <div class="eval-page__item-body">
                      @if (r.reason) { <p>Reason: {{ r.reason }}</p> }
                      @if (r.decidedByEmployeeName) { <p>Decided by {{ r.decidedByEmployeeName }}@if (r.decisionComments) { — {{ r.decisionComments }} }</p> }

                      @if (r.status === 'Pending') {
                        <div class="eval-page__row">
                          <label class="master-data-page__field">
                            Decided By
                            <select class="master-data-page__select" [(ngModel)]="deciderIdInput" [ngModelOptions]="{ standalone: true }">
                              <option [ngValue]="null">Select employee...</option>
                              @for (e of employees(); track e.id) {
                                <option [ngValue]="e.id">{{ e.fullName }}</option>
                              }
                            </select>
                          </label>
                          <gl-input label="Comments" [(ngModel)]="decisionCommentsInput" [ngModelOptions]="{ standalone: true }" />
                        </div>
                        <div class="eval-page__actions">
                          <gl-button [disabled]="!deciderIdInput" (pressed)="approve(r)">Approve</gl-button>
                          <gl-button variant="danger" [disabled]="!deciderIdInput" (pressed)="reject(r)">Reject</gl-button>
                          <gl-button variant="secondary" (pressed)="cancel(r)">Cancel Request</gl-button>
                        </div>
                      }
                    </div>
                  }
                </div>
              }
            </div>
          }
        </section>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../oppe/oppe.page.scss',
})
export class ShiftMarketplacePage {
  private readonly marketplaceService = inject(ShiftMarketplaceService);
  private readonly periodService = inject(RosterPeriodService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);

  protected readonly types = SHIFT_SWAP_TYPES;
  protected readonly periods = signal<RosterPeriod[]>([]);
  protected readonly entries = signal<RosterEntry[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly requests = signal<ShiftSwapRequest[]>([]);
  protected readonly selectedPeriodId = signal<string | null>(null);
  protected readonly creating = signal(false);
  protected readonly expandedId = signal<string | null>(null);

  protected typeInput = 1;
  protected requesterEntryIdInput: string | null = null;
  protected targetEmployeeIdInput: string | null = null;
  protected targetEntryIdInput: string | null = null;
  protected reasonInput = '';

  protected deciderIdInput: string | null = null;
  protected decisionCommentsInput = '';

  constructor() {
    this.periodService.list(null, null).subscribe((periods) => this.periods.set([...periods]));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadRequests();
  }

  protected onPeriodChange(periodId: string | null): void {
    this.selectedPeriodId.set(periodId);
    this.requesterEntryIdInput = null;
    this.targetEntryIdInput = null;

    if (periodId) {
      this.periodService.listEntries(periodId).subscribe((entries) => this.entries.set([...entries]));
    } else {
      this.entries.set([]);
    }
  }

  protected create(): void {
    const requesterEntry = this.entries().find((e) => e.id === this.requesterEntryIdInput);

    if (!requesterEntry || !this.targetEmployeeIdInput) {
      return;
    }

    if (this.typeInput === 1 && !this.targetEntryIdInput) {
      this.toastService.error('A swap request needs the target entry given up in exchange.');
      return;
    }

    const requesterEmployeeId = this.typeInput === 3 ? this.targetEmployeeIdInput : requesterEntry.employeeId;

    if (!requesterEmployeeId) {
      this.toastService.error('The requester entry has no assigned employee.');
      return;
    }

    this.creating.set(true);

    this.marketplaceService
      .create(
        {
          type: this.typeInput,
          requesterEmployeeId,
          requesterEntryId: requesterEntry.id,
          targetEmployeeId: this.targetEmployeeIdInput,
          targetEntryId: this.typeInput === 1 ? this.targetEntryIdInput : null,
          reason: this.reasonInput || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Shift marketplace request created.');
          this.creating.set(false);
          this.requesterEntryIdInput = null;
          this.targetEmployeeIdInput = null;
          this.targetEntryIdInput = null;
          this.reasonInput = '';
          this.loadRequests();
        },
        error: () => {
          this.toastService.error('Failed to create request.');
          this.creating.set(false);
        },
      });
  }

  protected toggleExpanded(id: string): void {
    this.expandedId.set(this.expandedId() === id ? null : id);
    this.deciderIdInput = null;
    this.decisionCommentsInput = '';
  }

  protected approve(request: ShiftSwapRequest): void {
    if (!this.deciderIdInput) {
      return;
    }

    this.marketplaceService.approve(request.id, this.deciderIdInput, this.decisionCommentsInput || null).subscribe({
      next: () => {
        this.toastService.success('Request approved.');
        this.expandedId.set(null);
        this.loadRequests();
      },
      error: () => this.toastService.error('Failed to approve request.'),
    });
  }

  protected reject(request: ShiftSwapRequest): void {
    if (!this.deciderIdInput) {
      return;
    }

    this.marketplaceService.reject(request.id, this.deciderIdInput, this.decisionCommentsInput || null).subscribe({
      next: () => {
        this.toastService.success('Request rejected.');
        this.expandedId.set(null);
        this.loadRequests();
      },
      error: () => this.toastService.error('Failed to reject request.'),
    });
  }

  protected cancel(request: ShiftSwapRequest): void {
    this.marketplaceService.cancel(request.id).subscribe({
      next: () => {
        this.toastService.success('Request cancelled.');
        this.expandedId.set(null);
        this.loadRequests();
      },
      error: () => this.toastService.error('Failed to cancel request.'),
    });
  }

  private loadRequests(): void {
    this.marketplaceService.list(null, null).subscribe((requests) => this.requests.set([...requests]));
  }
}
