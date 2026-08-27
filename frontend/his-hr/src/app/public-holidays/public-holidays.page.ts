import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { HOLIDAY_TYPES, PublicHoliday } from './public-holiday.models';
import { PublicHolidayService } from './public-holiday.service';

@Component({
  selector: 'his-hr-public-holidays-page',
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
    TagModule,
    HrNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Public Holidays</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Public Holiday</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="holiday-facility">
                Facility
                <p-select
                  inputId="holiday-facility"
                  formControlName="facilityId"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="— All facilities (global) —"
                  [showClear]="true"
                  fluid
                />
              </label>

              <gl-input label="Holiday Date" type="date" placeholder="YYYY-MM-DD" formControlName="holidayDate" [required]="true" />
              <gl-input label="Name" formControlName="name" [required]="true" placeholder="e.g. Independence Day" />

              <label class="master-data-page__field" for="holiday-type">
                Type <span class="master-data-page__required" aria-hidden="true">*</span>
                <p-select
                  inputId="holiday-type"
                  formControlName="type"
                  [options]="holidayTypes"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Add Holiday</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">Public Holidays</h2>
              <label class="master-data-page__toggle" for="holidays-show-inactive">
                <p-checkbox
                  inputId="holidays-show-inactive"
                  [binary]="true"
                  [ngModel]="showInactive()"
                  (onChange)="toggleShowInactive()"
                />
                Show inactive
              </label>
            </div>

            <div class="master-data-page__filter-row">
              <gl-input
                label="From"
                type="date"
                placeholder="YYYY-MM-DD"
                [ngModel]="dateFrom()"
                (ngModelChange)="dateFrom.set($event)"
                [ngModelOptions]="{ standalone: true }"
              />
              <gl-input
                label="To"
                type="date"
                placeholder="YYYY-MM-DD"
                [ngModel]="dateTo()"
                (ngModelChange)="dateTo.set($event)"
                [ngModelOptions]="{ standalone: true }"
              />
              <gl-button variant="secondary" (pressed)="applyFilter()">Apply filter</gl-button>
            </div>

            <p-table [value]="holidays()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Date</th>
                  <th>Name</th>
                  <th>Facility</th>
                  <th>Type</th>
                  <th>Status</th>
                  <th class="master-data-page__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-holiday>
                <tr>
                  <td class="master-data-page__code">{{ holiday.holidayDate }}</td>
                  <td>{{ holiday.name }}</td>
                  <td>{{ holiday.facilityName ?? 'All facilities' }}</td>
                  <td>{{ holiday.type }}</td>
                  <td><p-tag [severity]="holiday.isActive ? 'success' : 'secondary'" [value]="holiday.isActive ? 'Active' : 'Inactive'" /></td>
                  <td class="master-data-page__actions-col">
                    <gl-button variant="ghost" (pressed)="toggleActive(holiday)">
                      {{ holiday.isActive ? 'Deactivate' : 'Activate' }}
                    </gl-button>
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="6" class="master-data-page__empty">No public holidays found.</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './public-holidays.page.scss',
})
export class PublicHolidaysPage {
  private readonly publicHolidayService = inject(PublicHolidayService);
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly holidayTypes = [...HOLIDAY_TYPES];
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly holidays = signal<PublicHoliday[]>([]);
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);
  protected readonly dateFrom = signal('');
  protected readonly dateTo = signal('');

  protected readonly form = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null],
    holidayDate: ['', Validators.required],
    name: ['', Validators.required],
    type: [1, Validators.required],
  });

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.loadHolidays();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.publicHolidayService
      .create({ facilityId: value.facilityId, holidayDate: value.holidayDate, name: value.name, type: value.type }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success('Public holiday created.');
          this.form.reset({ facilityId: null, type: 1 });
          this.creating.set(false);
          this.loadHolidays();
        },
        error: () => {
          this.toastService.error('Failed to create public holiday.');
          this.creating.set(false);
        },
      });
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
    this.loadHolidays();
  }

  protected applyFilter(): void {
    this.loadHolidays();
  }

  protected toggleActive(holiday: PublicHoliday): void {
    const nextActive = !holiday.isActive;

    this.publicHolidayService.setActive(holiday.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Public holiday activated.' : 'Public holiday deactivated.');
        this.loadHolidays();
      },
      error: () => this.toastService.error('Failed to update public holiday status.'),
    });
  }

  private loadHolidays(): void {
    this.publicHolidayService
      .list(null, this.dateFrom() || null, this.dateTo() || null, this.showInactive())
      .subscribe((holidays) => this.holidays.set(holidays));
  }
}
