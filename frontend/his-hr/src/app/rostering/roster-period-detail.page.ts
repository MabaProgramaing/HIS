import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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

@Component({
  selector: 'his-hr-roster-period-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, CheckboxModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (period(); as p) {
        <div class="contract-form">
          <h1>{{ p.orgUnitName }} — {{ p.periodStart }} to {{ p.periodEnd }}</h1>

          <div class="contract-form__status-bar">
            <span>Status: <strong>{{ p.status }}</strong></span>
            <div class="contract-form__status-actions">
              @if (p.status === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="submitForReview()">Submit for Review</gl-button>
              }
              @if (p.status === 'Review') {
                <gl-button [loading]="actionLoading()" (pressed)="submitForApproval()">Submit for Approval</gl-button>
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="sendBackToDraft()">Send Back to Draft</gl-button>
              }
              @if (p.status === 'Approval') {
                <gl-button [loading]="actionLoading()" (pressed)="publish()">Publish</gl-button>
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="sendBackToDraft()">Send Back to Draft</gl-button>
              }
              @if (p.status === 'Modified') {
                <gl-button [loading]="actionLoading()" (pressed)="publish()">Republish</gl-button>
              }
              @if (p.status === 'Published' || p.status === 'Modified') {
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="lock()">Lock</gl-button>
              }
              @if (p.status === 'Locked') {
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="close()">Close</gl-button>
              }
            </div>
          </div>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Roster Entries</div>

            <p-table [value]="entries()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Date</th>
                  <th>Shift</th>
                  <th>Employee</th>
                  <th>Notes</th>
                  <th class="master-data-page__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-e>
                <tr>
                  <td>{{ e.entryDate }}</td>
                  <td>{{ e.shiftCode }} — {{ e.shiftName }}</td>
                  <td>{{ e.employeeName ?? '— (open)' }}</td>
                  <td>{{ e.notes ?? '—' }}</td>
                  <td class="master-data-page__actions-col">
                    <gl-button variant="ghost" (pressed)="startReassign(e)">Reassign</gl-button>
                    <gl-button variant="ghost" (pressed)="removeEntry(e)">Remove</gl-button>
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="privilege-detail__empty">No entries scheduled yet.</td></tr>
              </ng-template>
            </p-table>

            @if (reassigningEntryId()) {
              <div class="eval-page__row">
                <label class="master-data-page__field" for="roster-reassign-employee">
                  New Employee (blank = open shift)
                  <p-select
                    inputId="roster-reassign-employee"
                    [(ngModel)]="reassignEmployeeIdInput"
                    [ngModelOptions]="{ standalone: true }"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    placeholder="— (open)"
                    [showClear]="true"
                    [filter]="true"
                    fluid
                  />
                </label>
                <gl-input label="Reason" [(ngModel)]="reassignReasonInput" [ngModelOptions]="{ standalone: true }" />
              </div>
              <div class="eval-page__actions">
                <gl-button (pressed)="confirmReassign()">Confirm Reassign</gl-button>
                <gl-button variant="secondary" (pressed)="cancelReassign()">Cancel</gl-button>
              </div>
            }

            <div class="contract-form__section-title">Add Entry</div>
            <div class="eval-page__row">
              <label class="master-data-page__field" for="roster-entry-employee">
                Employee (blank = open shift)
                <p-select
                  inputId="roster-entry-employee"
                  [(ngModel)]="newEntryEmployeeIdInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="— (open)"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="roster-entry-shift">
                Shift <span aria-hidden="true">*</span>
                <p-select
                  inputId="roster-entry-shift"
                  [(ngModel)]="newEntryShiftIdInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="shiftOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select shift..."
                  [filter]="true"
                  fluid
                />
              </label>
            </div>
            <div class="eval-page__row">
              <gl-input label="Entry Date" type="text" placeholder="YYYY-MM-DD" [(ngModel)]="newEntryDateInput" [ngModelOptions]="{ standalone: true }" />
              <gl-input label="Notes" [(ngModel)]="newEntryNotesInput" [ngModelOptions]="{ standalone: true }" />
            </div>
            <div class="master-data-page__form-actions">
              <gl-button [loading]="addingEntry()" [disabled]="!newEntryShiftIdInput || !newEntryDateInput" (pressed)="addEntry()">
                Add Entry
              </gl-button>
            </div>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Conflicts</div>
            <div class="eval-page__actions">
              <gl-button [loading]="detecting()" (pressed)="detectConflicts()">Detect Conflicts</gl-button>
              <label class="master-data-page__toggle" for="roster-show-resolved">
                <p-checkbox
                  inputId="roster-show-resolved"
                  [binary]="true"
                  [ngModel]="showResolvedConflicts()"
                  (onChange)="toggleShowResolvedConflicts()"
                />
                Show resolved
              </label>
            </div>

            @if (conflicts().length === 0) {
              <p class="privilege-detail__empty">No conflicts found.</p>
            } @else {
              <div class="privilege-detail__list">
                @for (c of conflicts(); track c.id) {
                  <div class="privilege-detail__item">
                    <div class="privilege-detail__item-header">
                      <span><strong>[{{ c.severity }}]</strong> {{ c.type }}: {{ c.description }}</span>
                    </div>
                    @if (!c.resolvedAt) {
                      <div class="privilege-detail__item-actions">
                        <gl-button variant="ghost" (pressed)="resolveConflict(c)">Resolve</gl-button>
                      </div>
                    }
                  </div>
                }
              </div>
            }
          </section>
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
    this.runLifecycleAction(this.periodService.submitForReview(this.periodId), 'Submitted for review.');
  }

  protected submitForApproval(): void {
    this.runLifecycleAction(this.periodService.submitForApproval(this.periodId), 'Submitted for approval.');
  }

  protected sendBackToDraft(): void {
    this.runLifecycleAction(this.periodService.sendBackToDraft(this.periodId), 'Sent back to draft.');
  }

  protected publish(): void {
    this.runLifecycleAction(this.periodService.publish(this.periodId), 'Roster published.');
  }

  protected lock(): void {
    this.runLifecycleAction(this.periodService.lock(this.periodId), 'Roster locked.');
  }

  protected close(): void {
    this.runLifecycleAction(this.periodService.close(this.periodId), 'Roster closed.');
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
        this.toastService.error('That action is not valid for this roster right now.');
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
          this.toastService.success('Entry added.');
          this.addingEntry.set(false);
          this.newEntryEmployeeIdInput = null;
          this.newEntryShiftIdInput = null;
          this.newEntryDateInput = '';
          this.newEntryNotesInput = '';
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to add entry.');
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
        this.toastService.success('Entry reassigned.');
        this.reassigningEntryId.set(null);
        this.load();
      },
      error: () => this.toastService.error('Failed to reassign entry.'),
    });
  }

  protected removeEntry(entry: RosterEntry): void {
    this.periodService.removeEntry(entry.id, null).subscribe({
      next: () => {
        this.toastService.success('Entry removed.');
        this.load();
      },
      error: () => this.toastService.error('Failed to remove entry.'),
    });
  }

  protected detectConflicts(): void {
    this.detecting.set(true);

    this.periodService.detectConflicts(this.periodId).subscribe({
      next: (count) => {
        this.toastService.success(`Conflict detection complete: ${count} finding(s).`);
        this.detecting.set(false);
        this.loadConflicts();
      },
      error: () => {
        this.toastService.error('Failed to run conflict detection.');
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
        this.toastService.success('Conflict resolved.');
        this.loadConflicts();
      },
      error: () => this.toastService.error('Failed to resolve conflict.'),
    });
  }
}
