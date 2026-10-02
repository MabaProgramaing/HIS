import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { TableModule } from 'primeng/table';
import {
  AppShellLayoutComponent,
  ButtonComponent,
  InputComponent,
  PageHeaderComponent,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { SectionCardComponent } from '../shared/section-card.component';
import { StatusBadgeComponent } from '../shared/status-badge.component';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { calculateAge, PatientSearchResult } from './patient.models';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../clinical-reference/clinical-reference.service';
import { PatientService } from './patient.service';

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
  imports: [TranslatePipe,
    ClinicalLookupComponent, 
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    PageHeaderComponent,
    FormsModule,
    SlicePipe,
    RouterLink,
    EmrNavComponent,
    TableModule,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="patient-search">
        <gl-page-header icon="pi-users" [title]="'emr.nav.patients' | translate" [subtitle]="'emr.s.patientsSubtitle' | translate">
          <div gl-page-header-actions class="patient-search__header-actions">
            @if (canCreatePatient()) {
              <gl-button variant="secondary" routerLink="/patients/new">{{ 'emr.s.registerPatient' | translate }}</gl-button>
            }
            @if (canWriteEncounters()) {
              <gl-button routerLink="/new-visit">{{ 'emr.nav.newVisit' | translate }}</gl-button>
            }
          </div>
        </gl-page-header>

        <his-emr-section icon="pi-search" [heading]="'emr.s.searchPreviousPatients' | translate">
        <form class="patient-search__query" (ngSubmit)="searchNow()">
          <gl-input
            [label]="'emr.s.search' | translate"
            [placeholder]="'emr.s.mrnNationalIdPassportPhoneNameOrDateOfBirthY' | translate"
            [ngModel]="search()"
            [ngModelOptions]="{ standalone: true }"
            (ngModelChange)="onSearchChange($event)"
          />
          <details class="patient-search__filters" [open]="hasClinicalFilter()">
            <summary class="patient-search__filters-summary">
              {{ 'emr.s.clinicalFilters' | translate }}
              @if (activeFilterCount() > 0) {
                <span class="patient-search__filter-count">{{ activeFilterCount() }}</span>
              }
            </summary>

            <div class="patient-search__filter-grid">
              <his-emr-clinical-lookup
                [source]="diagnosisSource"
                [label]="'emr.s.hasCondition' | translate"
                [item]="diagnosis()"
                (itemChange)="onDiagnosisChange($event)"
              />

              <his-emr-clinical-lookup
                [source]="departmentSource"
                [label]="'emr.s.seenByDepartment' | translate"
                [item]="department()"
                (itemChange)="onDepartmentChange($event)"
              />

              <label class="patient-search__filter-field" for="patient-filter-visit-type">
                {{ 'emr.s.visitType' | translate }}
                <select
                  id="patient-filter-visit-type"
                  class="patient-search__select"
                  [value]="encounterType() ?? ''"
                  (change)="onEncounterTypeChange($event)"
                >
                  <option value="">{{ 'emr.s.anyVisitType' | translate }}</option>
                  @for (type of encounterTypes; track type) {
                    <option [value]="type">{{ type }}</option>
                  }
                </select>
              </label>

              <label class="patient-search__filter-field" for="patient-filter-since">
                {{ 'emr.s.seenSince' | translate }}
                <input
                  id="patient-filter-since"
                  class="patient-search__select"
                  type="date"
                  [value]="seenSince() ?? ''"
                  (change)="onSeenSinceChange($event)"
                />
              </label>

              <label class="patient-search__filter-check" for="patient-filter-admitted">
                <input
                  id="patient-filter-admitted"
                  type="checkbox"
                  [checked]="admittedOnly()"
                  (change)="onAdmittedOnlyChange($event)"
                />
                {{ 'emr.s.currentlyAdmitted' | translate }}
              </label>
            </div>

            <p class="patient-search__hint">{{ 'emr.s.clinicalFiltersHint' | translate }}</p>

            @if (activeFilterCount() > 0) {
              <button type="button" class="patient-search__clear" (click)="clearFilters()">
                {{ 'emr.s.clearFilters' | translate }}
              </button>
            }
          </details>

          <p class="patient-search__hint">
            Press <kbd>Enter</kbd> to search immediately. Results are ordered by family name.
          </p>
        </form>
        </his-emr-section>

        @if (duplicateWarning(); as warning) {
          <p class="patient-search__duplicate-warning" role="status">{{ warning }}</p>
        }

        <his-emr-section icon="pi-users" [heading]="'emr.s.results' | translate" [count]="loading() ? null : patients().length" [flush]="true">
          @if (loading() && patients().length === 0) {
            <p class="patient-search__loading">{{ 'emr.s.searching' | translate }}</p>
          } @else if (patients().length === 0) {
            <div class="patient-search__empty">
              <his-emr-empty
                [message]="search() ? 'No patient matches “' + search() + '”.' : 'Enter a search term to find a patient.'"
                [hint]="'emr.s.searchByMrnNationalIdPassportNumberPhoneNumb' | translate"
                [actionLabel]="search() && canCreatePatient() ? ('emr.s.registerANewPatient' | translate) : null"
                (action)="registerPatient()"
              />
            </div>
          } @else {
            <p-table [value]="patients()" styleClass="gl-dense" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.mrn' | translate }}</th>
                  <th>{{ 'emr.s.patient' | translate }}</th>
                  <th>{{ 'emr.s.ageSex' | translate }}</th>
                  <th>{{ 'emr.s.dateOfBirth2' | translate }}</th>
                  <th>{{ 'emr.s.phone' | translate }}</th>
                  <th>{{ 'emr.s.status' | translate }}</th>
                  <th>{{ 'emr.s.location' | translate }}</th>
                  <th>{{ 'emr.s.lastEncounter' | translate }}</th>
                  <th class="patient-search__actions-col">{{ 'emr.s.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-patient>
                <tr
                  tabindex="0"
                  class="patient-search__row"
                  [class.gl-row--inactive]="!patient.isActive"
                  [class.gl-row--warning]="isDuplicate(patient)"
                  (click)="openChart(patient)"
                  (keydown.enter)="openChart(patient)"
                >
                  <td class="patient-search__mrn">{{ patient.mrn }}</td>
                  <td class="patient-search__person">
                    <span class="patient-search__avatar" aria-hidden="true">{{ initials(patient) }}</span>
                    <span class="patient-search__name">{{ displayName(patient) }}</span>
                    @if (patient.arabicName) {
                      <span class="patient-search__name-ar gl-rtl-field">{{ patient.arabicName }}</span>
                    }
                    @if (isDuplicate(patient)) {
                      <span class="patient-search__duplicate-flag">possible duplicate</span>
                    }
                  </td>
                  <td class="gl-numeric">{{ calculateAge(patient.dateOfBirth) }} / {{ patient.biologicalSex }}</td>
                  <td class="gl-numeric">{{ patient.dateOfBirth }}</td>
                  <td>{{ patient.phoneNumber || '—' }}</td>
                  <td class="patient-search__status">
                    @if (patient.isDeceased) {
                      <his-emr-status-badge value="Deceased" />
                    } @else if (!patient.isActive) {
                      <his-emr-status-badge value="Inactive" />
                    } @else {
                      <his-emr-status-badge value="Active" />
                    }
                    @if (patient.confidentialityLevel !== 'Normal') {
                      <his-emr-status-badge [value]="patient.confidentialityLevel" />
                    }
                    @if (patient.isVip) {
                      <span class="gl-status gl-status--warning"><span class="gl-status__glyph" aria-hidden="true">★</span>VIP</span>
                    }
                  </td>
                  <td>
                    @if (patient.hasActiveAdmission) {
                      <span class="patient-search__admitted">
                        Admitted · {{ patient.currentWardName }} · Bed {{ patient.currentBedCode }}
                      </span>
                    } @else {
                      <span class="patient-search__outpatient">Outpatient</span>
                    }
                  </td>
                  <td>
                    @if (patient.lastEncounterAt) {
                      {{ patient.lastEncounterAt | slice: 0 : 10 }} · {{ patient.lastEncounterType }}
                    } @else {
                      <span class="patient-search__outpatient">Never seen</span>
                    }
                  </td>
                  <td class="patient-search__actions-col">
                    <gl-button variant="secondary" (pressed)="openChart(patient)">{{ 'emr.s.openChart' | translate }}</gl-button>
                    @if (canWriteEncounters()) {
                      <gl-button variant="secondary" (pressed)="openChartTab(patient, 'encounters')">{{ 'emr.s.encounter' | translate }}</gl-button>
                    }
                    @if (canAdmit()) {
                      <gl-button variant="secondary" (pressed)="openChartTab(patient, 'admissions')">{{ 'emr.s.admission' | translate }}</gl-button>
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>

        @if (hasMore()) {
          <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadMoreResults' | translate }}</gl-button>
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

  protected readonly activeFilterCount = computed(
    () =>
      (this.diagnosis() ? 1 : 0) +
      (this.department() ? 1 : 0) +
      (this.encounterType() ? 1 : 0) +
      (this.seenSince() ? 1 : 0) +
      (this.admittedOnly() ? 1 : 0),
  );

  protected readonly hasClinicalFilter = computed(() => this.activeFilterCount() > 0);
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

  protected readonly duplicateWarning = computed(() => {
    const duplicateCount = this.patients().filter((patient) => this.isDuplicate(patient)).length;

    return duplicateCount > 0
      ? `${duplicateCount} results share a name and date of birth. Confirm the MRN before opening a chart.`
      : null;
  });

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

  protected onEncounterTypeChange(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.encounterType.set(value === '' ? null : value);
    this.load(true);
  }

  protected onSeenSinceChange(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.seenSince.set(value === '' ? null : value);
    this.load(true);
  }

  protected onAdmittedOnlyChange(event: Event): void {
    this.admittedOnly.set((event.target as HTMLInputElement).checked);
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
        this.toastService.error('Patient search failed. Check your connection and try again.');
        this.loading.set(false);
      },
    });
  }
}
