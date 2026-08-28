import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { EmployeeShiftAssignment, SHIFT_TYPES, Shift, WEEKDAYS } from './shift.models';
import { ShiftService } from './shift.service';

type ShiftsTab = 'templates' | 'assignments';

@Component({
  selector: 'his-hr-shifts-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    CheckboxModule,
    SelectModule,
    TableModule,
    TabsModule,
    TagModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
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

              <form [formGroup]="shiftForm" (ngSubmit)="createShift()" class="master-data-page__form">
                <label class="master-data-page__field" for="shift-facility">
                  {{ 'common.facility' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="shift-facility"
                    formControlName="facilityId"
                    [options]="facilities()"
                    optionLabel="name"
                    optionValue="id"
                    [placeholder]="'shifts.form.selectFacility' | translate"
                    fluid
                  />
                </label>
                <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" placeholder="e.g. DAY-8" />
                <gl-input [label]="'common.name' | translate" formControlName="name" [required]="true" placeholder="e.g. Day Shift" />
                <label class="master-data-page__field" for="shift-type">
                  {{ 'common.type' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="shift-type"
                    formControlName="type"
                    [options]="types()"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <div class="eval-page__row">
                  <gl-input [label]="'shifts.form.startTime' | translate" type="text" placeholder="HH:mm:ss" formControlName="startTime" [required]="true" />
                  <gl-input [label]="'shifts.form.endTime' | translate" type="text" placeholder="HH:mm:ss" formControlName="endTime" [required]="true" />
                </div>
                <label class="master-data-page__field" for="shift-crosses-midnight">
                  <p-checkbox inputId="shift-crosses-midnight" [binary]="true" formControlName="crossesMidnight" />
                  {{ 'shifts.form.crossesMidnight' | translate }}
                </label>
                <div class="eval-page__row">
                  <gl-input [label]="'shifts.form.breakMinutes' | translate" type="number" formControlName="breakMinutes" />
                  <gl-input [label]="'shifts.form.gracePeriodMinutes' | translate" type="number" formControlName="gracePeriodMinutes" />
                </div>
                <div class="eval-page__row">
                  <gl-input [label]="'shifts.form.minimumHours' | translate" type="number" formControlName="minimumHours" [required]="true" />
                  <gl-input [label]="'shifts.form.maximumHours' | translate" type="number" formControlName="maximumHours" [required]="true" />
                </div>
                <div class="eval-page__row">
                  <gl-input [label]="'shifts.form.nightWindowStart' | translate" type="text" [placeholder]="'shifts.form.timePlaceholderOptional' | translate" formControlName="nightWindowStart" />
                  <gl-input [label]="'shifts.form.nightWindowEnd' | translate" type="text" [placeholder]="'shifts.form.timePlaceholderOptional' | translate" formControlName="nightWindowEnd" />
                </div>
                <div class="eval-page__row">
                  <label class="master-data-page__field" for="shift-weekend-day1">
                    {{ 'shifts.form.weekendDay1' | translate }}
                    <p-select
                      inputId="shift-weekend-day1"
                      formControlName="weekendDay1"
                      [options]="weekdays()"
                      optionLabel="label"
                      optionValue="value"
                      [placeholder]="'shifts.form.noneOption' | translate"
                      [showClear]="true"
                      fluid
                    />
                  </label>
                  <label class="master-data-page__field" for="shift-weekend-day2">
                    {{ 'shifts.form.weekendDay2' | translate }}
                    <p-select
                      inputId="shift-weekend-day2"
                      formControlName="weekendDay2"
                      [options]="weekdays()"
                      optionLabel="label"
                      optionValue="value"
                      [placeholder]="'shifts.form.noneOption' | translate"
                      [showClear]="true"
                      fluid
                    />
                  </label>
                </div>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingShift()" [disabled]="shiftForm.invalid" (pressed)="createShift()">{{ 'shifts.form.addButton' | translate }}</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'shifts.list.title' | translate }}</h2>
                <label class="master-data-page__toggle" for="shifts-show-inactive">
                  <p-checkbox
                    inputId="shifts-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactiveShifts()"
                    (onChange)="toggleShowInactiveShifts()"
                  />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>

              <p-table [value]="shifts()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'common.facility' | translate }}</th>
                    <th>{{ 'shifts.list.columnHours' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-s>
                  <tr>
                    <td class="master-data-page__code">{{ s.code }}</td>
                    <td>{{ s.name }}</td>
                    <td>{{ s.facilityName }}</td>
                    <td>{{ s.startTime.substring(0, 5) }}–{{ s.endTime.substring(0, 5) }}</td>
                    <td><p-tag [severity]="s.isActive ? 'success' : 'secondary'" [value]="(s.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="toggleShiftActive(s)">
                        {{ (s.isActive ? 'common.deactivate' : 'common.activate') | translate }}
                      </gl-button>
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="6" class="master-data-page__empty">{{ 'shifts.list.empty' | translate }}</td></tr>
                </ng-template>
              </p-table>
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
              <h2 class="master-data-page__card-title">{{ 'shifts.assignments.historyTitle' | translate }}</h2>

              <p-table [value]="assignments()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'shifts.assignments.shift' | translate }}</th>
                    <th>{{ 'shifts.assignments.effectiveFrom' | translate }}</th>
                    <th>{{ 'shifts.assignments.effectiveTo' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-a>
                  <tr>
                    <td>{{ a.shiftCode }} — {{ a.shiftName }}</td>
                    <td>{{ a.effectiveFrom }}</td>
                    <td>{{ a.effectiveTo ?? ('shifts.assignments.ongoing' | translate) }}</td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="3" class="master-data-page__empty">{{ 'shifts.assignments.empty' | translate }}</td></tr>
                </ng-template>
              </p-table>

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
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly types = computed(() => {
    this.translate.currentLang();
    return SHIFT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`shifts.types.${t.translationKey}`) }));
  });
  protected readonly weekdays = computed(() => {
    this.translate.currentLang();
    return WEEKDAYS.map((d) => ({ value: d.value, label: this.translate.instant(`shifts.days.${d.translationKey}`) }));
  });
  protected readonly activeTab = signal<ShiftsTab>('templates');
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly shifts = signal<Shift[]>([]);
  protected readonly activeShiftOptions = computed(() =>
    this.shifts()
      .filter((s) => s.isActive)
      .map((s) => ({ label: `${s.code} — ${s.name}`, value: s.id })),
  );
  protected readonly assignments = signal<EmployeeShiftAssignment[]>([]);
  protected readonly selectedEmployeeId = signal<string | null>(null);
  protected readonly showInactiveShifts = signal(false);
  protected readonly creatingShift = signal(false);
  protected readonly assigning = signal(false);

  protected assignShiftIdInput: string | null = null;
  protected assignEffectiveFromInput = '';

  protected readonly shiftForm = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null, Validators.required],
    code: ['', Validators.required],
    name: ['', Validators.required],
    type: [1, Validators.required],
    startTime: ['', Validators.required],
    endTime: ['', Validators.required],
    crossesMidnight: [false],
    breakMinutes: [0],
    gracePeriodMinutes: [0],
    minimumHours: [8, Validators.required],
    maximumHours: [8, Validators.required],
    nightWindowStart: [null as string | null],
    nightWindowEnd: [null as string | null],
    weekendDay1: [null as number | null],
    weekendDay2: [null as number | null],
  });

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as ShiftsTab);
    }
  }

  constructor() {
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
          type: value.type,
          startTime: normalizeTime(value.startTime),
          endTime: normalizeTime(value.endTime),
          crossesMidnight: value.crossesMidnight,
          breakMinutes: value.breakMinutes,
          gracePeriodMinutes: value.gracePeriodMinutes,
          minimumHours: value.minimumHours,
          maximumHours: value.maximumHours,
          nightWindowStart: value.nightWindowStart ? normalizeTime(value.nightWindowStart) : null,
          nightWindowEnd: value.nightWindowEnd ? normalizeTime(value.nightWindowEnd) : null,
          weekendDay1: value.weekendDay1,
          weekendDay2: value.weekendDay2,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('shifts.toast.added'));
          this.creatingShift.set(false);
          this.shiftForm.reset({ type: 1, crossesMidnight: false, breakMinutes: 0, gracePeriodMinutes: 0, minimumHours: 8, maximumHours: 8 });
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

  private loadShifts(): void {
    this.shiftService.listShifts(null, this.showInactiveShifts()).subscribe((shifts) => this.shifts.set([...shifts]));
  }

  private loadAssignments(employeeId: string): void {
    this.shiftService.listEmployeeShiftAssignments(employeeId).subscribe((assignments) => this.assignments.set([...assignments]));
  }
}

function normalizeTime(value: string): string {
  return value.length === 5 ? `${value}:00` : value;
}
