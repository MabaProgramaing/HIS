import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { RosterPeriod } from './roster.models';
import { RosterPeriodService } from './roster.service';

@Component({
  selector: 'his-hr-roster-periods-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Roster Periods</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Roster Period</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="period-facility">
                Facility
                <p-select
                  inputId="period-facility"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  [ngModel]="selectedFacilityId()"
                  (ngModelChange)="onFacilityChange($event)"
                  [ngModelOptions]="{ standalone: true }"
                  placeholder="Select facility..."
                  [showClear]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="period-org-unit">
                Org Unit <span aria-hidden="true">*</span>
                <p-select
                  inputId="period-org-unit"
                  formControlName="orgUnitId"
                  [options]="orgUnits()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="Select org unit..."
                  fluid
                />
              </label>
              <gl-input label="Period Start" type="date" placeholder="YYYY-MM-DD" formControlName="periodStart" [required]="true" />
              <gl-input label="Period End" type="date" placeholder="YYYY-MM-DD" formControlName="periodEnd" [required]="true" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Create Period</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Periods</h2>

            <p-table [value]="periods()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Org Unit</th>
                  <th>Start</th>
                  <th>End</th>
                  <th>Status</th>
                </tr>
              </ng-template>
              <ng-template #body let-p>
                <tr (click)="open(p)" class="master-data-page__row">
                  <td>{{ p.orgUnitName }}</td>
                  <td>{{ p.periodStart }}</td>
                  <td>{{ p.periodEnd }}</td>
                  <td>{{ p.status }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="4" class="master-data-page__empty">No roster periods yet.</td></tr>
              </ng-template>
            </p-table>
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

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly selectedFacilityId = signal<string | null>(null);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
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
        this.toastService.success('Roster period created.');
        this.creating.set(false);
        this.router.navigate(['/roster-periods', result.id]);
      },
      error: () => {
        this.toastService.error('Failed to create roster period.');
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
