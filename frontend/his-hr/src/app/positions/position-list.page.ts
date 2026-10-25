import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { POSITION_EMPLOYMENT_TYPES, POSITION_STATUSES, Position } from './position.models';
import { PositionService } from './position.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-position-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    FormsModule,
    RouterLink,
    SelectModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="position-list">
        <gl-data-table
          [items]="positions()"
          [columns]="columns()"
          [loading]="loading()"
          [totalCount]="totalCount()"
          [pageSize]="pageSize"
          [pageIndex]="pageNumber() - 1"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'positions.list.title' | translate"
          [searchable]="true"
          [search]="search()"
          (searchChange)="onSearchChange($event)"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="clearFilters()"
          (pageChange)="onPageChange($event)"
          (rowClick)="edit($event)"
        >
          <gl-button toolbar-actions routerLink="/positions/new">{{ 'positions.list.new' | translate }}</gl-button>
          <ng-template glFilters>
            <label class="position-list__field" for="position-list-sel-1">
              {{ 'common.facility' | translate }}
              <p-select
                  inputId="position-list-sel-1"
                  [ngModel]="facilityId()"
                  (ngModelChange)="onFacilityChange($event)"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'positions.list.allFacilities' | translate"
                  [showClear]="true"
                  fluid
                />
              </label>

            @if (facilityId()) {
              <label class="position-list__field" for="position-list-sel-2">
                {{ 'positions.list.orgUnit' | translate }}
                <p-select
                  inputId="position-list-sel-2"
                  [ngModel]="orgUnitId()"
                  (ngModelChange)="onOrgUnitChange($event)"
                  [options]="orgUnits()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'positions.list.allOrgUnits' | translate"
                  [showClear]="true"
                  fluid
                />
              </label>
            }

            <label class="position-list__field" for="position-status-filter">
              {{ 'common.status' | translate }}
              <p-select
                inputId="position-status-filter"
                [options]="statusOptions()"
                optionLabel="label"
                optionValue="value"
                [ngModel]="status()"
                (ngModelChange)="onStatusChange($event)"
                [placeholder]="'positions.list.allStatuses' | translate"
                [showClear]="true"
                fluid
              />
            </label>
          </ng-template>
          <ng-template glCell="status" let-position>
            <span class="position-list__badge" [class]="'position-list__badge--' + badgeTone(position.status)">{{ statusLabel(position.status) }}</span>
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './position-list.page.scss',
})
export class PositionListPage {
  private readonly positionService = inject(PositionService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);

  protected readonly badgeTone = statusBadgeTone;

  protected readonly statusOptions = computed(() => {
    this.translate.currentLang();
    return POSITION_STATUSES.map((s) => ({ value: s.name, label: this.translate.instant(`positions.statuses.${s.translationKey}`) }));
  });
  protected readonly positions = signal<Position[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly search = signal('');
  protected readonly facilityId = signal<string | null>(null);
  protected readonly orgUnitId = signal<string | null>(null);
  protected readonly status = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly pageSize = PAGE_SIZE;

  protected readonly activeFilterSummary = computed(() => {
    const summary: string[] = [];
    const facility = this.facilities().find((f) => f.id === this.facilityId());
    const orgUnit = this.orgUnits().find((u) => u.id === this.orgUnitId());
    const status = this.status();
    if (facility) summary.push(facility.name);
    if (orgUnit) summary.push(orgUnit.name);
    if (status) summary.push(this.statusLabel(status));
    return summary;
  });

  protected readonly columns = computed<DataTableColumn<Position>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'job', header: this.translate.instant('positions.list.job'), cell: (row) => row.jobName },
      { key: 'orgUnit', header: this.translate.instant('positions.list.orgUnit'), cell: (row) => row.orgUnitName },
      { key: 'fte', header: this.translate.instant('positions.list.fte'), cell: (row) => String(row.fte) },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.employmentTypeLabel(row.employmentType) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.load();
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => {
      this.pageNumber.set(1);
      this.load();
    }, 300);
  }

  protected onFacilityChange(value: string | null): void {
    this.facilityId.set(value);
    this.orgUnitId.set(null);
    this.orgUnits.set([]);
    this.pageNumber.set(1);

    if (value) {
      this.orgUnitService.list(value, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
    }

    this.load();
  }

  protected onOrgUnitChange(value: string | null): void {
    this.orgUnitId.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onStatusChange(value: string | null): void {
    this.status.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onPageChange(pageIndex: number): void {
    this.pageNumber.set(pageIndex + 1);
    this.load();
  }

  protected clearFilters(): void {
    this.facilityId.set(null);
    this.orgUnitId.set(null);
    this.orgUnits.set([]);
    this.status.set(null);
    this.pageNumber.set(1);
    this.load();
  }

  protected edit(position: Position): void {
    this.router.navigate(['/positions', position.id]);
  }

  protected employmentTypeLabel(name: string): string {
    const type = POSITION_EMPLOYMENT_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`positions.employmentTypes.${type.translationKey}`) : name;
  }

  protected statusLabel(name: string): string {
    const status = POSITION_STATUSES.find((s) => s.name === name);
    return status ? this.translate.instant(`positions.statuses.${status.translationKey}`) : name;
  }

  private load(): void {
    this.loading.set(true);

    this.positionService
      .list(this.facilityId(), this.orgUnitId(), this.status(), this.search() || null, false, this.pageNumber(), PAGE_SIZE)
      .subscribe({
        next: (page) => {
          this.positions.set([...page.items]);
          this.totalCount.set(page.totalCount);
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('positions.toast.loadFailed'));
          this.loading.set(false);
        },
      });
  }
}
