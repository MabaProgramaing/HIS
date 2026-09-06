import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { TableModule } from 'primeng/table';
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
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, RouterLink, SelectModule, TableModule, TagModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="job-list">
        <header class="job-list__header">
          <h1>{{ 'jobs.list.title' | translate }}</h1>
          <gl-button routerLink="/jobs/new">{{ 'jobs.list.new' | translate }}</gl-button>
        </header>

        <div class="job-list__filters">
          <gl-input
            [label]="'common.search' | translate"
            [placeholder]="'jobs.list.searchPlaceholder' | translate"
            [ngModel]="search()"
            (ngModelChange)="onSearchChange($event)"
          />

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
        </div>

        <p-table [value]="jobs()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'common.code' | translate }}</th>
              <th>{{ 'common.name' | translate }}</th>
              <th>{{ 'jobs.list.jobFamily' | translate }}</th>
              <th>{{ 'jobs.list.grade' | translate }}</th>
              <th>{{ 'jobs.list.risk' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-job>
            <tr (click)="edit(job)" class="job-list__row">
              <td class="job-list__code">{{ job.code }}</td>
              <td>{{ job.name }}</td>
              <td>{{ job.jobFamilyName }}</td>
              <td>{{ job.jobGradeName || '—' }}</td>
              <td>{{ riskLabel(job.riskClassification) }}</td>
              <td><p-tag [severity]="job.isActive ? 'success' : 'secondary'" [value]="(job.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="6" class="job-list__loading">{{ 'jobs.list.noResults' | translate }}</td></tr>
          </ng-template>
        </p-table>

        @if (totalCount() > 0) {
          <div class="job-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
            <span class="job-list__pager-label">{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
          </div>
        }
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
  protected readonly totalPages = signal(1);

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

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

  protected edit(job: Job): void {
    this.router.navigate(['/jobs', job.id]);
  }

  protected riskLabel(name: string): string {
    const risk = RISK_CLASSIFICATIONS.find((r) => r.name === name);
    return risk ? this.translate.instant(`jobs.riskClassifications.${risk.translationKey}`) : name;
  }

  private load(): void {
    this.loading.set(true);

    this.jobService.list(this.jobFamilyId(), this.search() || null, false, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.jobs.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('jobs.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
