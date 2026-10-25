import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  InputComponent, ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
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
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    TagModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'publicHolidays.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'publicHolidays.newTitle' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="holiday-facility">
                {{ 'common.facility' | translate }}
                <p-select
                  inputId="holiday-facility"
                  formControlName="facilityId"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'publicHolidays.allFacilitiesGlobalPlaceholder' | translate"
                  [showClear]="true"
                  fluid
                />
              </label>

              <gl-input [label]="'publicHolidays.holidayDate' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="holidayDate" [required]="true" />
              <gl-input [label]="'common.name' | translate" formControlName="name" [required]="true" placeholder="e.g. Independence Day" />

              <label class="master-data-page__field" for="holiday-type">
                {{ 'common.type' | translate }} <span class="master-data-page__required" aria-hidden="true">*</span>
                <p-select
                  inputId="holiday-type"
                  formControlName="type"
                  [options]="holidayTypes()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'publicHolidays.addButton' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="holidays()"
              [columns]="columns()"
              [lazy]="false"
              [rowKey]="'id'"
              [title]="'publicHolidays.listTitle' | translate"
              [showFiltersButton]="true"
              [activeFilterSummary]="filterSummary()"
              (clearFilters)="clearFilters()"
              [rowActions]="rowActions()"
            >
              <ng-template glFilters>
                <label class="master-data-page__toggle" for="holidays-show-inactive">
                  <p-checkbox
                    inputId="holidays-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactive()"
                    (onChange)="toggleShowInactive()"
                  />
                  {{ 'common.showInactive' | translate }}
                </label>
                <div class="master-data-page__filter-row">
                  <gl-input
                    [label]="'publicHolidays.from' | translate"
                    type="date"
                    placeholder="YYYY-MM-DD"
                    [ngModel]="dateFrom()"
                    (ngModelChange)="dateFrom.set($event)"
                    [ngModelOptions]="{ standalone: true }"
                  />
                  <gl-input
                    [label]="'publicHolidays.to' | translate"
                    type="date"
                    placeholder="YYYY-MM-DD"
                    [ngModel]="dateTo()"
                    (ngModelChange)="dateTo.set($event)"
                    [ngModelOptions]="{ standalone: true }"
                  />
                  <gl-button variant="secondary" (pressed)="applyFilter()">{{ 'publicHolidays.applyFilter' | translate }}</gl-button>
                </div>
              </ng-template>
              <ng-template glCell="facility" let-holiday>
                {{ holiday.facilityName ?? ('publicHolidays.allFacilities' | translate) }}
              </ng-template>
              <ng-template glCell="status" let-holiday>
                <p-tag [severity]="holiday.isActive ? 'success' : 'secondary'" [value]="(holiday.isActive ? 'common.active' : 'common.inactive') | translate" />
              </ng-template>
            </gl-data-table>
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
  private readonly translate = inject(TranslateService);

  protected readonly holidayTypes = computed(() => {
    this.translate.currentLang();
    return HOLIDAY_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`publicHolidays.types.${t.translationKey}`) }));
  });

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly holidays = signal<PublicHoliday[]>([]);
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);
  protected readonly dateFrom = signal('');
  protected readonly dateTo = signal('');

  protected readonly columns = computed<DataTableColumn<PublicHoliday>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'date', header: this.translate.instant('publicHolidays.columnDate'), alwaysVisible: true, cell: (row) => row.holidayDate },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'facility', header: this.translate.instant('common.facility'), exportable: false },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.holidayTypeLabel(row.type) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly filterSummary = computed(() => {
    this.translate.currentLang();
    const summary: string[] = [];
    if (this.showInactive()) summary.push(this.translate.instant('common.showInactive'));
    if (this.dateFrom() || this.dateTo()) summary.push(`${this.dateFrom() || '…'} → ${this.dateTo() || '…'}`);
    return summary;
  });

  protected readonly rowActions = computed<DataTableRowAction<PublicHoliday>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-ban', label: this.translate.instant('common.deactivate'), visible: (row) => row.isActive, onClick: (row) => this.toggleActive(row) },
      { icon: 'pi pi-check', label: this.translate.instant('common.activate'), visible: (row) => !row.isActive, onClick: (row) => this.toggleActive(row) },
    ];
  });

  protected clearFilters(): void {
    this.showInactive.set(false);
    this.dateFrom.set('');
    this.dateTo.set('');
    this.loadHolidays();
  }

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

  protected holidayTypeLabel(name: string): string {
    const match = HOLIDAY_TYPES.find((t) => t.name === name);
    return match ? this.translate.instant(`publicHolidays.types.${match.translationKey}`) : name;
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
          this.toastService.success(this.translate.instant('publicHolidays.toast.created'));
          this.form.reset({ facilityId: null, type: 1 });
          this.creating.set(false);
          this.loadHolidays();
        },
        error: () => {
          this.toastService.error(this.translate.instant('publicHolidays.toast.createFailed'));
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
        this.toastService.success(this.translate.instant(nextActive ? 'publicHolidays.toast.activated' : 'publicHolidays.toast.deactivated'));
        this.loadHolidays();
      },
      error: () => this.toastService.error(this.translate.instant('publicHolidays.toast.updateStatusFailed')),
    });
  }

  private loadHolidays(): void {
    this.publicHolidayService
      .list(null, this.dateFrom() || null, this.dateTo() || null, this.showInactive())
      .subscribe((holidays) => this.holidays.set(holidays));
  }
}
