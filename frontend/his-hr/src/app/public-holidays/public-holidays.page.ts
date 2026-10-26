import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  InputComponent, ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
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
    DynamicFormComponent,
    FormsModule,
    CheckboxModule,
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

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'publicHolidays.addButton' | translate }}</gl-button>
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

  protected readonly facilityOptions = computed<readonly FieldOption[]>(() => this.facilities().map((f) => ({ id: f.id, label: f.name })));
  protected readonly holidayTypeOptions = computed<readonly FieldOption[]>(() => this.holidayTypes().map((t) => ({ id: String(t.value), label: t.label })));

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'facilityId', fieldType: 'select' },
    { key: 'holidayDate', fieldType: 'date', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'type', fieldType: 'select', required: true },
  ];

  protected readonly form = buildFormGroup({ id: 'public-holiday', fields: PublicHolidaysPage.FIELDS }, { type: '1' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'public-holiday',
      fields: [
        { ...PublicHolidaysPage.FIELDS[0], label: this.translate.instant('common.facility'), props: { options: this.facilityOptions(), showClear: true, placeholder: this.translate.instant('publicHolidays.allFacilitiesGlobalPlaceholder') } },
        { ...PublicHolidaysPage.FIELDS[1], label: this.translate.instant('publicHolidays.holidayDate') },
        { ...PublicHolidaysPage.FIELDS[2], label: this.translate.instant('common.name'), props: { placeholder: 'e.g. Independence Day' } },
        { ...PublicHolidaysPage.FIELDS[3], label: this.translate.instant('common.type'), props: { options: this.holidayTypeOptions() } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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
      .create({ facilityId: value.facilityId, holidayDate: value.holidayDate, name: value.name, type: Number(value.type) }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('publicHolidays.toast.created'));
          this.form.reset({ facilityId: null, type: '1' });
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
