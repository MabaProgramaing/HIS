import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableComponent, DataTableFiltersDirective, InputComponent, ToastService,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { EmployeeShiftAssignment, SHIFT_TYPES, Shift } from './shift.models';
import { ShiftService } from './shift.service';

type ShiftsTab = 'templates' | 'assignments';

@Component({
  selector: 'his-hr-shifts-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    DataTableComponent,
    DataTableFiltersDirective,
    InputComponent,
    DynamicFormComponent,
    FormsModule,
    CheckboxModule,
    SelectModule,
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
        <h1>{{ 'shifts.title' | translate }}</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="templates">{{ 'shifts.tabs.templates' | translate }}</p-tab>
            <p-tab value="assignments">{{ 'shifts.tabs.assignments' | translate }}</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() === 'templates') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'shifts.form.newTitle' | translate }}</h2>

              <form (ngSubmit)="createShift()" class="master-data-page__form">
                <pf-dynamic-form [definition]="shiftFormDefinition()" [form]="shiftForm" />

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingShift()" [disabled]="!shiftFormState.valid()" (pressed)="createShift()">{{ 'shifts.form.addButton' | translate }}</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <gl-data-table
                [items]="shifts()"
                [columns]="shiftColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'shifts.list.title' | translate"
                [showFiltersButton]="true"
                [activeFilterSummary]="showInactiveShifts() ? [('common.showInactive' | translate)] : []"
                (clearFilters)="showInactiveShifts.set(false); loadShifts()"
                [rowActions]="shiftRowActions()"
              >
                <ng-template glFilters>
                  <label class="master-data-page__toggle" for="shifts-show-inactive">
                    <p-checkbox
                      inputId="shifts-show-inactive"
                      [binary]="true"
                      [ngModel]="showInactiveShifts()"
                      (onChange)="toggleShowInactiveShifts()"
                    />
                    {{ 'common.showInactive' | translate }}
                  </label>
                </ng-template>
              </gl-data-table>
            </section>
          </div>
        }

        @if (activeTab() === 'assignments') {
          <label class="master-data-page__field" for="shift-assignment-employee">
            {{ 'shifts.assignments.employee' | translate }}
            <p-select
              inputId="shift-assignment-employee"
              [options]="employees()"
              optionLabel="fullName"
              optionValue="id"
              [ngModel]="selectedEmployeeId()"
              (ngModelChange)="onEmployeeChange($event)"
              [ngModelOptions]="{ standalone: true }"
              [placeholder]="'shifts.assignments.selectEmployee' | translate"
              [showClear]="true"
              [filter]="true"
              fluid
            />
          </label>

          @if (selectedEmployeeId()) {
            <section class="master-data-page__card">
              <gl-data-table
                [items]="assignments()"
                [columns]="assignmentColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'shifts.assignments.historyTitle' | translate"
              />

              <div class="eval-page__row">
                <label class="master-data-page__field" for="shift-assignment-shift">
                  {{ 'shifts.assignments.shift' | translate }}
                  <p-select
                    inputId="shift-assignment-shift"
                    [(ngModel)]="assignShiftIdInput"
                    [ngModelOptions]="{ standalone: true }"
                    [options]="activeShiftOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [placeholder]="'shifts.assignments.selectShift' | translate"
                    [filter]="true"
                    fluid
                  />
                </label>
                <gl-input [label]="'shifts.assignments.effectiveFrom' | translate" type="date" placeholder="YYYY-MM-DD" [(ngModel)]="assignEffectiveFromInput" [ngModelOptions]="{ standalone: true }" />
              </div>
              <div class="master-data-page__form-actions">
                <gl-button [disabled]="!assignShiftIdInput || !assignEffectiveFromInput" [loading]="assigning()" (pressed)="assignShift()">
                  {{ 'shifts.assignments.assignButton' | translate }}
                </gl-button>
              </div>
            </section>
          }
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class ShiftsPage {
  private readonly shiftService = inject(ShiftService);
  private readonly facilityService = inject(FacilityService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly types = computed(() => {
    this.translate.currentLang();
    return SHIFT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`shifts.types.${t.translationKey}`) }));
  });
  protected readonly typeFieldOptions = computed<readonly FieldOption[]>(() => this.types().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly activeTab = signal<ShiftsTab>('templates');
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityFieldOptions = computed<readonly FieldOption[]>(() => this.facilities().map((f) => ({ id: f.id, label: f.name })));
  protected readonly employees = signal<Employee[]>([]);
  protected readonly shifts = signal<Shift[]>([]);
  protected readonly activeShiftOptions = computed(() =>
    this.shifts()
      .filter((s) => s.isActive)
      .map((s) => ({ label: `${s.code} — ${s.name}`, value: s.id })),
  );
  protected readonly assignments = signal<EmployeeShiftAssignment[]>([]);

  protected readonly shiftColumns = computed<DataTableColumn<Shift>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'facility', header: this.translate.instant('common.facility'), cell: (row) => row.facilityName },
      { key: 'hours', header: this.translate.instant('shifts.list.columnHours'), cell: (row) => `${row.startTime.substring(0, 5)}–${row.endTime.substring(0, 5)}` },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.translate.instant(row.isActive ? 'common.active' : 'common.inactive'), tone: (row) => (row.isActive ? 'success' : 'neutral') },
    ];
  });

  protected readonly shiftRowActions = computed<DataTableRowAction<Shift>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-check-circle', label: this.translate.instant('common.activate'), visible: (row) => !row.isActive, onClick: (row) => this.toggleShiftActive(row) },
      { icon: 'pi pi-ban', label: this.translate.instant('common.deactivate'), severity: 'danger', visible: (row) => row.isActive, onClick: (row) => this.toggleShiftActive(row) },
    ];
  });

  protected readonly assignmentColumns = computed<DataTableColumn<EmployeeShiftAssignment>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'shift', header: this.translate.instant('shifts.assignments.shift'), alwaysVisible: true, cell: (row) => `${row.shiftCode} — ${row.shiftName}` },
      { key: 'effectiveFrom', header: this.translate.instant('shifts.assignments.effectiveFrom'), cell: (row) => row.effectiveFrom },
      { key: 'effectiveTo', header: this.translate.instant('shifts.assignments.effectiveTo'), cell: (row) => row.effectiveTo ?? this.translate.instant('shifts.assignments.ongoing') },
    ];
  });
  protected readonly selectedEmployeeId = signal<string | null>(null);
  protected readonly showInactiveShifts = signal(false);
  protected readonly creatingShift = signal(false);
  protected readonly assigning = signal(false);

  protected assignShiftIdInput: string | null = null;
  protected assignEffectiveFromInput = '';

  private static readonly SHIFT_FIELDS: readonly FieldDefinition[] = [
    { key: 'facilityId', fieldType: 'select', required: true },
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'type', fieldType: 'select', required: true },
    { key: 'startTime', fieldType: 'text', required: true },
    { key: 'endTime', fieldType: 'text', required: true },
    { key: 'crossesMidnight', fieldType: 'checkbox' },
    { key: 'breakMinutes', fieldType: 'number' },
    { key: 'gracePeriodMinutes', fieldType: 'number' },
    { key: 'minimumHours', fieldType: 'number', required: true },
    { key: 'maximumHours', fieldType: 'number', required: true },
    { key: 'nightWindowStart', fieldType: 'text' },
    { key: 'nightWindowEnd', fieldType: 'text' },
  ];

  protected readonly shiftForm = buildFormGroup(
    { id: 'shift', fields: ShiftsPage.SHIFT_FIELDS },
    { type: '1', crossesMidnight: false, breakMinutes: 0, gracePeriodMinutes: 0, minimumHours: 8, maximumHours: 8 },
  );
  protected readonly shiftFormState = trackFormInstanceState(this.shiftForm);

  protected readonly shiftFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'shift',
      fields: [
        { ...ShiftsPage.SHIFT_FIELDS[0], label: this.translate.instant('common.facility'), props: { options: this.facilityFieldOptions(), placeholder: this.translate.instant('shifts.form.selectFacility') } },
        { ...ShiftsPage.SHIFT_FIELDS[1], label: this.translate.instant('common.code'), props: { placeholder: 'e.g. DAY-8' } },
        { ...ShiftsPage.SHIFT_FIELDS[2], label: this.translate.instant('common.name'), props: { placeholder: 'e.g. Day Shift' } },
        { ...ShiftsPage.SHIFT_FIELDS[3], label: this.translate.instant('common.type'), props: { options: this.typeFieldOptions() } },
        { ...ShiftsPage.SHIFT_FIELDS[4], label: this.translate.instant('shifts.form.startTime'), props: { placeholder: 'HH:mm:ss' } },
        { ...ShiftsPage.SHIFT_FIELDS[5], label: this.translate.instant('shifts.form.endTime'), props: { placeholder: 'HH:mm:ss' } },
        { ...ShiftsPage.SHIFT_FIELDS[6], label: this.translate.instant('shifts.form.crossesMidnight') },
        { ...ShiftsPage.SHIFT_FIELDS[7], label: this.translate.instant('shifts.form.breakMinutes') },
        { ...ShiftsPage.SHIFT_FIELDS[8], label: this.translate.instant('shifts.form.gracePeriodMinutes') },
        { ...ShiftsPage.SHIFT_FIELDS[9], label: this.translate.instant('shifts.form.minimumHours') },
        { ...ShiftsPage.SHIFT_FIELDS[10], label: this.translate.instant('shifts.form.maximumHours') },
        { ...ShiftsPage.SHIFT_FIELDS[11], label: this.translate.instant('shifts.form.nightWindowStart'), props: { placeholder: this.translate.instant('shifts.form.timePlaceholderOptional') } },
        { ...ShiftsPage.SHIFT_FIELDS[12], label: this.translate.instant('shifts.form.nightWindowEnd'), props: { placeholder: this.translate.instant('shifts.form.timePlaceholderOptional') } },
      ],
    };
  });

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as ShiftsTab);
    }
  }

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadShifts();
  }

  protected toggleShowInactiveShifts(): void {
    this.showInactiveShifts.update((value) => !value);
    this.loadShifts();
  }

  protected createShift(): void {
    if (this.shiftForm.invalid) {
      return;
    }

    const value = this.shiftForm.getRawValue();

    if (!value.facilityId) {
      return;
    }

    this.creatingShift.set(true);

    this.shiftService
      .createShift(
        {
          facilityId: value.facilityId,
          code: value.code,
          name: value.name,
          type: Number(value.type),
          startTime: normalizeTime(value.startTime),
          endTime: normalizeTime(value.endTime),
          crossesMidnight: value.crossesMidnight,
          breakMinutes: value.breakMinutes,
          gracePeriodMinutes: value.gracePeriodMinutes,
          minimumHours: value.minimumHours,
          maximumHours: value.maximumHours,
          nightWindowStart: value.nightWindowStart ? normalizeTime(value.nightWindowStart) : null,
          nightWindowEnd: value.nightWindowEnd ? normalizeTime(value.nightWindowEnd) : null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('shifts.toast.added'));
          this.creatingShift.set(false);
          this.shiftForm.reset({ type: '1', crossesMidnight: false, breakMinutes: 0, gracePeriodMinutes: 0, minimumHours: 8, maximumHours: 8 });
          this.loadShifts();
        },
        error: () => {
          this.toastService.error(this.translate.instant('shifts.toast.addFailed'));
          this.creatingShift.set(false);
        },
      });
  }

  protected toggleShiftActive(shift: Shift): void {
    const nextActive = !shift.isActive;

    this.shiftService.setShiftActive(shift.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'shifts.toast.activated' : 'shifts.toast.deactivated'));
        this.loadShifts();
      },
      error: () => this.toastService.error(this.translate.instant('shifts.toast.updateStatusFailed')),
    });
  }

  protected onEmployeeChange(employeeId: string | null | undefined): void {
    employeeId = employeeId ?? null;
    this.selectedEmployeeId.set(employeeId);
    this.assignShiftIdInput = null;
    this.assignEffectiveFromInput = '';

    if (employeeId) {
      this.loadAssignments(employeeId);
    } else {
      this.assignments.set([]);
    }
  }

  protected assignShift(): void {
    const employeeId = this.selectedEmployeeId();

    if (!employeeId || !this.assignShiftIdInput || !this.assignEffectiveFromInput) {
      return;
    }

    this.assigning.set(true);

    this.shiftService
      .assignEmployeeShift(
        { employeeId, shiftId: this.assignShiftIdInput, effectiveFrom: this.assignEffectiveFromInput },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('shifts.toast.assigned'));
          this.assigning.set(false);
          this.assignShiftIdInput = null;
          this.assignEffectiveFromInput = '';
          this.loadAssignments(employeeId);
        },
        error: () => {
          this.toastService.error(this.translate.instant('shifts.toast.assignFailed'));
          this.assigning.set(false);
        },
      });
  }

  protected loadShifts(): void {
    this.shiftService.listShifts(null, this.showInactiveShifts()).subscribe((shifts) => this.shifts.set([...shifts]));
  }

  private loadAssignments(employeeId: string): void {
    this.shiftService.listEmployeeShiftAssignments(employeeId).subscribe((assignments) => this.assignments.set([...assignments]));
  }
}

function normalizeTime(value: string): string {
  return value.length === 5 ? `${value}:00` : value;
}
