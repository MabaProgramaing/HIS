import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Shift } from '../shifts/shift.models';
import { ShiftService } from '../shifts/shift.service';
import { RosterConflict, RosterEntry, RosterPeriod } from './roster.models';
import { RosterPeriodService } from './roster.service';

/** Maps the raw `RosterPeriod.status` value (matches GreenLand.Domain.Entities.Hr.RosterPeriodStatus.ToString()) to `rostering.periodStatuses.*`. */
const PERIOD_STATUS_TRANSLATION_KEYS: Record<string, string> = {
  Draft: 'draft',
  Review: 'review',
  Approval: 'approval',
  Published: 'published',
  Modified: 'modified',
  Locked: 'locked',
  Closed: 'closed',
};

@Component({
  selector: 'his-hr-roster-period-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, FormsModule, CheckboxModule, SelectModule, TableModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (period(); as p) {
        <div class="contract-form">
          <h1>{{ translate.instant('rostering.periodDetail.title', { orgUnit: p.orgUnitName, start: p.periodStart, end: p.periodEnd }) }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(p.status)">{{ statusLabel(p.status) }}</span>
            </span>
            <div class="contract-form__status-actions">
              @if (p.status === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="submitForReview()">{{ 'rostering.periodDetail.actions.submitForReview' | translate }}</gl-button>
              }
              @if (p.status === 'Review') {
                <gl-button [loading]="actionLoading()" (pressed)="submitForApproval()">{{ 'rostering.periodDetail.actions.submitForApproval' | translate }}</gl-button>
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="sendBackToDraft()">{{ 'rostering.periodDetail.actions.sendBackToDraft' | translate }}</gl-button>
              }
              @if (p.status === 'Approval') {
                <gl-button [loading]="actionLoading()" (pressed)="publish()">{{ 'rostering.periodDetail.actions.publish' | translate }}</gl-button>
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="sendBackToDraft()">{{ 'rostering.periodDetail.actions.sendBackToDraft' | translate }}</gl-button>
              }
              @if (p.status === 'Modified') {
                <gl-button [loading]="actionLoading()" (pressed)="publish()">{{ 'rostering.periodDetail.actions.republish' | translate }}</gl-button>
              }
              @if (p.status === 'Published' || p.status === 'Modified') {
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="lock()">{{ 'rostering.periodDetail.actions.lock' | translate }}</gl-button>
              }
              @if (p.status === 'Locked') {
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="close()">{{ 'rostering.periodDetail.actions.close' | translate }}</gl-button>
              }
            </div>
          </div>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'rostering.periodDetail.entriesSectionTitle' | translate }}</div>

            <p-table [value]="entries()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'rostering.periodDetail.columns.date' | translate }}</th>
                  <th>{{ 'rostering.periodDetail.columns.shift' | translate }}</th>
                  <th>{{ 'rostering.periodDetail.columns.employee' | translate }}</th>
                  <th>{{ 'rostering.periodDetail.columns.notes' | translate }}</th>
                  <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-e>
                <tr>
                  <td>{{ e.entryDate }}</td>
                  <td>{{ e.shiftCode }} — {{ e.shiftName }}</td>
                  <td>{{ e.employeeName ?? ('rostering.periodDetail.openPlaceholder' | translate) }}</td>
                  <td>{{ e.notes ?? '—' }}</td>
                  <td class="master-data-page__actions-col">
                    <gl-button variant="ghost" (pressed)="startReassign(e)">{{ 'rostering.periodDetail.reassign' | translate }}</gl-button>
                    <gl-button variant="ghost" (pressed)="removeEntry(e)">{{ 'rostering.periodDetail.remove' | translate }}</gl-button>
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="privilege-detail__empty">{{ 'rostering.periodDetail.noEntries' | translate }}</td></tr>
              </ng-template>
            </p-table>

            @if (reassigningEntryId()) {
              <div class="eval-page__row">
                <label class="master-data-page__field" for="roster-reassign-employee">
                  {{ 'rostering.periodDetail.newEmployeeLabel' | translate }}
                  <p-select
                    inputId="roster-reassign-employee"
                    [(ngModel)]="reassignEmployeeIdInput"
                    [ngModelOptions]="{ standalone: true }"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    [placeholder]="'rostering.periodDetail.openPlaceholder' | translate"
                    [showClear]="true"
                    [filter]="true"
                    fluid
                  />
                </label>
                <gl-input [label]="'rostering.periodDetail.reason' | translate" [(ngModel)]="reassignReasonInput" [ngModelOptions]="{ standalone: true }" />
              </div>
              <div class="eval-page__actions">
                <gl-button (pressed)="confirmReassign()">{{ 'rostering.periodDetail.confirmReassign' | translate }}</gl-button>
                <gl-button variant="secondary" (pressed)="cancelReassign()">{{ 'common.cancel' | translate }}</gl-button>
              </div>
            }

            <div class="contract-form__section-title">{{ 'rostering.periodDetail.addEntry' | translate }}</div>
            <div class="eval-page__row">
              <label class="master-data-page__field" for="roster-entry-employee">
                {{ 'rostering.periodDetail.employeeLabel' | translate }}
                <p-select
                  inputId="roster-entry-employee"
                  [(ngModel)]="newEntryEmployeeIdInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'rostering.periodDetail.openPlaceholder' | translate"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="roster-entry-shift">
                {{ 'rostering.periodDetail.columns.shift' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="roster-entry-shift"
                  [(ngModel)]="newEntryShiftIdInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="shiftOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'rostering.periodDetail.selectShiftPlaceholder' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
            </div>
            <div class="eval-page__row">
              <gl-input [label]="'rostering.periodDetail.entryDateLabel' | translate" type="date" placeholder="YYYY-MM-DD" [(ngModel)]="newEntryDateInput" [ngModelOptions]="{ standalone: true }" />
              <gl-input [label]="'rostering.periodDetail.columns.notes' | translate" [(ngModel)]="newEntryNotesInput" [ngModelOptions]="{ standalone: true }" />
            </div>
            <div class="master-data-page__form-actions">
              <gl-button [loading]="addingEntry()" [disabled]="!newEntryShiftIdInput || !newEntryDateInput" (pressed)="addEntry()">
                {{ 'rostering.periodDetail.addEntry' | translate }}
              </gl-button>
            </div>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'rostering.periodDetail.conflictsSectionTitle' | translate }}</div>
            <div class="eval-page__actions">
              <gl-button [loading]="detecting()" (pressed)="detectConflicts()">{{ 'rostering.periodDetail.detectConflicts' | translate }}</gl-button>
              <label class="master-data-page__toggle" for="roster-show-resolved">
                <p-checkbox
                  inputId="roster-show-resolved"
                  [binary]="true"
                  [ngModel]="showResolvedConflicts()"
                  (onChange)="toggleShowResolvedConflicts()"
                />
                {{ 'rostering.periodDetail.showResolved' | translate }}
              </label>
            </div>

            @if (conflicts().length === 0) {
              <p class="privilege-detail__empty">{{ 'rostering.periodDetail.noConflicts' | translate }}</p>
            } @else {
              <div class="privilege-detail__list">
                @for (c of conflicts(); track c.id) {
                  <div class="privilege-detail__item">
                    <div class="privilege-detail__item-header">
                      <span><strong>[{{ c.severity }}]</strong> {{ c.type }}: {{ c.description }}</span>
                    </div>
                    @if (!c.resolvedAt) {
                      <div class="privilege-detail__item-actions">
                        <gl-button variant="ghost" (pressed)="resolveConflict(c)">{{ 'rostering.periodDetail.resolve' | translate }}</gl-button>
                      </div>
                    }
                  </div>
                }
              </div>
            }
          </section>
        </div>
      } @else {
        <div class="contract-form">
          <div class="contract-form__card">
            <gl-skeleton height="1.75rem" width="14rem" />
            <gl-skeleton height="1rem" width="20rem" />
          </div>
          <div class="contract-form__card">
            <gl-skeleton height="1.25rem" width="10rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" width="60%" />
          </div>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class RosterPeriodDetailPage {
  private readonly periodService = inject(RosterPeriodService);
  private readonly employeeService = inject(EmployeeService);
  private readonly shiftService = inject(ShiftService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  protected readonly translate = inject(TranslateService);

  protected readonly period = signal<RosterPeriod | null>(null);
  protected readonly entries = signal<RosterEntry[]>([]);
  protected readonly conflicts = signal<RosterConflict[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly shifts = signal<Shift[]>([]);
  protected readonly shiftOptions = computed(() => this.shifts().map((s) => ({ label: `${s.code} — ${s.name}`, value: s.id })));
  protected readonly actionLoading = signal(false);
  protected readonly addingEntry = signal(false);
  protected readonly detecting = signal(false);
  protected readonly showResolvedConflicts = signal(false);
  protected readonly reassigningEntryId = signal<string | null>(null);

  protected readonly badgeTone = statusBadgeTone;

  protected newEntryEmployeeIdInput: string | null = null;
  protected newEntryShiftIdInput: string | null = null;
  protected newEntryDateInput = '';
  protected newEntryNotesInput = '';

  protected reassignEmployeeIdInput: string | null = null;
  protected reassignReasonInput = '';

  private periodId!: string;

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.shiftService.listShifts(null, false).subscribe((shifts) => this.shifts.set([...shifts]));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.periodId = id;
        this.load();
      }
    });
  }

  protected statusLabel(status: string): string {
    const key = PERIOD_STATUS_TRANSLATION_KEYS[status] ?? status;
    return this.translate.instant(`rostering.periodStatuses.${key}`);
  }

  private load(): void {
    this.periodService.getById(this.periodId).subscribe((period) => this.period.set(period));
    this.loadEntries();
    this.loadConflicts();
  }

  private loadEntries(): void {
    this.periodService.listEntries(this.periodId).subscribe((entries) => this.entries.set([...entries]));
  }

  private loadConflicts(): void {
    this.periodService.listConflicts(this.periodId, this.showResolvedConflicts()).subscribe((conflicts) => this.conflicts.set([...conflicts]));
  }

  protected submitForReview(): void {
    this.runLifecycleAction(this.periodService.submitForReview(this.periodId), this.translate.instant('rostering.periodDetail.toast.submittedForReview'));
  }

  protected submitForApproval(): void {
    this.runLifecycleAction(this.periodService.submitForApproval(this.periodId), this.translate.instant('rostering.periodDetail.toast.submittedForApproval'));
  }

  protected sendBackToDraft(): void {
    this.runLifecycleAction(this.periodService.sendBackToDraft(this.periodId), this.translate.instant('rostering.periodDetail.toast.sentBackToDraft'));
  }

  protected publish(): void {
    this.runLifecycleAction(this.periodService.publish(this.periodId), this.translate.instant('rostering.periodDetail.toast.published'));
  }

  protected lock(): void {
    this.runLifecycleAction(this.periodService.lock(this.periodId), this.translate.instant('rostering.periodDetail.toast.locked'));
  }

  protected close(): void {
    this.runLifecycleAction(this.periodService.close(this.periodId), this.translate.instant('rostering.periodDetail.toast.closed'));
  }

  private runLifecycleAction(request$: import('rxjs').Observable<void>, successMessage: string): void {
    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(successMessage);
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('rostering.periodDetail.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected addEntry(): void {
    if (!this.newEntryShiftIdInput || !this.newEntryDateInput) {
      return;
    }

    this.addingEntry.set(true);

    this.periodService
      .addEntry(
        this.periodId,
        { employeeId: this.newEntryEmployeeIdInput, shiftId: this.newEntryShiftIdInput, entryDate: this.newEntryDateInput, notes: this.newEntryNotesInput || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('rostering.periodDetail.toast.entryAdded'));
          this.addingEntry.set(false);
          this.newEntryEmployeeIdInput = null;
          this.newEntryShiftIdInput = null;
          this.newEntryDateInput = '';
          this.newEntryNotesInput = '';
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('rostering.periodDetail.toast.addEntryFailed'));
          this.addingEntry.set(false);
        },
      });
  }

  protected startReassign(entry: RosterEntry): void {
    this.reassigningEntryId.set(entry.id);
    this.reassignEmployeeIdInput = entry.employeeId;
    this.reassignReasonInput = '';
  }

  protected cancelReassign(): void {
    this.reassigningEntryId.set(null);
  }

  protected confirmReassign(): void {
    const entryId = this.reassigningEntryId();

    if (!entryId) {
      return;
    }

    this.periodService.reassignEntry(entryId, this.reassignEmployeeIdInput, this.reassignReasonInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('rostering.periodDetail.toast.entryReassigned'));
        this.reassigningEntryId.set(null);
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('rostering.periodDetail.toast.reassignEntryFailed')),
    });
  }

  protected removeEntry(entry: RosterEntry): void {
    this.periodService.removeEntry(entry.id, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('rostering.periodDetail.toast.entryRemoved'));
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('rostering.periodDetail.toast.removeEntryFailed')),
    });
  }

  protected detectConflicts(): void {
    this.detecting.set(true);

    this.periodService.detectConflicts(this.periodId).subscribe({
      next: (count) => {
        this.toastService.success(this.translate.instant('rostering.periodDetail.toast.conflictsDetected', { count }));
        this.detecting.set(false);
        this.loadConflicts();
      },
      error: () => {
        this.toastService.error(this.translate.instant('rostering.periodDetail.toast.conflictDetectionFailed'));
        this.detecting.set(false);
      },
    });
  }

  protected toggleShowResolvedConflicts(): void {
    this.showResolvedConflicts.update((value) => !value);
    this.loadConflicts();
  }

  protected resolveConflict(conflict: RosterConflict): void {
    this.periodService.resolveConflict(conflict.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('rostering.periodDetail.toast.conflictResolved'));
        this.loadConflicts();
      },
      error: () => this.toastService.error(this.translate.instant('rostering.periodDetail.toast.resolveConflictFailed')),
    });
  }
}
