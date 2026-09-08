import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
    InputComponent,
    FormsModule,
    RouterLink,
    SelectModule,
    TableModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="position-list">
        <header class="position-list__header">
          <h1>{{ 'positions.list.title' | translate }}</h1>
          <gl-button routerLink="/positions/new">{{ 'positions.list.new' | translate }}</gl-button>
        </header>

        <div class="position-list__filters">
          <gl-input
            [label]="'common.search' | translate"
            [placeholder]="'positions.list.searchPlaceholder' | translate"
            [ngModel]="search()"
            (ngModelChange)="onSearchChange($event)"
          />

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
        </div>

        <p-table [value]="positions()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'common.code' | translate }}</th>
              <th>{{ 'positions.list.job' | translate }}</th>
              <th>{{ 'positions.list.orgUnit' | translate }}</th>
              <th>{{ 'positions.list.fte' | translate }}</th>
              <th>{{ 'common.type' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-position>
            <tr (click)="edit(position)" class="position-list__row">
              <td class="position-list__code">{{ position.code }}</td>
              <td>{{ position.jobName }}</td>
              <td>{{ position.orgUnitName }}</td>
              <td>{{ position.fte }}</td>
              <td>{{ employmentTypeLabel(position.employmentType) }}</td>
              <td>
                <span class="position-list__badge" [class]="'position-list__badge--' + badgeTone(position.status)">{{ statusLabel(position.status) }}</span>
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="6" class="position-list__loading">{{ 'positions.list.noResults' | translate }}</td></tr>
          </ng-template>
        </p-table>

        @if (totalCount() > 0) {
          <div class="position-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
            <span class="position-list__pager-label">{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
          </div>
        }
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
  protected readonly totalPages = signal(1);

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

  protected previousPage(): void {
    if (this.pageNumber() > 1) {
      this.pageNumber.update((page) => page - 1);
      this.load();
    }
  }

  protected nextPage(): void {
    if (this.pageNumber() < this.totalPages()) {
      this.pageNumber.update((page) => page + 1);
      this.load();
    }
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
          this.totalPages.set(Math.max(page.totalPages, 1));
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('positions.toast.loadFailed'));
          this.loading.set(false);
        },
      });
  }
}
