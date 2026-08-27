import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { ABSENCE_TYPES, AbsenceRecord } from './absences.models';
import { AbsenceService } from './absences.service';

@Component({
  selector: 'his-hr-absences-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Absence Management</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Run Reconciliation</h2>
            <p class="master-data-page__empty">
              Classifies every absent/exception attendance day in range against approved leave and roster
              schedules. Safe to re-run -- never overwrites an existing record.
            </p>
            <label class="master-data-page__field" for="reconcile-employee">
              Employee <span aria-hidden="true">*</span>
              <p-select
                inputId="reconcile-employee"
                [(ngModel)]="reconcileEmployeeId"
                [ngModelOptions]="{ standalone: true }"
                [options]="employees()"
                optionLabel="fullName"
                optionValue="id"
                placeholder="Select employee..."
                [filter]="true"
                fluid
              />
            </label>
            <div class="eval-page__row">
              <gl-input label="From" type="date" placeholder="YYYY-MM-DD" [(ngModel)]="reconcileDateFrom" [ngModelOptions]="{ standalone: true }" />
              <gl-input label="To" type="date" placeholder="YYYY-MM-DD" [(ngModel)]="reconcileDateTo" [ngModelOptions]="{ standalone: true }" />
            </div>
            <div class="master-data-page__form-actions">
              <gl-button [loading]="reconciling()" [disabled]="!reconcileEmployeeId || !reconcileDateFrom || !reconcileDateTo" (pressed)="runReconciliation()">
                Run Reconciliation
              </gl-button>
            </div>
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">Absence Records</h2>
            </div>

            <div class="eval-page__row">
              <label class="master-data-page__field" for="absence-filter-employee">
                Employee
                <p-select
                  inputId="absence-filter-employee"
                  [(ngModel)]="filterEmployeeId"
                  [ngModelOptions]="{ standalone: true }"
                  (ngModelChange)="loadRecords()"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="All employees"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="absence-filter-type">
                Type
                <p-select
                  inputId="absence-filter-type"
                  [(ngModel)]="filterAbsenceType"
                  [ngModelOptions]="{ standalone: true }"
                  (ngModelChange)="loadRecords()"
                  [options]="absenceTypes"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="All types"
                  [showClear]="true"
                  fluid
                />
              </label>
            </div>

            @if (records().length === 0) {
              <p class="master-data-page__empty">No absence records yet.</p>
            } @else {
              <div class="eval-page__list">
                @for (r of records(); track r.id) {
                  <div class="eval-page__item">
                    <button type="button" class="eval-page__item-header" (click)="toggleExpanded(r.id)">
                      <span>{{ r.employeeName }}</span>
                      <span>{{ r.absenceDate }}</span>
                      <span>{{ r.absenceType }}</span>
                      <span class="eval-page__status-badge">{{ r.isEscalated ? 'Escalated' : 'Not escalated' }}</span>
                    </button>

                    @if (expandedId() === r.id) {
                      <div class="eval-page__item-body">
                        @if (r.notes) { <p>Notes: {{ r.notes }}</p> }
                        @if (r.isEscalated) {
                          <p>Escalated by {{ r.escalatedByName }} at {{ r.escalatedAt?.substring(0, 16) }}@if (r.escalationNotes) { — {{ r.escalationNotes }} }</p>
                        }

                        <div class="eval-page__row">
                          <label class="master-data-page__field" for="absence-reclassify-type">
                            Reclassify As
                            <p-select
                              inputId="absence-reclassify-type"
                              [(ngModel)]="reclassifyTypeInput"
                              [ngModelOptions]="{ standalone: true }"
                              [options]="absenceTypes"
                              optionLabel="label"
                              optionValue="value"
                              fluid
                            />
                          </label>
                          <gl-input label="Reclassify Notes" [(ngModel)]="reclassifyNotesInput" [ngModelOptions]="{ standalone: true }" />
                        </div>
                        <div class="eval-page__actions">
                          <gl-button variant="secondary" (pressed)="reclassify(r)">Reclassify</gl-button>
                        </div>

                        @if (!r.isEscalated) {
                          <div class="eval-page__row">
                            <label class="master-data-page__field" for="absence-escalated-by">
                              Escalated By
                              <p-select
                                inputId="absence-escalated-by"
                                [(ngModel)]="escalatedByInput"
                                [ngModelOptions]="{ standalone: true }"
                                [options]="employees()"
                                optionLabel="fullName"
                                optionValue="id"
                                placeholder="Select employee..."
                                [filter]="true"
                                fluid
                              />
                            </label>
                            <gl-input label="Escalation Notes" [(ngModel)]="escalationNotesInput" [ngModelOptions]="{ standalone: true }" />
                          </div>
                          <div class="eval-page__actions">
                            <gl-button variant="danger" [disabled]="!escalatedByInput" (pressed)="escalate(r)">Escalate</gl-button>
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
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../oppe/oppe.page.scss',
})
export class AbsencesPage {
  private readonly absenceService = inject(AbsenceService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);

  protected readonly absenceTypes = [...ABSENCE_TYPES];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly records = signal<AbsenceRecord[]>([]);
  protected readonly expandedId = signal<string | null>(null);
  protected readonly reconciling = signal(false);

  protected filterEmployeeId: string | null = null;
  protected filterAbsenceType: number | null = null;

  protected reconcileEmployeeId: string | null = null;
  protected reconcileDateFrom = '';
  protected reconcileDateTo = '';

  protected reclassifyTypeInput = 3;
  protected reclassifyNotesInput = '';
  protected escalatedByInput: string | null = null;
  protected escalationNotesInput = '';

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadRecords();
  }

  protected loadRecords(): void {
    this.absenceService.list(this.filterEmployeeId, this.filterAbsenceType, null, null).subscribe((records) => this.records.set([...records]));
  }

  protected toggleExpanded(id: string): void {
    this.expandedId.set(this.expandedId() === id ? null : id);
    this.reclassifyNotesInput = '';
    this.escalatedByInput = null;
    this.escalationNotesInput = '';
  }

  protected runReconciliation(): void {
    if (!this.reconcileEmployeeId || !this.reconcileDateFrom || !this.reconcileDateTo) {
      return;
    }

    this.reconciling.set(true);

    this.absenceService.reconcile(this.reconcileEmployeeId, this.reconcileDateFrom, this.reconcileDateTo).subscribe({
      next: (count) => {
        this.toastService.success(`Reconciliation complete: ${count} new absence record(s) created.`);
        this.reconciling.set(false);
        this.loadRecords();
      },
      error: () => {
        this.toastService.error('Failed to run reconciliation.');
        this.reconciling.set(false);
      },
    });
  }

  protected reclassify(record: AbsenceRecord): void {
    this.absenceService.reclassify(record.id, this.reclassifyTypeInput, null, this.reclassifyNotesInput || null).subscribe({
      next: () => {
        this.toastService.success('Absence reclassified.');
        this.loadRecords();
      },
      error: () => this.toastService.error('Failed to reclassify absence.'),
    });
  }

  protected escalate(record: AbsenceRecord): void {
    if (!this.escalatedByInput) {
      return;
    }

    this.absenceService.escalate(record.id, this.escalatedByInput, this.escalationNotesInput || null).subscribe({
      next: () => {
        this.toastService.success('Absence escalated.');
        this.loadRecords();
      },
      error: () => this.toastService.error('Failed to escalate absence.'),
    });
  }
}
