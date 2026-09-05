import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { EXPOSURE_INCIDENT_STATUSES, EXPOSURE_TYPES, ExposureIncident } from './exposure-incidents.models';
import { ExposureIncidentService } from './exposure-incidents.service';

@Component({
  selector: 'his-hr-exposure-incidents-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'exposureIncidents.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'exposureIncidents.form.title' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="exposure-employee-id">
                {{ 'exposureIncidents.form.employee' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="exposure-employee-id"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'exposureIncidents.form.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="exposure-exposure-type">
                {{ 'exposureIncidents.form.exposureType' | translate }}
                <p-select
                  inputId="exposure-exposure-type"
                  formControlName="exposureType"
                  [options]="exposureTypes()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <gl-input
                [label]="'exposureIncidents.form.incidentDateTime' | translate"
                formControlName="incidentDateTime"
                [required]="true"
                placeholder="YYYY-MM-DDTHH:MM:SSZ"
              />
              <gl-input [label]="'exposureIncidents.form.description' | translate" formControlName="description" [required]="true" />
              <gl-input
                [label]="'exposureIncidents.form.sourceDetails' | translate"
                formControlName="sourceDetails"
                [placeholder]="'exposureIncidents.optionalPlaceholder' | translate"
              />
              <gl-input [label]="'exposureIncidents.form.immediateActionTaken' | translate" formControlName="immediateActionTaken" [required]="true" />
              <gl-input
                [label]="'exposureIncidents.form.reportedBy' | translate"
                formControlName="reportedBy"
                [placeholder]="'exposureIncidents.optionalPlaceholder' | translate"
              />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'exposureIncidents.form.submit' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'exposureIncidents.list.sectionTitle' | translate }}</h2>

            <p-table [value]="incidents()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'exposureIncidents.list.columnEmployee' | translate }}</th>
                  <th>{{ 'common.type' | translate }}</th>
                  <th>{{ 'exposureIncidents.list.columnDateTime' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-i>
                <tr (click)="open(i)" class="master-data-page__row">
                  <td>{{ i.employeeName }}</td>
                  <td>{{ exposureTypeLabel(i.exposureType) }}</td>
                  <td>{{ i.incidentDateTime }}</td>
                  <td><span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(i.status)">{{ statusLabel(i.status) }}</span></td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="4" class="master-data-page__empty">{{ 'exposureIncidents.list.noResults' | translate }}</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class ExposureIncidentsPage {
  private readonly incidentService = inject(ExposureIncidentService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly exposureTypes = computed(() => {
    this.translate.currentLang();
    return EXPOSURE_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`exposureIncidents.types.${t.translationKey}`) }));
  });
  protected readonly badgeTone = statusBadgeTone;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly incidents = signal<ExposureIncident[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    exposureType: [0],
    incidentDateTime: ['', Validators.required],
    description: ['', Validators.required],
    sourceDetails: [''],
    immediateActionTaken: ['', Validators.required],
    reportedBy: [''],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadIncidents();
  }

  protected exposureTypeLabel(typeName: string): string {
    const match = EXPOSURE_TYPES.find((t) => t.name === typeName);
    return match ? this.translate.instant(`exposureIncidents.types.${match.translationKey}`) : typeName;
  }

  protected statusLabel(status: string): string {
    const match = EXPOSURE_INCIDENT_STATUSES.find((s) => s.name === status);
    return match ? this.translate.instant(`exposureIncidents.statuses.${match.translationKey}`) : status;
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

    this.incidentService
      .report(
        {
          employeeId: value.employeeId,
          exposureType: value.exposureType,
          incidentDateTime: value.incidentDateTime,
          description: value.description,
          sourceDetails: value.sourceDetails || null,
          immediateActionTaken: value.immediateActionTaken,
          reportedBy: value.reportedBy || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success(this.translate.instant('exposureIncidents.toast.reported'));
          this.creating.set(false);
          this.router.navigate(['/exposure-incidents', id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('exposureIncidents.toast.reportFailed'));
          this.creating.set(false);
        },
      });
  }

  protected open(incident: ExposureIncident): void {
    this.router.navigate(['/exposure-incidents', incident.id]);
  }

  private loadIncidents(): void {
    this.incidentService.list(null, null, null).subscribe((page) => this.incidents.set([...page.items]));
  }
}
