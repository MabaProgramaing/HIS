import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { RosterEntry, RosterPeriod } from '../rostering/roster.models';
import { RosterPeriodService } from '../rostering/roster.service';
import { SHIFT_SWAP_STATUSES, SHIFT_SWAP_TYPES, ShiftSwapRequest } from './shift-marketplace.models';
import { ShiftMarketplaceService } from './shift-marketplace.service';

@Component({
  selector: 'his-hr-shift-marketplace-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'shiftMarketplace.title' | translate }}</h1>

        <section class="master-data-page__card">
          <h2 class="master-data-page__card-title">{{ 'shiftMarketplace.form.title' | translate }}</h2>

          <label class="master-data-page__field" for="marketplace-period">
            {{ 'shiftMarketplace.form.rosterPeriod' | translate }} <span aria-hidden="true">*</span>
            <p-select
              inputId="marketplace-period"
              [options]="periodOptions()"
              optionLabel="label"
              optionValue="value"
              [ngModel]="selectedPeriodId()"
              (ngModelChange)="onPeriodChange($event)"
              [ngModelOptions]="{ standalone: true }"
              [placeholder]="'shiftMarketplace.form.selectRosterPeriod' | translate"
              [showClear]="true"
              [filter]="true"
              fluid
            />
          </label>

          @if (selectedPeriodId()) {
            <div class="eval-page__row">
              <label class="master-data-page__field" for="marketplace-type">
                {{ 'common.type' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="marketplace-type"
                  [(ngModel)]="typeInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="types()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="marketplace-requester-entry">
                {{ 'shiftMarketplace.form.requesterEntry' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="marketplace-requester-entry"
                  [(ngModel)]="requesterEntryIdInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="entryOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'shiftMarketplace.form.selectEntry' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
            </div>
            <div class="eval-page__row">
              <label class="master-data-page__field" for="marketplace-target-employee">
                {{ 'shiftMarketplace.form.targetEmployee' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="marketplace-target-employee"
                  [(ngModel)]="targetEmployeeIdInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'shiftMarketplace.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
              @if (typeInput === 1) {
                <label class="master-data-page__field" for="marketplace-target-entry">
                  {{ 'shiftMarketplace.form.targetEntry' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="marketplace-target-entry"
                    [(ngModel)]="targetEntryIdInput"
                    [ngModelOptions]="{ standalone: true }"
                    [options]="entryOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [placeholder]="'shiftMarketplace.form.selectEntry' | translate"
                    [filter]="true"
                    fluid
                  />
                </label>
              }
            </div>
            <gl-input [multiline]="true" [label]="'shiftMarketplace.reason' | translate" [(ngModel)]="reasonInput" [ngModelOptions]="{ standalone: true }" />
            <div class="master-data-page__form-actions">
              <gl-button [loading]="creating()" [disabled]="!requesterEntryIdInput || !targetEmployeeIdInput" (pressed)="create()">
                {{ 'shiftMarketplace.form.submit' | translate }}
              </gl-button>
            </div>
          }
        </section>

        <section class="master-data-page__card">
          <h2 class="master-data-page__card-title">{{ 'shiftMarketplace.list.title' | translate }}</h2>

          @if (requests().length === 0) {
            <p class="master-data-page__empty">{{ 'shiftMarketplace.list.noResults' | translate }}</p>
          } @else {
            <div class="eval-page__list">
              @for (r of requests(); track r.id) {
                <div class="eval-page__item">
                  <button type="button" class="eval-page__item-header" (click)="toggleExpanded(r.id)">
                    <span>{{ typeLabel(r.type) }}: {{ r.requesterEmployeeName }} → {{ r.targetEmployeeName }}</span>
                    <span>{{ r.requesterEntryDate }} ({{ r.requesterShiftName }})</span>
                    <span>{{ r.targetEntryDate ? r.targetEntryDate + ' (' + r.targetShiftName + ')' : '—' }}</span>
                    <span class="eval-page__status-badge" [class]="'eval-page__status-badge--' + badgeTone(r.status)">{{ statusLabel(r.status) }}</span>
                  </button>

                  @if (expandedId() === r.id) {
                    <div class="eval-page__item-body">
                      @if (r.reason) { <p>{{ 'shiftMarketplace.reason' | translate }}: {{ r.reason }}</p> }
                      @if (r.decidedByEmployeeName) {
                        <p>{{ 'shiftMarketplace.decidedBy' | translate }} {{ r.decidedByEmployeeName }}@if (r.decisionComments) { — {{ r.decisionComments }} }</p>
                      }

                      @if (r.status === 'Pending') {
                        <div class="eval-page__row">
                          <label class="master-data-page__field" for="marketplace-decider">
                            {{ 'shiftMarketplace.decidedBy' | translate }}
                            <p-select
                              inputId="marketplace-decider"
                              [(ngModel)]="deciderIdInput"
                              [ngModelOptions]="{ standalone: true }"
                              [options]="employees()"
                              optionLabel="fullName"
                              optionValue="id"
                              [placeholder]="'shiftMarketplace.selectEmployee' | translate"
                              [filter]="true"
                              fluid
                            />
                          </label>
                          <gl-input [multiline]="true" [label]="'shiftMarketplace.list.comments' | translate" [(ngModel)]="decisionCommentsInput" [ngModelOptions]="{ standalone: true }" />
                        </div>
                        <div class="eval-page__actions">
                          <gl-button [disabled]="!deciderIdInput" (pressed)="approve(r)">{{ 'shiftMarketplace.list.approve' | translate }}</gl-button>
                          <gl-button variant="danger" [disabled]="!deciderIdInput" (pressed)="reject(r)">{{ 'shiftMarketplace.list.reject' | translate }}</gl-button>
                          <gl-button variant="secondary" (pressed)="cancel(r)">{{ 'shiftMarketplace.list.cancelRequest' | translate }}</gl-button>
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
  private readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly types = computed(() => {
    this.translate.currentLang();
    return SHIFT_SWAP_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`shiftMarketplace.types.${t.translationKey}`) }));
  });
  protected readonly periods = signal<RosterPeriod[]>([]);
  protected readonly periodOptions = computed(() =>
    this.periods().map((p) => ({ label: `${p.orgUnitName} (${p.periodStart} – ${p.periodEnd})`, value: p.id })),
  );
  protected readonly entries = signal<RosterEntry[]>([]);
  protected readonly entryOptions = computed(() => {
    this.translate.currentLang();
    return this.entries().map((e) => ({
      label: `${e.entryDate} — ${e.shiftCode} (${e.employeeName ?? this.translate.instant('shiftMarketplace.form.openSlot')})`,
      value: e.id,
    }));
  });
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

  protected typeLabel(typeName: string): string {
    const type = SHIFT_SWAP_TYPES.find((t) => t.name === typeName);
    return type ? this.translate.instant(`shiftMarketplace.types.${type.translationKey}`) : typeName;
  }

  protected statusLabel(status: string): string {
    const match = SHIFT_SWAP_STATUSES.find((s) => s.name === status);
    return match ? this.translate.instant(`shiftMarketplace.statuses.${match.translationKey}`) : status;
  }

  protected onPeriodChange(periodId: string | null | undefined): void {
    periodId = periodId ?? null;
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
      this.toastService.error(this.translate.instant('shiftMarketplace.toast.targetEntryRequired'));
      return;
    }

    const requesterEmployeeId = this.typeInput === 3 ? this.targetEmployeeIdInput : requesterEntry.employeeId;

    if (!requesterEmployeeId) {
      this.toastService.error(this.translate.instant('shiftMarketplace.toast.noRequesterEmployee'));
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
          this.toastService.success(this.translate.instant('shiftMarketplace.toast.created'));
          this.creating.set(false);
          this.requesterEntryIdInput = null;
          this.targetEmployeeIdInput = null;
          this.targetEntryIdInput = null;
          this.reasonInput = '';
          this.loadRequests();
        },
        error: () => {
          this.toastService.error(this.translate.instant('shiftMarketplace.toast.createFailed'));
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
        this.toastService.success(this.translate.instant('shiftMarketplace.toast.approved'));
        this.expandedId.set(null);
        this.loadRequests();
      },
      error: () => this.toastService.error(this.translate.instant('shiftMarketplace.toast.approveFailed')),
    });
  }

  protected reject(request: ShiftSwapRequest): void {
    if (!this.deciderIdInput) {
      return;
    }

    this.marketplaceService.reject(request.id, this.deciderIdInput, this.decisionCommentsInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('shiftMarketplace.toast.rejected'));
        this.expandedId.set(null);
        this.loadRequests();
      },
      error: () => this.toastService.error(this.translate.instant('shiftMarketplace.toast.rejectFailed')),
    });
  }

  protected cancel(request: ShiftSwapRequest): void {
    this.marketplaceService.cancel(request.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('shiftMarketplace.toast.cancelled'));
        this.expandedId.set(null);
        this.loadRequests();
      },
      error: () => this.toastService.error(this.translate.instant('shiftMarketplace.toast.cancelFailed')),
    });
  }

  private loadRequests(): void {
    this.marketplaceService.list(null, null).subscribe((requests) => this.requests.set([...requests]));
  }
}
