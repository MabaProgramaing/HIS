import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent,
  statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { EXPOSURE_INCIDENT_STATUSES, EXPOSURE_TYPES, ExposureIncident } from './exposure-incidents.models';
import { ExposureIncidentService } from './exposure-incidents.service';

@Component({
  selector: 'his-hr-exposure-incidents-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, DynamicFormComponent,
    DataTableCellDirective, DataTableComponent, HrNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'exposureIncidents.form.title' | translate }}</h2>

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'exposureIncidents.form.submit' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="incidents()"
              [columns]="columns()"
              [lazy]="false"
              [clickableRows]="true"
              [rowKey]="'id'"
              [title]="'exposureIncidents.list.sectionTitle' | translate"
              (rowClick)="open($event)"
            >
              <ng-template glCell="status" let-i>
                <span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(i.status)">{{ statusLabel(i.status) }}</span>
              </ng-template>
            </gl-data-table>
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
  private readonly translate = inject(TranslateService);

  protected readonly exposureTypes = computed(() => {
    this.translate.currentLang();
    return EXPOSURE_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`exposureIncidents.types.${t.translationKey}`) }));
  });
  protected readonly exposureTypeFieldOptions = computed<readonly FieldOption[]>(() => this.exposureTypes().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly badgeTone = statusBadgeTone;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((x) => ({ id: x.id, label: `${x.employeeNumber} — ${x.fullName}` })));
  protected readonly incidents = signal<ExposureIncident[]>([]);
  protected readonly creating = signal(false);

  protected readonly columns = computed<DataTableColumn<ExposureIncident>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('exposureIncidents.list.columnEmployee'), alwaysVisible: true, cell: (i) => i.employeeName },
      { key: 'type', header: this.translate.instant('common.type'), cell: (i) => this.exposureTypeLabel(i.exposureType) },
      { key: 'dateTime', header: this.translate.instant('exposureIncidents.list.columnDateTime'), cell: (i) => i.incidentDateTime },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'exposureType', fieldType: 'select' },
    { key: 'incidentDateTime', fieldType: 'text', required: true },
    { key: 'description', fieldType: 'textarea', required: true },
    { key: 'sourceDetails', fieldType: 'textarea' },
    { key: 'immediateActionTaken', fieldType: 'textarea', required: true },
    { key: 'reportedBy', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup({ id: 'exposure-incident', fields: ExposureIncidentsPage.FIELDS }, { exposureType: '0' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'exposure-incident',
      fields: [
        { ...ExposureIncidentsPage.FIELDS[0], label: this.translate.instant('exposureIncidents.form.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('exposureIncidents.form.selectEmployee') } },
        { ...ExposureIncidentsPage.FIELDS[1], label: this.translate.instant('exposureIncidents.form.exposureType'), props: { options: this.exposureTypeFieldOptions() } },
        { ...ExposureIncidentsPage.FIELDS[2], label: this.translate.instant('exposureIncidents.form.incidentDateTime'), props: { placeholder: 'YYYY-MM-DDTHH:MM:SSZ' } },
        { ...ExposureIncidentsPage.FIELDS[3], label: this.translate.instant('exposureIncidents.form.description') },
        { ...ExposureIncidentsPage.FIELDS[4], label: this.translate.instant('exposureIncidents.form.sourceDetails'), props: { placeholder: this.translate.instant('exposureIncidents.optionalPlaceholder') } },
        { ...ExposureIncidentsPage.FIELDS[5], label: this.translate.instant('exposureIncidents.form.immediateActionTaken') },
        { ...ExposureIncidentsPage.FIELDS[6], label: this.translate.instant('exposureIncidents.form.reportedBy'), props: { placeholder: this.translate.instant('exposureIncidents.optionalPlaceholder') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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
          exposureType: Number(value.exposureType),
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
