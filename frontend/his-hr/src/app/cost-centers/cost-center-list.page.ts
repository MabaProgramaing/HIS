import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { CostCenter } from './cost-center.models';
import { CostCenterService } from './cost-center.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-cost-center-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    FormsModule,
    RouterLink,
    SelectModule,
    TableModule,
    TagModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="cost-center-list">
        <header class="cost-center-list__header">
          <h1>{{ 'costCenters.list.title' | translate }}</h1>
          <gl-button routerLink="/cost-centers/new">{{ 'costCenters.list.new' | translate }}</gl-button>
        </header>

        <div class="cost-center-list__filters">
          <gl-input
            [label]="'common.search' | translate"
            [placeholder]="'costCenters.list.searchPlaceholder' | translate"
            [ngModel]="search()"
            (ngModelChange)="onSearchChange($event)"
          />

          <label class="cost-center-list__field" for="cost-center-facility-filter">
            {{ 'common.facility' | translate }}
            <p-select
              inputId="cost-center-facility-filter"
              [options]="facilityOptions()"
              optionLabel="label"
              optionValue="value"
              [ngModel]="facilityId()"
              (ngModelChange)="onFacilityChange($event)"
              [placeholder]="'costCenters.list.allFacilities' | translate"
              [showClear]="true"
              fluid
            />
          </label>
        </div>

        <p-table [value]="costCenters()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'common.code' | translate }}</th>
              <th>{{ 'common.name' | translate }}</th>
              <th>{{ 'common.facility' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-cc>
            <tr (click)="edit(cc)" class="cost-center-list__row">
              <td class="cost-center-list__code">{{ cc.code }}</td>
              <td>{{ cc.name }}</td>
              <td>{{ cc.facilityName }}</td>
              <td>
                <p-tag
                  [severity]="cc.isActive ? 'success' : 'secondary'"
                  [value]="(cc.isActive ? 'common.active' : 'common.inactive') | translate"
                />
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="4" class="cost-center-list__loading">{{ 'costCenters.list.noResults' | translate }}</td></tr>
          </ng-template>
        </p-table>

        @if (totalCount() > 0) {
          <div class="cost-center-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
            <span class="cost-center-list__pager-label">{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './cost-center-list.page.scss',
})
export class CostCenterListPage {
  private readonly costCenterService = inject(CostCenterService);
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);

  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityOptions = computed(() => this.facilities().map((f) => ({ label: f.name, value: f.id })));
  protected readonly search = signal('');
  protected readonly facilityId = signal<string | null>(null);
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

  protected onFacilityChange(value: string | null | undefined): void {
    this.facilityId.set(value ?? null);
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

  protected edit(costCenter: CostCenter): void {
    this.router.navigate(['/cost-centers', costCenter.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.costCenterService.list(this.facilityId(), this.search() || null, false, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.costCenters.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('costCenters.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
