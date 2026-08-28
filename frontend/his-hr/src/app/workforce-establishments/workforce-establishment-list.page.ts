import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { WorkforceEstablishment } from './workforce-establishment.models';
import { WorkforceEstablishmentService } from './workforce-establishment.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-workforce-establishment-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, FormsModule, RouterLink, SelectModule, TableModule, TagModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="we-list">
        <header class="we-list__header">
          <h1>{{ 'workforceEstablishments.list.title' | translate }}</h1>
          <gl-button routerLink="/workforce-establishments/new">{{ 'workforceEstablishments.list.new' | translate }}</gl-button>
        </header>

        <div class="we-list__filters">
          <label class="we-list__field" for="we-sel-1">
            {{ 'common.facility' | translate }}
            <p-select
                inputId="we-sel-1"
                [ngModel]="facilityId()"
                (ngModelChange)="onFacilityChange($event)"
                [options]="facilities()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'workforceEstablishments.list.allFacilities' | translate"
                [showClear]="true"
                fluid
              />
            </label>

          @if (facilityId()) {
            <label class="we-list__field" for="we-sel-2">
              {{ 'workforceEstablishments.list.orgUnit' | translate }}
              <p-select
                inputId="we-sel-2"
                [ngModel]="orgUnitId()"
                (ngModelChange)="onOrgUnitChange($event)"
                [options]="orgUnits()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'workforceEstablishments.list.allOrgUnits' | translate"
                [showClear]="true"
                fluid
              />
            </label>
          }
        </div>

        <p-table [value]="establishments()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'workforceEstablishments.list.columnJob' | translate }}</th>
              <th>{{ 'workforceEstablishments.list.orgUnit' | translate }}</th>
              <th>{{ 'common.facility' | translate }}</th>
              <th>{{ 'workforceEstablishments.list.columnApproved' | translate }}</th>
              <th>{{ 'workforceEstablishments.list.columnFilled' | translate }}</th>
              <th>{{ 'workforceEstablishments.list.columnEffectiveFrom' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-we>
            <tr (click)="edit(we)" class="we-list__row">
              <td>{{ we.jobName }}</td>
              <td>{{ we.orgUnitName }}</td>
              <td>{{ we.facilityName }}</td>
              <td>{{ we.approvedHeadcount }}</td>
              <td [class.we-list__filled--over]="we.filledHeadcount > we.approvedHeadcount">{{ we.filledHeadcount }}</td>
              <td>{{ we.effectiveFrom }}</td>
              <td><p-tag [severity]="we.isActive ? 'success' : 'secondary'" [value]="(we.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="7" class="we-list__loading">{{ 'workforceEstablishments.list.noResults' | translate }}</td></tr>
          </ng-template>
        </p-table>

        @if (totalCount() > 0) {
          <div class="we-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
            <span class="we-list__pager-label">{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './workforce-establishment-list.page.scss',
})
export class WorkforceEstablishmentListPage {
  private readonly weService = inject(WorkforceEstablishmentService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);

  protected readonly establishments = signal<WorkforceEstablishment[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly orgUnitId = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.load();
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

  protected edit(we: WorkforceEstablishment): void {
    this.router.navigate(['/workforce-establishments', we.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.weService.list(this.facilityId(), this.orgUnitId(), false, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.establishments.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('workforceEstablishments.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
