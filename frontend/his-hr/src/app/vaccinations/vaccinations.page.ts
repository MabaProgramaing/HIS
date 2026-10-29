import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  InputComponent, statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { IMMUNITY_STATUSES, VaccinationRecord } from './vaccinations.models';
import { VaccinationService } from './vaccinations.service';

type VaccinationsTab = 'all' | 'expiring';

@Component({
  selector: 'his-hr-vaccinations-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    DynamicFormComponent,
    FormsModule,
    SelectModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    TabsModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'vaccinations.form.title' | translate }}</h2>

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'vaccinations.form.submit' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="records()"
              [columns]="columns()"
              [lazy]="false"
              [rowKey]="'id'"
              [title]="'vaccinations.list.title' | translate"
              [showFiltersButton]="true"
              [activeFilterSummary]="activeFilterSummary()"
              (clearFilters)="clearFilters()"
            >
              <ng-template glFilters>
                <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
                  <p-tablist>
                    <p-tab value="all">{{ 'vaccinations.list.tabAll' | translate }}</p-tab>
                    <p-tab value="expiring">{{ 'vaccinations.list.tabExpiring' | translate }}</p-tab>
                  </p-tablist>
                </p-tabs>

                <label class="master-data-page__field" for="vaccination-employee-filter-id">
                  {{ 'vaccinations.list.filterByEmployee' | translate }}
                  <p-select
                    inputId="vaccination-employee-filter-id"
                    [ngModel]="employeeFilterId()"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="employeeFilterId.set($event); loadRecords()"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    [placeholder]="'vaccinations.list.allEmployees' | translate"
                    [showClear]="true"
                    [filter]="true"
                    fluid
                  />
                </label>

                @if (activeTab() === 'expiring') {
                  <gl-input
                    [label]="'vaccinations.list.daysAhead' | translate"
                    type="number"
                    [(ngModel)]="daysAheadInput"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="loadRecords()"
                  />
                }
              </ng-template>
              <ng-template glCell="immunity" let-r>
                <span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(r.immunityStatus)">{{ immunityStatusLabel(r.immunityStatus) }}</span>
              </ng-template>
              <ng-template glCell="actions" let-r>
                @if (editingId() === r.id) {
                  <div class="contract-form__row">
                    <gl-input [label]="'vaccinations.list.titerResult' | translate" [(ngModel)]="titerResultInput" [ngModelOptions]="{ standalone: true }" />
                    <label class="master-data-page__field" for="vaccination-immunity-status-input">
                      {{ 'vaccinations.list.immunityStatus' | translate }}
                      <p-select
                        inputId="vaccination-immunity-status-input"
                        [(ngModel)]="immunityStatusInput"
                        [ngModelOptions]="{ standalone: true }"
                        [options]="immunityStatuses()"
                        optionLabel="label"
                        optionValue="value"
                        fluid
                      />
                    </label>
                    <gl-button [loading]="savingTiterResult()" [disabled]="!titerResultInput" (pressed)="saveTiterResult(r)">
                      {{ 'common.save' | translate }}
                    </gl-button>
                    <gl-button variant="secondary" (pressed)="cancelEdit()">{{ 'common.cancel' | translate }}</gl-button>
                  </div>
                } @else {
                  <gl-button variant="ghost" (pressed)="startEdit(r)">{{ 'vaccinations.list.recordTiterResult' | translate }}</gl-button>
                }
              </ng-template>
            </gl-data-table>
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
  private readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly immunityStatuses = computed(() => {
    this.translate.currentLang();
    return IMMUNITY_STATUSES.map((s) => ({ value: s.value, label: this.translate.instant(`vaccinations.immunityStatuses.${s.translationKey}`) }));
  });
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((x) => ({ id: x.id, label: `${x.employeeNumber} — ${x.fullName}` })));
  protected readonly records = signal<VaccinationRecord[]>([]);
  protected readonly creating = signal(false);
  protected readonly activeTab = signal<VaccinationsTab>('all');
  protected readonly editingId = signal<string | null>(null);
  protected readonly savingTiterResult = signal(false);

  protected readonly activeFilterSummary = computed(() => {
    const summary: string[] = [];
    if (this.activeTab() === 'expiring') summary.push(this.translate.instant('vaccinations.list.tabExpiring'));
    const id = this.employeeFilterId();
    const match = id ? this.employees().find((e) => e.id === id) : null;
    if (match) summary.push(match.fullName);
    return summary;
  });

  protected readonly columns = computed<DataTableColumn<VaccinationRecord>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('vaccinations.list.columnEmployee'), alwaysVisible: true, cell: (r) => r.employeeName },
      { key: 'vaccine', header: this.translate.instant('vaccinations.list.columnVaccine'), cell: (r) => r.vaccineName },
      { key: 'dose', header: this.translate.instant('vaccinations.list.columnDose'), cell: (r) => String(r.doseNumber) },
      { key: 'administered', header: this.translate.instant('vaccinations.list.columnAdministered'), cell: (r) => r.dateAdministered },
      { key: 'titerResult', header: this.translate.instant('vaccinations.list.columnTiterResult'), cell: (r) => r.titerResult ?? '—' },
      { key: 'immunity', header: this.translate.instant('vaccinations.list.columnImmunity'), exportable: false },
      { key: 'boosterDue', header: this.translate.instant('vaccinations.list.columnBoosterDue'), cell: (r) => r.boosterDueDate ?? '—' },
      { key: 'actions', header: this.translate.instant('common.actions'), exportable: false },
    ];
  });

  protected readonly employeeFilterId = signal<string | null>(null);
  protected daysAheadInput = 90;
  protected titerResultInput = '';
  protected immunityStatusInput = 1;

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'vaccineName', fieldType: 'text', required: true },
    { key: 'doseNumber', fieldType: 'number', required: true },
    { key: 'dateAdministered', fieldType: 'date', required: true },
    { key: 'administeredBy', fieldType: 'text' },
    { key: 'batchLotNumber', fieldType: 'text' },
    { key: 'boosterDueDate', fieldType: 'text' },
    { key: 'notes', fieldType: 'textarea' },
  ];

  protected readonly form = buildFormGroup({ id: 'vaccination', fields: VaccinationsPage.FIELDS }, { doseNumber: 1 });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'vaccination',
      fields: [
        { ...VaccinationsPage.FIELDS[0], label: this.translate.instant('vaccinations.form.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('vaccinations.form.selectEmployee') } },
        { ...VaccinationsPage.FIELDS[1], label: this.translate.instant('vaccinations.form.vaccineName') },
        { ...VaccinationsPage.FIELDS[2], label: this.translate.instant('vaccinations.form.doseNumber') },
        { ...VaccinationsPage.FIELDS[3], label: this.translate.instant('vaccinations.form.dateAdministered') },
        { ...VaccinationsPage.FIELDS[4], label: this.translate.instant('vaccinations.form.administeredBy'), props: { placeholder: this.translate.instant('vaccinations.optionalPlaceholder') } },
        { ...VaccinationsPage.FIELDS[5], label: this.translate.instant('vaccinations.form.batchLotNumber'), props: { placeholder: this.translate.instant('vaccinations.optionalPlaceholder') } },
        { ...VaccinationsPage.FIELDS[6], label: this.translate.instant('vaccinations.form.boosterDueDate'), props: { placeholder: this.translate.instant('vaccinations.form.boosterDueDatePlaceholder') } },
        { ...VaccinationsPage.FIELDS[7], label: this.translate.instant('vaccinations.form.notes'), props: { placeholder: this.translate.instant('vaccinations.optionalPlaceholder') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadRecords();
  }

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.setTab(value as VaccinationsTab);
    }
  }

  protected setTab(tab: VaccinationsTab): void {
    this.activeTab.set(tab);
    this.loadRecords();
  }

  protected clearFilters(): void {
    this.activeTab.set('all');
    this.employeeFilterId.set(null);
    this.loadRecords();
  }

  protected immunityStatusLabel(status: string | null): string {
    if (!status) {
      return '—';
    }

    const match = IMMUNITY_STATUSES.find((s) => s.name === status);
    return match ? this.translate.instant(`vaccinations.immunityStatuses.${match.translationKey}`) : status;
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
          this.toastService.success(this.translate.instant('vaccinations.toast.created'));
          this.form.reset({ doseNumber: 1 });
          this.creating.set(false);
          this.loadRecords();
        },
        error: () => {
          this.toastService.error(this.translate.instant('vaccinations.toast.createFailed'));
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
        this.toastService.success(this.translate.instant('vaccinations.toast.titerRecorded'));
        this.savingTiterResult.set(false);
        this.editingId.set(null);
        this.loadRecords();
      },
      error: () => {
        this.toastService.error(this.translate.instant('vaccinations.toast.titerRecordFailed'));
        this.savingTiterResult.set(false);
      },
    });
  }

  protected loadRecords(): void {
    if (this.activeTab() === 'expiring') {
      this.vaccinationService.listExpiring(this.daysAheadInput || 90, 1, 50).subscribe((page) => this.records.set([...page.items]));
    } else {
      this.vaccinationService.list(this.employeeFilterId(), 1, 50).subscribe((page) => this.records.set([...page.items]));
    }
  }
}
