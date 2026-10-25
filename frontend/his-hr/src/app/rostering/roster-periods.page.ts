import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, InputComponent,
  statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { RosterPeriod } from './roster.models';
import { RosterPeriodService } from './roster.service';

/** Maps the raw `RosterPeriod.status` value (matches GreenLand.Domain.Entities.Hr.RosterPeriodStatus.ToString()) to `rostering.periodStatuses.*`. */
const PERIOD_STATUS_TRANSLATION_KEYS: Record<string, string> = {
  Draft: 'draft',
  Review: 'review',
  Approval: 'approval',
  Published: 'published',
  Modified: 'modified',
  Locked: 'locked',
  Closed: 'closed',
};

@Component({
  selector: 'his-hr-roster-periods-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule,
    DataTableCellDirective, DataTableComponent, HrNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'rostering.periods.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'rostering.periods.newTitle' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="period-facility">
                {{ 'common.facility' | translate }}
                <p-select
                  inputId="period-facility"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  [ngModel]="selectedFacilityId()"
                  (ngModelChange)="onFacilityChange($event)"
                  [ngModelOptions]="{ standalone: true }"
                  [placeholder]="'rostering.periods.selectFacilityPlaceholder' | translate"
                  [showClear]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="period-org-unit">
                {{ 'rostering.periods.orgUnit' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="period-org-unit"
                  formControlName="orgUnitId"
                  [options]="orgUnits()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'rostering.periods.selectOrgUnitPlaceholder' | translate"
                  fluid
                />
              </label>
              <gl-input [label]="'rostering.periods.periodStart' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="periodStart" [required]="true" />
              <gl-input [label]="'rostering.periods.periodEnd' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="periodEnd" [required]="true" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'rostering.periods.createButton' | translate }}</gl-button>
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
              [title]="'rostering.periods.listTitle' | translate"
              (rowClick)="open($event)"
            >
              <ng-template glCell="status" let-p>
                <span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(p.status)">{{ statusLabel(p.status) }}</span>
              </ng-template>
            </gl-data-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class RosterPeriodsPage {
  private readonly periodService = inject(RosterPeriodService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly selectedFacilityId = signal<string | null>(null);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly columns = computed<DataTableColumn<RosterPeriod>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'orgUnit', header: this.translate.instant('rostering.periods.orgUnit'), alwaysVisible: true, cell: (row) => row.orgUnitName },
      { key: 'start', header: this.translate.instant('rostering.periods.columns.start'), cell: (row) => row.periodStart },
      { key: 'end', header: this.translate.instant('rostering.periods.columns.end'), cell: (row) => row.periodEnd },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly periods = signal<RosterPeriod[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    orgUnitId: [null as string | null, Validators.required],
    periodStart: ['', Validators.required],
    periodEnd: ['', Validators.required],
  });

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.loadPeriods();
  }

  protected statusLabel(status: string): string {
    const key = PERIOD_STATUS_TRANSLATION_KEYS[status] ?? status;
    return this.translate.instant(`rostering.periodStatuses.${key}`);
  }

  protected onFacilityChange(facilityId: string | null | undefined): void {
    facilityId = facilityId ?? null;
    this.selectedFacilityId.set(facilityId);
    this.form.controls.orgUnitId.setValue(null);

    if (facilityId) {
      this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
    } else {
      this.orgUnits.set([]);
    }
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.orgUnitId) {
      return;
    }

    this.creating.set(true);

    this.periodService.create(value.orgUnitId, value.periodStart, value.periodEnd, crypto.randomUUID()).subscribe({
      next: (result) => {
        this.toastService.success(this.translate.instant('rostering.periods.toast.created'));
        this.creating.set(false);
        this.router.navigate(['/roster-periods', result.id]);
      },
      error: () => {
        this.toastService.error(this.translate.instant('rostering.periods.toast.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected open(period: RosterPeriod): void {
    this.router.navigate(['/roster-periods', period.id]);
  }

  private loadPeriods(): void {
    this.periodService.list(null, null).subscribe((periods) => this.periods.set([...periods]));
  }
}
