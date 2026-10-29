import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { ABSENCE_TYPES, AbsenceRecord } from './absences.models';
import { AbsenceService } from './absences.service';

@Component({
  selector: 'his-hr-absences-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'absences.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'absences.list.runReconciliation' | translate }}</h2>
            <p class="master-data-page__empty">
              {{ 'absences.list.reconciliationDescription' | translate }}
            </p>
            <label class="master-data-page__field" for="reconcile-employee">
              {{ 'absences.list.employee' | translate }} <span aria-hidden="true">*</span>
              <p-select
                inputId="reconcile-employee"
                [(ngModel)]="reconcileEmployeeId"
                [ngModelOptions]="{ standalone: true }"
                [options]="employees()"
                optionLabel="fullName"
                optionValue="id"
                [placeholder]="'absences.list.selectEmployee' | translate"
                [filter]="true"
                fluid
              />
            </label>
            <div class="eval-page__row">
              <gl-input [label]="'absences.list.from' | translate" type="date" placeholder="YYYY-MM-DD" [(ngModel)]="reconcileDateFrom" [ngModelOptions]="{ standalone: true }" />
              <gl-input [label]="'absences.list.to' | translate" type="date" placeholder="YYYY-MM-DD" [(ngModel)]="reconcileDateTo" [ngModelOptions]="{ standalone: true }" />
            </div>
            <div class="master-data-page__form-actions">
              <gl-button [loading]="reconciling()" [disabled]="!reconcileEmployeeId || !reconcileDateFrom || !reconcileDateTo" (pressed)="runReconciliation()">
                {{ 'absences.list.runReconciliation' | translate }}
              </gl-button>
            </div>
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">{{ 'absences.list.recordsTitle' | translate }}</h2>
            </div>

            <div class="eval-page__row">
              <label class="master-data-page__field" for="absence-filter-employee">
                {{ 'absences.list.employee' | translate }}
                <p-select
                  inputId="absence-filter-employee"
                  [(ngModel)]="filterEmployeeId"
                  [ngModelOptions]="{ standalone: true }"
                  (ngModelChange)="loadRecords()"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'absences.list.allEmployees' | translate"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="absence-filter-type">
                {{ 'common.type' | translate }}
                <p-select
                  inputId="absence-filter-type"
                  [(ngModel)]="filterAbsenceType"
                  [ngModelOptions]="{ standalone: true }"
                  (ngModelChange)="loadRecords()"
                  [options]="absenceTypes()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'absences.list.allTypes' | translate"
                  [showClear]="true"
                  fluid
                />
              </label>
            </div>

            @if (records().length === 0) {
              <p class="master-data-page__empty">{{ 'absences.list.noResults' | translate }}</p>
            } @else {
              <div class="eval-page__list">
                @for (r of records(); track r.id) {
                  <div class="eval-page__item">
                    <button type="button" class="eval-page__item-header" (click)="toggleExpanded(r.id)">
                      <span>{{ r.employeeName }}</span>
                      <span>{{ r.absenceDate }}</span>
                      <span>{{ absenceTypeLabel(r.absenceType) }}</span>
                      <span class="eval-page__status-badge">{{ (r.isEscalated ? 'absences.list.escalated' : 'absences.list.notEscalated') | translate }}</span>
                    </button>

                    @if (expandedId() === r.id) {
                      <div class="eval-page__item-body">
                        @if (r.notes) { <p>{{ 'absences.list.notes' | translate }}: {{ r.notes }}</p> }
                        @if (r.isEscalated) {
                          <p>{{ translate.instant('absences.list.escalatedBySummary', { name: r.escalatedByName, at: (r.escalatedAt | date: 'yyyy-MM-dd HH:mm') }) }}@if (r.escalationNotes) { — {{ r.escalationNotes }} }</p>
                        }

                        <div class="eval-page__row">
                          <label class="master-data-page__field" for="absence-reclassify-type">
                            {{ 'absences.list.reclassifyAs' | translate }}
                            <p-select
                              inputId="absence-reclassify-type"
                              [(ngModel)]="reclassifyTypeInput"
                              [ngModelOptions]="{ standalone: true }"
                              [options]="absenceTypes()"
                              optionLabel="label"
                              optionValue="value"
                              fluid
                            />
                          </label>
                          <gl-input [multiline]="true" [label]="'absences.list.reclassifyNotes' | translate" [(ngModel)]="reclassifyNotesInput" [ngModelOptions]="{ standalone: true }" />
                        </div>
                        <div class="eval-page__actions">
                          <gl-button variant="secondary" (pressed)="reclassify(r)">{{ 'absences.list.reclassify' | translate }}</gl-button>
                        </div>

                        @if (!r.isEscalated) {
                          <div class="eval-page__row">
                            <label class="master-data-page__field" for="absence-escalated-by">
                              {{ 'absences.list.escalatedByField' | translate }}
                              <p-select
                                inputId="absence-escalated-by"
                                [(ngModel)]="escalatedByInput"
                                [ngModelOptions]="{ standalone: true }"
                                [options]="employees()"
                                optionLabel="fullName"
                                optionValue="id"
                                [placeholder]="'absences.list.selectEmployee' | translate"
                                [filter]="true"
                                fluid
                              />
                            </label>
                            <gl-input [multiline]="true" [label]="'absences.list.escalationNotes' | translate" [(ngModel)]="escalationNotesInput" [ngModelOptions]="{ standalone: true }" />
                          </div>
                          <div class="eval-page__actions">
                            <gl-button variant="danger" [disabled]="!escalatedByInput" (pressed)="escalate(r)">{{ 'absences.list.escalate' | translate }}</gl-button>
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
  protected readonly translate = inject(TranslateService);

  protected readonly absenceTypes = computed(() => {
    this.translate.currentLang();
    return ABSENCE_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`absences.types.${t.translationKey}`) }));
  });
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

  protected absenceTypeLabel(typeName: string): string {
    const type = ABSENCE_TYPES.find((t) => t.name === typeName);
    return type ? this.translate.instant(`absences.types.${type.translationKey}`) : typeName;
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
        this.toastService.success(this.translate.instant('absences.toast.reconciliationComplete', { count }));
        this.reconciling.set(false);
        this.loadRecords();
      },
      error: () => {
        this.toastService.error(this.translate.instant('absences.toast.reconciliationFailed'));
        this.reconciling.set(false);
      },
    });
  }

  protected reclassify(record: AbsenceRecord): void {
    this.absenceService.reclassify(record.id, this.reclassifyTypeInput, null, this.reclassifyNotesInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('absences.toast.reclassified'));
        this.loadRecords();
      },
      error: () => this.toastService.error(this.translate.instant('absences.toast.reclassifyFailed')),
    });
  }

  protected escalate(record: AbsenceRecord): void {
    if (!this.escalatedByInput) {
      return;
    }

    this.absenceService.escalate(record.id, this.escalatedByInput, this.escalationNotesInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('absences.toast.escalated'));
        this.loadRecords();
      },
      error: () => this.toastService.error(this.translate.instant('absences.toast.escalateFailed')),
    });
  }
}
