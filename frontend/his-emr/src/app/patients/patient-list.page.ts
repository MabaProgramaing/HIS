import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { TableModule } from 'primeng/table';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, PermissionService, ToastService, localDateKey } from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { SectionCardComponent } from '../shared/section-card.component';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { BIOLOGICAL_SEX_OPTIONS, calculateAge, PatientSearchResult } from './patient.models';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../clinical-reference/clinical-reference.service';
import { PatientService } from './patient.service';
import { EmrWhenPipe } from '../shared/local-time';

/**
 * Screen 02 -- patient search. One box searches every identifier the searcher might be holding
 * (MRN, national ID, passport, phone, either name spelling, or a date of birth), and each hit
 * carries enough operational context -- inpatient location, last encounter, status flags -- to
 * pick the right patient without opening a chart first (spec §13).
 *
 * Results that look like the same person are flagged before selection rather than after, because
 * opening the wrong duplicate is how documentation ends up on the wrong chart (spec §85).
 */
@Component({
  selector: 'his-emr-patient-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, 
    TranslatePipe,
    ClinicalLookupComponent,
    AppShellLayoutComponent,
    ButtonComponent,
    PageHeaderComponent,
    FormsModule,
    RouterLink,
    EmrNavComponent,
    TableModule,
    SelectModule,
    InputTextModule,
    SectionCardComponent,
    EmptyStateComponent,
  ],
  styleUrl: './patient-list.page.scss',
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="plist">
        <gl-page-header icon="pi-users" [title]="'emr.nav.patients' | translate" [subtitle]="'emr.s.patientsSubtitle' | translate">
          <div gl-page-header-actions class="plist__header-actions">
            @if (canCreatePatient()) {
              <gl-button variant="secondary" routerLink="/patients/new">{{ 'emr.s.registerPatient' | translate }}</gl-button>
            }
            @if (canWriteEncounters()) {
              <gl-button routerLink="/new-visit">{{ 'emr.nav.newVisit' | translate }}</gl-button>
            }
          </div>
        </gl-page-header>

        <section class="plist__search pf-card">
          <form class="plist__query" role="search" (ngSubmit)="searchNow()">
            <label class="plist__search-box">
              <i class="pi pi-search" aria-hidden="true"></i>
              <span class="plist__sr">{{ 'emr.s.search' | translate }}</span>
              <input
                pInputText
                type="search"
                name="patient-search"
                autocomplete="off"
                [placeholder]="'emr.s.mrnNationalIdPassportPhoneNameOrDateOfBirthY' | translate"
                [ngModel]="search()"
                (ngModelChange)="onSearchChange($event)"
              />
            </label>
            <button type="submit" class="plist__search-button">{{ 'emr.s.search' | translate }}</button>
          </form>

          <div class="plist__filters" role="group" [attr.aria-label]="'emr.s.filters' | translate">
            <span class="plist__filters-title">
              <i class="pi pi-filter" aria-hidden="true"></i>{{ 'emr.s.filters' | translate }}
              @if (activeFilterCount() > 0) {
                <span class="plist__filter-count">{{ activeFilterCount() }}</span>
              }
            </span>

            <his-emr-clinical-lookup
              class="plist__filter"
              [source]="diagnosisSource"
              [label]="'emr.s.hasCondition' | translate"
              [placeholder]="'emr.s.typeToSearch' | translate"
              [item]="diagnosis()"
              (itemChange)="onDiagnosisChange($event)"
            />

            <his-emr-clinical-lookup
              class="plist__filter"
              [source]="departmentSource"
              [label]="'emr.s.seenByDepartment' | translate"
              [placeholder]="'emr.s.typeToSearch' | translate"
              [item]="department()"
              (itemChange)="onDepartmentChange($event)"
            />

            <label class="plist__filter plist__field" for="patient-filter-visit-type">
              <span>{{ 'emr.s.visitType' | translate }}</span>
              <p-select
                inputId="patient-filter-visit-type"
                [options]="encounterTypeOptions()"
                optionLabel="label"
                optionValue="value"
                [ngModel]="encounterType()"
                (ngModelChange)="onEncounterTypeChange($event)"
                [placeholder]="'emr.s.anyVisitType' | translate"
                [showClear]="true"
                appendTo="body"
                fluid
              />
            </label>

            <label class="plist__filter plist__field" for="patient-filter-since">
              <span>{{ 'emr.s.seenSince' | translate }}</span>
              <input
                pInputText
                id="patient-filter-since"
                type="date"
                [max]="today"
                [value]="seenSince() ?? ''"
                (change)="onSeenSinceChange($event)"
              />
            </label>

            <button
              type="button"
              class="plist__toggle"
              [class.plist__toggle--on]="admittedOnly()"
              [attr.aria-pressed]="admittedOnly()"
              (click)="toggleAdmittedOnly()"
            >
              <i class="pi" [class.pi-check-circle]="admittedOnly()" [class.pi-circle]="!admittedOnly()" aria-hidden="true"></i>
              {{ 'emr.s.currentlyAdmitted' | translate }}
            </button>

            @if (activeFilterCount() > 0) {
              <button type="button" class="plist__clear" (click)="clearFilters()">
                <i class="pi pi-times" aria-hidden="true"></i>{{ 'emr.s.clearFilters' | translate }}
              </button>
            }
          </div>

          <p class="plist__hint">
            <i class="pi pi-info-circle" aria-hidden="true"></i>{{ 'emr.s.searchEnterHint' | translate }}
            @if (diagnosis()) {
              · {{ 'emr.s.clinicalFiltersHint' | translate }}
            }
          </p>
        </section>

        @if (duplicateCount() > 0) {
          <p class="plist__duplicate-warning" role="status">
            <i class="pi pi-exclamation-triangle" aria-hidden="true"></i>
            {{ 'emr.s.duplicateResultsWarning' | translate: { count: duplicateCount() } }}
          </p>
        }

        <his-emr-section icon="pi-users" [heading]="'emr.s.results' | translate" [count]="loading() ? null : patients().length" [flush]="true">
          @if (loading() && patients().length === 0) {
            <p class="plist__loading">{{ 'emr.s.searching' | translate }}</p>
          } @else if (patients().length === 0) {
            <div class="plist__empty">
              <his-emr-empty
                [message]="search() ? ('emr.s.noPatientMatches' | translate: { query: search() }) : ('emr.s.noPatientsYet' | translate)"
                [hint]="'emr.s.searchByMrnNationalIdPassportNumberPhoneNumb' | translate"
                [actionLabel]="search() && canCreatePatient() ? ('emr.s.registerANewPatient' | translate) : null"
                (action)="registerPatient()"
              />
            </div>
          } @else {
            <p-table [value]="patients()" styleClass="plist__table" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.patient' | translate }}</th>
                  <th>{{ 'emr.s.ageSex' | translate }}</th>
                  <th>{{ 'emr.s.phone' | translate }}</th>
                  <th>{{ 'emr.s.status' | translate }}</th>
                  <th>{{ 'emr.s.location' | translate }}</th>
                  <th>{{ 'emr.s.lastEncounter' | translate }}</th>
                  <th class="plist__actions-col"><span class="plist__sr">{{ 'emr.s.actions' | translate }}</span></th>
                </tr>
              </ng-template>
              <ng-template #body let-patient>
                <tr
                  tabindex="0"
                  class="plist__row"
                  [class.plist__row--inactive]="!patient.isActive || patient.isDeceased"
                  [class.plist__row--warning]="isDuplicate(patient)"
                  (click)="openChart(patient)"
                  (keydown.enter)="openChart(patient)"
                >
                  <td>
                    <div class="plist__person">
                      <span class="plist__avatar" aria-hidden="true">{{ initials(patient) }}</span>
                      <span class="plist__who">
                        <span class="plist__name">{{ displayName(patient) }}</span>
                        @if (patient.arabicName) {
                          <span class="plist__name-ar" dir="auto">{{ patient.arabicName }}</span>
                        }
                        <span class="plist__mrn">{{ 'emr.s.mrn' | translate }} {{ patient.mrn }}</span>
                        @if (isDuplicate(patient)) {
                          <span class="plist__duplicate-flag">{{ 'emr.s.possibleDuplicate' | translate }}</span>
                        }
                      </span>
                    </div>
                  </td>
                  <td class="plist__nowrap">
                    <span class="plist__strong">{{ calculateAge(patient.dateOfBirth) }} {{ 'emr.s.yearsShort' | translate }}</span>
                    · {{ sexLabel(patient.biologicalSex) | translate }}
                    <span class="plist__sub" dir="ltr">{{ patient.dateOfBirth }}</span>
                  </td>
                  <td class="plist__nowrap"><span dir="ltr">{{ patient.phoneNumber || '—' }}</span></td>
                  <td>
                    <div class="plist__chips">
                      @if (patient.isDeceased) {
                        <span class="plist__chip plist__chip--danger">{{ 'emr.s.deceased' | translate }}</span>
                      } @else if (!patient.isActive) {
                        <span class="plist__chip plist__chip--muted">{{ 'emr.s.inactive' | translate }}</span>
                      } @else {
                        <span class="plist__chip plist__chip--ok">{{ 'emr.s.active' | translate }}</span>
                      }
                      @if (patient.confidentialityLevel !== 'Normal') {
                        <span class="plist__chip plist__chip--muted">
                          <i class="pi pi-lock" aria-hidden="true"></i>{{ 'emr.s.confidentiality' + patient.confidentialityLevel | translate }}
                        </span>
                      }
                      @if (patient.isVip) {
                        <span class="plist__chip plist__chip--warning"><i class="pi pi-star-fill" aria-hidden="true"></i>{{ 'emr.s.vip' | translate }}</span>
                      }
                    </div>
                  </td>
                  <td>
                    @if (patient.hasActiveAdmission) {
                      <span class="plist__admitted">
                        <i class="pi pi-building" aria-hidden="true"></i>{{ patient.currentWardName }}
                      </span>
                      <span class="plist__sub">{{ 'emr.s.bed' | translate }} {{ patient.currentBedCode }}</span>
                    } @else {
                      <span class="plist__muted">{{ 'emr.s.outpatient' | translate }}</span>
                    }
                  </td>
                  <td class="plist__nowrap">
                    @if (patient.lastEncounterAt) {
                      <span dir="ltr">{{ patient.lastEncounterAt | emrWhen: 'date' }}</span>
                      <span class="plist__sub">{{ encounterTypeKey(patient.lastEncounterType) | translate }}</span>
                    } @else {
                      <span class="plist__muted">{{ 'emr.s.neverSeen' | translate }}</span>
                    }
                  </td>
                  <td class="plist__actions-col" (click)="$event.stopPropagation()" (keydown.enter)="$event.stopPropagation()">
                    <div class="plist__actions">
                      <button type="button" class="plist__open" (click)="openChart(patient)">
                        {{ 'emr.s.openChart' | translate }}
                      </button>
                      @if (canWriteEncounters()) {
                        <button
                          type="button"
                          class="plist__icon-btn"
                          [attr.aria-label]="'emr.s.encounter' | translate"
                          [attr.title]="'emr.s.encounter' | translate"
                          (click)="openChartTab(patient, 'encounters')"
                        >
                          <i class="pi pi-calendar-plus" aria-hidden="true"></i>
                        </button>
                      }
                      @if (canAdmit()) {
                        <button
                          type="button"
                          class="plist__icon-btn"
                          [attr.aria-label]="'emr.s.admission' | translate"
                          [attr.title]="'emr.s.admission' | translate"
                          (click)="openChartTab(patient, 'admissions')"
                        >
                          <i class="pi pi-building" aria-hidden="true"></i>
                        </button>
                      }
                    </div>
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>

        @if (hasMore()) {
          <gl-button class="plist__more" variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadMoreResults' | translate }}</gl-button>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class PatientListPage {
  private readonly patientService = inject(PatientService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly patients = signal<PatientSearchResult[]>([]);
  protected readonly search = signal('');
  protected readonly diagnosis = signal<ClinicalLookupItem | null>(null);
  protected readonly department = signal<ClinicalLookupItem | null>(null);
  protected readonly encounterType = signal<string | null>(null);
  protected readonly seenSince = signal<string | null>(null);
  protected readonly admittedOnly = signal(false);

  protected readonly diagnosisSource: ClinicalLookupSource = { kind: 'diagnoses' };
  protected readonly departmentSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'department' };
  protected readonly encounterTypes = [
    'Outpatient',
    'Emergency',
    'Inpatient',
    'Observation',
    'DaySurgery',
    'Telemedicine',
    'HomeCare',
    'Other',
  ];

  protected readonly encounterTypeOptions = computed(() => {
    this.translate.currentLang();
    return this.encounterTypes.map((type) => ({ value: type, label: this.translate.instant(this.encounterTypeKey(type)) }));
  });

  /** Upper bound for the "seen since" picker. */
  protected readonly today = localDateKey();

  protected readonly activeFilterCount = computed(
    () =>
      (this.diagnosis() ? 1 : 0) +
      (this.department() ? 1 : 0) +
      (this.encounterType() ? 1 : 0) +
      (this.seenSince() ? 1 : 0) +
      (this.admittedOnly() ? 1 : 0),
  );

  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);

  protected readonly calculateAge = calculateAge;

  protected readonly canCreatePatient = computed(() => this.permissionService.hasPermission('emr:patients:write'));
  protected readonly canWriteEncounters = computed(() => this.permissionService.hasPermission('emr:encounters:write'));
  protected readonly canAdmit = computed(() => this.permissionService.hasPermission('emr:adt:write'));

  /** Identity keys that appear more than once in the current result page. */
  private readonly duplicateKeys = computed(() => {
    const counts = new Map<string, number>();

    for (const patient of this.patients()) {
      const key = this.identityKey(patient);
      counts.set(key, (counts.get(key) ?? 0) + 1);
    }

    return new Set([...counts.entries()].filter(([, count]) => count > 1).map(([key]) => key));
  });

  protected readonly duplicateCount = computed(() => this.patients().filter((patient) => this.isDuplicate(patient)).length);

  private nextCursor: string | null = null;
  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.load(true);
  }

  /** The two letters in the row's avatar, as on the Figma selected-patient card. */
  protected initials(patient: PatientSearchResult): string {
    return `${patient.firstName.charAt(0)}${patient.lastName.charAt(0)}`.toUpperCase();
  }

  protected displayName(patient: PatientSearchResult): string {
    return [patient.firstName, patient.middleName, patient.lastName].filter(Boolean).join(' ');
  }

  protected sexLabel(sex: string): string {
    return BIOLOGICAL_SEX_OPTIONS.find((option) => option.value === sex)?.labelKey ?? sex;
  }

  protected encounterTypeKey(type: string | null): string {
    return type ? `emr.s.encounterType${type}` : '';
  }

  protected isDuplicate(patient: PatientSearchResult): boolean {
    return this.duplicateKeys().has(this.identityKey(patient));
  }

  /** Enter skips the debounce -- front-desk staff type an MRN and expect an immediate result. */
  protected searchNow(): void {
    clearTimeout(this.searchDebounce);
    this.load(true);
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(true), 300);
  }

  protected onDiagnosisChange(item: ClinicalLookupItem | null): void {
    this.diagnosis.set(item);
    this.load(true);
  }

  protected onDepartmentChange(item: ClinicalLookupItem | null): void {
    this.department.set(item);
    this.load(true);
  }

  protected onEncounterTypeChange(value: string | null): void {
    this.encounterType.set(value || null);
    this.load(true);
  }

  protected onSeenSinceChange(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.seenSince.set(value === '' ? null : value);
    this.load(true);
  }

  protected toggleAdmittedOnly(): void {
    this.admittedOnly.update((on) => !on);
    this.load(true);
  }

  protected clearFilters(): void {
    this.diagnosis.set(null);
    this.department.set(null);
    this.encounterType.set(null);
    this.seenSince.set(null);
    this.admittedOnly.set(false);
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected registerPatient(): void {
    this.router.navigate(['/patients/new']);
  }

  protected openChart(patient: PatientSearchResult): void {
    this.router.navigate(['/patients', patient.id]);
  }

  protected openChartTab(patient: PatientSearchResult, tab: string): void {
    this.router.navigate(['/patients', patient.id], { queryParams: { tab } });
  }

  private identityKey(patient: PatientSearchResult): string {
    return `${patient.lastName.toLowerCase()}|${patient.firstName.toLowerCase()}|${patient.dateOfBirth}`;
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.patients.set([]);
    }

    this.loading.set(true);

    this.patientService
      .search(this.search() || null, this.nextCursor, 20, {
        diagnosisDefinitionId: this.diagnosis()?.id ?? null,
        departmentItemId: this.department()?.id ?? null,
        encounterType: this.encounterType(),
        seenSince: this.seenSince(),
        admittedOnly: this.admittedOnly() ? true : null,
      })
      .subscribe({
      next: (page) => {
        this.patients.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.patientSearchFailed'));
        this.loading.set(false);
      },
    });
  }
}
