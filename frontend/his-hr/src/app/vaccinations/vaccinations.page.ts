import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { IMMUNITY_STATUSES, VaccinationRecord } from './vaccinations.models';
import { VaccinationService } from './vaccinations.service';

type VaccinationsTab = 'all' | 'expiring';

@Component({
  selector: 'his-hr-vaccinations-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Vaccinations</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Vaccination Record</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field">
                Employee <span aria-hidden="true">*</span>
                <select class="master-data-page__select" formControlName="employeeId">
                  <option [ngValue]="null">Select employee...</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.employeeNumber }} — {{ e.fullName }}</option>
                  }
                </select>
              </label>

              <gl-input label="Vaccine Name" formControlName="vaccineName" [required]="true" />
              <div class="eval-page__row">
                <gl-input label="Dose Number" type="number" formControlName="doseNumber" [required]="true" />
                <gl-input type="date" label="Date Administered" formControlName="dateAdministered" [required]="true" placeholder="YYYY-MM-DD" />
              </div>
              <div class="eval-page__row">
                <gl-input label="Administered By" formControlName="administeredBy" placeholder="optional" />
                <gl-input label="Batch / Lot Number" formControlName="batchLotNumber" placeholder="optional" />
              </div>
              <gl-input label="Booster Due Date" formControlName="boosterDueDate" placeholder="optional, YYYY-MM-DD" />
              <gl-input label="Notes" formControlName="notes" placeholder="optional" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Add Record</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">Records</h2>
              <label class="master-data-page__field">
                Filter by Employee
                <select class="master-data-page__select" [(ngModel)]="employeeFilterId" [ngModelOptions]="{ standalone: true }" (ngModelChange)="loadRecords()">
                  <option [ngValue]="null">All employees</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.fullName }}</option>
                  }
                </select>
              </label>
            </div>

            <div class="master-data-page__tabs" role="tablist">
              <button type="button" role="tab" class="master-data-page__tab" [class.master-data-page__tab--active]="activeTab() === 'all'" (click)="setTab('all')">
                All Records
              </button>
              <button type="button" role="tab" class="master-data-page__tab" [class.master-data-page__tab--active]="activeTab() === 'expiring'" (click)="setTab('expiring')">
                Expiring Boosters
              </button>
            </div>

            @if (activeTab() === 'expiring') {
              <div class="eval-page__row">
                <gl-input label="Days Ahead" type="number" [(ngModel)]="daysAheadInput" [ngModelOptions]="{ standalone: true }" (ngModelChange)="loadRecords()" />
              </div>
            }

            @if (records().length === 0) {
              <p class="master-data-page__empty">No vaccination records found.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Vaccine</th>
                      <th>Dose</th>
                      <th>Administered</th>
                      <th>Titer Result</th>
                      <th>Immunity</th>
                      <th>Booster Due</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (r of records(); track r.id) {
                      <tr>
                        <td>{{ r.employeeName }}</td>
                        <td>{{ r.vaccineName }}</td>
                        <td>{{ r.doseNumber }}</td>
                        <td>{{ r.dateAdministered }}</td>
                        <td>{{ r.titerResult ?? '—' }}</td>
                        <td>{{ r.immunityStatus ?? '—' }}</td>
                        <td>{{ r.boosterDueDate ?? '—' }}</td>
                        <td class="master-data-page__actions-col">
                          @if (editingId() === r.id) {
                            <div class="contract-form__row">
                              <gl-input label="Titer Result" [(ngModel)]="titerResultInput" [ngModelOptions]="{ standalone: true }" />
                              <label class="master-data-page__field">
                                Immunity Status
                                <select class="master-data-page__select" [(ngModel)]="immunityStatusInput" [ngModelOptions]="{ standalone: true }">
                                  @for (s of immunityStatuses; track s.value) {
                                    <option [ngValue]="s.value">{{ s.label }}</option>
                                  }
                                </select>
                              </label>
                              <gl-button [loading]="savingTiterResult()" [disabled]="!titerResultInput" (pressed)="saveTiterResult(r)">Save</gl-button>
                              <gl-button variant="secondary" (pressed)="cancelEdit()">Cancel</gl-button>
                            </div>
                          } @else {
                            <gl-button variant="ghost" (pressed)="startEdit(r)">Record Titer Result</gl-button>
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class VaccinationsPage {
  private readonly vaccinationService = inject(VaccinationService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly immunityStatuses = IMMUNITY_STATUSES;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly records = signal<VaccinationRecord[]>([]);
  protected readonly creating = signal(false);
  protected readonly activeTab = signal<VaccinationsTab>('all');
  protected readonly editingId = signal<string | null>(null);
  protected readonly savingTiterResult = signal(false);

  protected employeeFilterId: string | null = null;
  protected daysAheadInput = 90;
  protected titerResultInput = '';
  protected immunityStatusInput = 1;

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    vaccineName: ['', Validators.required],
    doseNumber: [1, Validators.required],
    dateAdministered: ['', Validators.required],
    administeredBy: [''],
    batchLotNumber: [''],
    boosterDueDate: [''],
    notes: [''],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadRecords();
  }

  protected setTab(tab: VaccinationsTab): void {
    this.activeTab.set(tab);
    this.loadRecords();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.creating.set(true);

    this.vaccinationService
      .create(
        {
          employeeId: value.employeeId,
          vaccineName: value.vaccineName,
          doseNumber: value.doseNumber,
          dateAdministered: value.dateAdministered,
          administeredBy: value.administeredBy || null,
          batchLotNumber: value.batchLotNumber || null,
          boosterDueDate: value.boosterDueDate || null,
          notes: value.notes || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Vaccination record added.');
          this.form.reset({ doseNumber: 1 });
          this.creating.set(false);
          this.loadRecords();
        },
        error: () => {
          this.toastService.error('Failed to add vaccination record.');
          this.creating.set(false);
        },
      });
  }

  protected startEdit(record: VaccinationRecord): void {
    this.editingId.set(record.id);
    this.titerResultInput = '';
    this.immunityStatusInput = 1;
  }

  protected cancelEdit(): void {
    this.editingId.set(null);
  }

  protected saveTiterResult(record: VaccinationRecord): void {
    if (!this.titerResultInput) {
      return;
    }

    this.savingTiterResult.set(true);

    this.vaccinationService.recordTiterResult(record.id, this.titerResultInput, this.immunityStatusInput).subscribe({
      next: () => {
        this.toastService.success('Titer result recorded.');
        this.savingTiterResult.set(false);
        this.editingId.set(null);
        this.loadRecords();
      },
      error: () => {
        this.toastService.error('Failed to record titer result — it may already be set.');
        this.savingTiterResult.set(false);
      },
    });
  }

  protected loadRecords(): void {
    if (this.activeTab() === 'expiring') {
      this.vaccinationService.listExpiring(this.daysAheadInput || 90, 1, 50).subscribe((page) => this.records.set([...page.items]));
    } else {
      this.vaccinationService.list(this.employeeFilterId, 1, 50).subscribe((page) => this.records.set([...page.items]));
    }
  }
}
