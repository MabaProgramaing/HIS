import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { DirectReport, StaffDirectoryEntry } from './staff-directory.models';
import { StaffDirectoryService } from './staff-directory.service';

const PAGE_SIZE = 50;

@Component({
  selector: 'his-hr-staff-directory-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, InputComponent, FormsModule, SelectModule, TableModule, TagModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'staffDirectory.title' | translate }}</h1>

        <div class="master-data-page__form">
          <gl-input
            [label]="'common.search' | translate"
            [placeholder]="'staffDirectory.searchPlaceholder' | translate"
            [ngModel]="search()"
            (ngModelChange)="onSearchChange($event)"
          />

          <label class="master-data-page__field" for="staff-directory-facility">
            {{ 'common.facility' | translate }}
            <p-select
              inputId="staff-directory-facility"
              [options]="facilities()"
              optionLabel="name"
              optionValue="id"
              [ngModel]="facilityId()"
              (ngModelChange)="onFacilityChange($event)"
              [placeholder]="'staffDirectory.allFacilities' | translate"
              [showClear]="true"
              fluid
            />
          </label>

          <label class="master-data-page__field" for="staff-directory-org-unit">
            {{ 'orgUnits.form.parent' | translate }}
            <p-select
              inputId="staff-directory-org-unit"
              [options]="orgUnits()"
              optionLabel="name"
              optionValue="id"
              [ngModel]="orgUnitId()"
              (ngModelChange)="onOrgUnitChange($event)"
              [placeholder]="'staffDirectory.allDepartments' | translate"
              [disabled]="!facilityId()"
              [showClear]="true"
              fluid
            />
          </label>
        </div>

        <p-table [value]="entries()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'staffDirectory.columns.employeeNumber' | translate }}</th>
              <th>{{ 'staffDirectory.columns.name' | translate }}</th>
              <th>{{ 'staffDirectory.columns.jobTitle' | translate }}</th>
              <th>{{ 'staffDirectory.columns.department' | translate }}</th>
              <th>{{ 'common.facility' | translate }}</th>
              <th>{{ 'staffDirectory.columns.workEmail' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-entry>
            <tr (click)="toggleExpanded(entry)" class="master-data-page__row">
              <td>{{ entry.employeeNumber }}</td>
              <td>{{ entry.fullName }}</td>
              <td>{{ entry.jobTitle ?? '—' }}</td>
              <td>{{ entry.orgUnitName }}</td>
              <td>{{ entry.facilityName }}</td>
              <td>{{ entry.workEmail ?? '—' }}</td>
            </tr>
            @if (expandedId() === entry.employeeId) {
              <tr>
                <td colspan="6">
                  <div class="master-data-page__card-title">{{ 'staffDirectory.directReportsTitle' | translate }}</div>

                  @if (directReports().length === 0) {
                    <p class="master-data-page__empty">{{ 'staffDirectory.noDirectReports' | translate }}</p>
                  } @else {
                    @for (report of directReports(); track report.employeeId) {
                      <p>
                        {{ report.fullName }} ({{ report.employeeNumber }}) — {{ report.jobTitle ?? '—' }}
                        @if (report.isActingOrTemporary) {
                          <p-tag severity="warn" [value]="'staffDirectory.actingOrTemporary' | translate" />
                        }
                        <span class="master-data-page__hint"> {{ report.effectiveFrom }} – {{ report.effectiveTo ?? ('staffDirectory.present' | translate) }}</span>
                      </p>
                    }
                  }
                </td>
              </tr>
            }
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="6" class="master-data-page__empty">{{ 'staffDirectory.noResults' | translate }}</td></tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class StaffDirectoryPage {
  private readonly staffDirectoryService = inject(StaffDirectoryService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly entries = signal<StaffDirectoryEntry[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly orgUnitId = signal<string | null>(null);
  protected readonly search = signal('');
  protected readonly loading = signal(false);
  protected readonly expandedId = signal<string | null>(null);
  protected readonly directReports = signal<DirectReport[]>([]);

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.load();
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(), 300);
  }

  protected onFacilityChange(value: string | null): void {
    this.facilityId.set(value);
    this.orgUnitId.set(null);
    this.orgUnits.set(value ? this.orgUnits() : []);

    if (value) {
      this.orgUnitService.list(value, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
    }

    this.load();
  }

  protected onOrgUnitChange(value: string | null): void {
    this.orgUnitId.set(value);
    this.load();
  }

  protected toggleExpanded(entry: StaffDirectoryEntry): void {
    this.expandedId.set(this.expandedId() === entry.employeeId ? null : entry.employeeId);
    this.directReports.set([]);

    if (this.expandedId()) {
      this.staffDirectoryService.getDirectReports(entry.employeeId, null).subscribe((reports) => this.directReports.set([...reports]));
    }
  }

  private load(): void {
    this.loading.set(true);

    this.staffDirectoryService.search(this.search() || null, this.orgUnitId(), null, this.facilityId(), 1, PAGE_SIZE).subscribe({
      next: (page) => {
        this.entries.set([...page.items]);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('staffDirectory.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
