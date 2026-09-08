import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, TableModule, HrNavComponent, TranslatePipe],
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

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="attendance-period-facility">
                {{ 'common.facility' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="attendance-period-facility"
                  formControlName="facilityId"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'attendancePeriods.selectFacilityPlaceholder' | translate"
                  fluid
                />
              </label>
              <gl-input [label]="'attendancePeriods.periodStart' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="periodStart" [required]="true" />
              <gl-input [label]="'attendancePeriods.periodEnd' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="periodEnd" [required]="true" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'attendancePeriods.createButton' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'attendancePeriods.listTitle' | translate }}</h2>

            <p-table [value]="periods()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.facility' | translate }}</th>
                  <th>{{ 'attendancePeriods.columns.start' | translate }}</th>
                  <th>{{ 'attendancePeriods.columns.end' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-p>
                <tr (click)="open(p)" class="master-data-page__row">
                  <td>{{ p.facilityName }}</td>
                  <td>{{ p.periodStart }}</td>
                  <td>{{ p.periodEnd }}</td>
                  <td><span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(p.status)">{{ statusLabel(p.status) }}</span></td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="4" class="master-data-page__empty">{{ 'attendancePeriods.empty' | translate }}</td></tr>
              </ng-template>
            </p-table>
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
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);

  protected readonly badgeTone = statusBadgeTone;
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly periods = signal<AttendancePeriod[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null, Validators.required],
    periodStart: ['', Validators.required],
    periodEnd: ['', Validators.required],
  });

  constructor() {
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
