import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableComponent, statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { AttendancePeriod } from './attendance-period.models';
import { AttendancePeriodService } from './attendance-period.service';

/** Maps the raw `AttendancePeriod.status` value (matches GreenLand.Domain.Entities.Hr.AttendancePeriodStatus.ToString()) to `attendancePeriods.statuses.*`. */
const PERIOD_STATUS_TRANSLATION_KEYS: Record<string, string> = {
  Open: 'open',
  Review: 'review',
  Closed: 'closed',
  Exported: 'exported',
};

@Component({
  selector: 'his-hr-attendance-periods-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, DynamicFormComponent, FormsModule, DataTableComponent, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'attendancePeriods.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'attendancePeriods.newTitle' | translate }}</h2>

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'attendancePeriods.createButton' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="periods()"
              [columns]="columns()"
              [lazy]="false"
              [clickableRows]="true"
              [rowKey]="'id'"
              [title]="'attendancePeriods.listTitle' | translate"
              (rowClick)="open($event)"
            />
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class AttendancePeriodsPage {
  private readonly periodService = inject(AttendancePeriodService);
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);

  protected readonly badgeTone = statusBadgeTone;
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityFieldOptions = computed<readonly FieldOption[]>(() => this.facilities().map((f) => ({ id: f.id, label: f.name })));
  protected readonly periods = signal<AttendancePeriod[]>([]);
  protected readonly creating = signal(false);

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'facilityId', fieldType: 'select', required: true },
    { key: 'periodStart', fieldType: 'date', required: true },
    { key: 'periodEnd', fieldType: 'date', required: true },
  ];

  protected readonly form = buildFormGroup({ id: 'attendance-period', fields: AttendancePeriodsPage.FIELDS });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'attendance-period',
      fields: [
        { ...AttendancePeriodsPage.FIELDS[0], label: this.translate.instant('common.facility'), props: { options: this.facilityFieldOptions(), placeholder: this.translate.instant('attendancePeriods.selectFacilityPlaceholder') } },
        { ...AttendancePeriodsPage.FIELDS[1], label: this.translate.instant('attendancePeriods.periodStart') },
        { ...AttendancePeriodsPage.FIELDS[2], label: this.translate.instant('attendancePeriods.periodEnd') },
      ],
    };
  });

  protected readonly columns = computed<DataTableColumn<AttendancePeriod>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'facility', header: this.translate.instant('common.facility'), alwaysVisible: true, cell: (row) => row.facilityName },
      { key: 'start', header: this.translate.instant('attendancePeriods.columns.start'), cell: (row) => row.periodStart },
      { key: 'end', header: this.translate.instant('attendancePeriods.columns.end'), cell: (row) => row.periodEnd },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.statusLabel(row.status), tone: (row) => statusBadgeTone(row.status) },
    ];
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.loadPeriods();
  }

  protected statusLabel(status: string): string {
    const key = PERIOD_STATUS_TRANSLATION_KEYS[status] ?? status;
    return this.translate.instant(`attendancePeriods.statuses.${key}`);
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.facilityId) {
      return;
    }

    this.creating.set(true);

    this.periodService.create(value.facilityId, value.periodStart, value.periodEnd, crypto.randomUUID()).subscribe({
      next: (result) => {
        this.toastService.success(this.translate.instant('attendancePeriods.toast.created'));
        this.creating.set(false);
        this.router.navigate(['/attendance-periods', result.id]);
      },
      error: () => {
        this.toastService.error(this.translate.instant('attendancePeriods.toast.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected open(period: AttendancePeriod): void {
    this.router.navigate(['/attendance-periods', period.id]);
  }

  private loadPeriods(): void {
    this.periodService.list(null, null).subscribe((periods) => this.periods.set([...periods]));
  }
}
