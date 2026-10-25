import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { TagModule } from 'primeng/tag';
import { FormsModule } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { JobFamily } from '../job-master-data/job-master-data.models';
import { JobMasterDataService } from '../job-master-data/job-master-data.service';
import { Job, RISK_CLASSIFICATIONS } from './job.models';
import { JobService } from './job.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-job-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, FormsModule, RouterLink, SelectModule,
    DataTableCellDirective, DataTableComponent, DataTableFiltersDirective, TagModule, HrNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="job-list">
        <gl-data-table
          [items]="jobs()"
          [columns]="columns()"
          [loading]="loading()"
          [totalCount]="totalCount()"
          [pageSize]="pageSize"
          [pageIndex]="pageNumber() - 1"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'jobs.list.title' | translate"
          [searchable]="true"
          [search]="search()"
          (searchChange)="onSearchChange($event)"
          [showFiltersButton]="true"
          [activeFilterSummary]="filterSummary()"
          (clearFilters)="jobFamilyId.set(null); pageNumber.set(1); load()"
          (pageChange)="onPageChange($event)"
          (rowClick)="edit($event)"
        >
          <gl-button toolbar-actions routerLink="/jobs/new">{{ 'jobs.list.new' | translate }}</gl-button>
          <ng-template glFilters>
            <label class="job-list__field" for="job-family-filter">
              {{ 'jobs.list.jobFamily' | translate }}
              <p-select
                inputId="job-family-filter"
                [options]="jobFamilies()"
                optionLabel="name"
                optionValue="id"
                [ngModel]="jobFamilyId()"
                (ngModelChange)="onJobFamilyChange($event)"
                [placeholder]="'jobs.list.allJobFamilies' | translate"
                [showClear]="true"
                fluid
              />
            </label>
          </ng-template>
          <ng-template glCell="status" let-job>
            <p-tag [severity]="job.isActive ? 'success' : 'secondary'" [value]="(job.isActive ? 'common.active' : 'common.inactive') | translate" />
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './job-list.page.scss',
})
export class JobListPage {
  private readonly jobService = inject(JobService);
  private readonly jobMasterDataService = inject(JobMasterDataService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);

  protected readonly jobs = signal<Job[]>([]);
  protected readonly jobFamilies = signal<JobFamily[]>([]);
  protected readonly search = signal('');
  protected readonly jobFamilyId = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);

  protected readonly pageSize = PAGE_SIZE;

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  protected readonly filterSummary = computed(() => {
    const family = this.jobFamilies().find((f) => f.id === this.jobFamilyId());
    return family ? [family.name] : [];
  });

  protected readonly columns = computed<DataTableColumn<Job>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'jobFamily', header: this.translate.instant('jobs.list.jobFamily'), cell: (row) => row.jobFamilyName },
      { key: 'grade', header: this.translate.instant('jobs.list.grade'), cell: (row) => row.jobGradeName || '—' },
      { key: 'risk', header: this.translate.instant('jobs.list.risk'), cell: (row) => this.riskLabel(row.riskClassification) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  constructor() {
    this.jobMasterDataService.listJobFamilies().subscribe((families) => this.jobFamilies.set(families));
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

  protected onJobFamilyChange(value: string | null | undefined): void {
    this.jobFamilyId.set(value ?? null);
    this.pageNumber.set(1);
    this.load();
  }

  protected onPageChange(pageIndex: number): void {
    this.pageNumber.set(pageIndex + 1);
    this.load();
  }

  protected edit(job: Job): void {
    this.router.navigate(['/jobs', job.id]);
  }

  protected riskLabel(name: string): string {
    const risk = RISK_CLASSIFICATIONS.find((r) => r.name === name);
    return risk ? this.translate.instant(`jobs.riskClassifications.${risk.translationKey}`) : name;
  }

  protected load(): void {
    this.loading.set(true);

    this.jobService.list(this.jobFamilyId(), this.search() || null, false, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.jobs.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('jobs.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
