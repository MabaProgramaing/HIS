import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Candidate } from '../candidates/candidate.models';
import { CandidateService } from '../candidates/candidate.service';
import { Requisition } from '../requisitions/requisition.models';
import { RequisitionService } from '../requisitions/requisition.service';
import { APPLICATION_STAGES, JobApplication, RecruitmentAnalytics } from './application.models';
import { ApplicationService } from './application.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-application-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent, DecimalPipe, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'applications.list.title' | translate }}</h1>

        @if (analytics(); as a) {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'applications.list.analytics.title' | translate }}</h2>
            <div class="application-list__analytics">
              <div class="application-list__stat">
                <span class="application-list__stat-value">{{ a.totalApplications }}</span>
                <span class="application-list__stat-label">{{ 'applications.list.analytics.totalApplications' | translate }}</span>
              </div>
              <div class="application-list__stat">
                <span class="application-list__stat-value">{{ a.totalHires }}</span>
                <span class="application-list__stat-label">{{ 'applications.list.analytics.totalHires' | translate }}</span>
              </div>
              <div class="application-list__stat">
                <span class="application-list__stat-value">{{ a.conversionRatePercent ? (a.conversionRatePercent | number: '1.0-1') : '—' }}%</span>
                <span class="application-list__stat-label">{{ 'applications.list.analytics.conversionRate' | translate }}</span>
              </div>
              <div class="application-list__stat">
                <span class="application-list__stat-value">{{ a.offerAcceptanceRatePercent ? (a.offerAcceptanceRatePercent | number: '1.0-1') : '—' }}%</span>
                <span class="application-list__stat-label">{{ 'applications.list.analytics.offerAcceptance' | translate }}</span>
              </div>
              <div class="application-list__stat">
                <span class="application-list__stat-value">{{ a.averageTimeToFillDays ? (a.averageTimeToFillDays | number: '1.0-0') : '—' }}</span>
                <span class="application-list__stat-label">{{ 'applications.list.analytics.avgTimeToFill' | translate }}</span>
              </div>
              <div class="application-list__stat">
                <span class="application-list__stat-value">{{ a.averageTimeToHireDays ? (a.averageTimeToHireDays | number: '1.0-0') : '—' }}</span>
                <span class="application-list__stat-label">{{ 'applications.list.analytics.avgTimeToHire' | translate }}</span>
              </div>
            </div>
          </section>
        }

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'applications.list.newApplication.title' | translate }}</h2>

            <form [formGroup]="createForm" (ngSubmit)="createApplication()" class="master-data-page__form">
              <label class="master-data-page__field" for="application-candidate">
                {{ 'applications.list.newApplication.candidate' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="application-candidate"
                  formControlName="candidateId"
                  [options]="candidateOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'applications.list.newApplication.selectCandidate' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="application-requisition">
                {{ 'applications.list.newApplication.requisition' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="application-requisition"
                  formControlName="requisitionId"
                  [options]="requisitionOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'applications.list.newApplication.selectRequisition' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="createForm.invalid" (pressed)="createApplication()">
                  {{ 'applications.list.newApplication.submit' | translate }}
                </gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'applications.list.table.title' | translate }}</h2>

            <p-table [value]="applications()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'applications.list.table.applicationNumber' | translate }}</th>
                  <th>{{ 'applications.list.table.candidate' | translate }}</th>
                  <th>{{ 'applications.list.table.requisition' | translate }}</th>
                  <th>{{ 'applications.list.table.stage' | translate }}</th>
                  <th>{{ 'applications.list.table.applied' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-app>
                <tr (click)="open(app)" class="master-data-page__row">
                  <td>{{ app.applicationNumber }}</td>
                  <td>{{ app.candidateName }}</td>
                  <td>{{ app.requisitionNumber }}</td>
                  <td>{{ stageLabel(app.stage) }}</td>
                  <td>{{ app.appliedAt.substring(0, 10) }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="master-data-page__empty">{{ 'applications.list.table.noResults' | translate }}</td></tr>
              </ng-template>
            </p-table>

            @if (totalCount() > 0) {
              <div class="master-data-page__form-actions">
                <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
                <span>{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
                <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
              </div>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './application-list.page.scss',
})
export class ApplicationListPage {
  private readonly applicationService = inject(ApplicationService);
  private readonly candidateService = inject(CandidateService);
  private readonly requisitionService = inject(RequisitionService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);

  protected readonly stages = APPLICATION_STAGES;
  protected readonly candidates = signal<Candidate[]>([]);
  protected readonly candidateOptions = computed(() =>
    this.candidates().map((c) => ({ label: `${c.fullName} (${c.candidateNumber})`, value: c.id })),
  );
  protected readonly publishedRequisitions = signal<Requisition[]>([]);
  protected readonly requisitionOptions = computed(() =>
    this.publishedRequisitions().map((r) => ({ label: `${r.requisitionNumber} — ${r.jobName}`, value: r.id })),
  );
  protected readonly applications = signal<JobApplication[]>([]);
  protected readonly analytics = signal<RecruitmentAnalytics | null>(null);
  protected readonly creating = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    candidateId: [null as string | null, Validators.required],
    requisitionId: [null as string | null, Validators.required],
  });

  constructor() {
    this.candidateService.list(null, true, false, 1, 200).subscribe((page) => this.candidates.set([...page.items]));
    this.requisitionService.list('Published', null, 1, 200).subscribe((page) => this.publishedRequisitions.set([...page.items]));
    this.applicationService.analytics().subscribe((analytics) => this.analytics.set(analytics));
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

  protected open(app: JobApplication): void {
    this.router.navigate(['/applications', app.id]);
  }

  protected stageLabel(name: string | null): string {
    const stage = APPLICATION_STAGES.find((s) => s.name === name);
    return stage ? this.translate.instant(`applications.stages.${stage.translationKey}`) : (name ?? '');
  }

  protected createApplication(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();

    if (!value.candidateId || !value.requisitionId) {
      return;
    }

    this.creating.set(true);

    this.applicationService.create(value.candidateId, value.requisitionId, crypto.randomUUID()).subscribe({
      next: (result) => {
        this.toastService.success(this.translate.instant('applications.toast.created'));
        this.creating.set(false);
        this.router.navigate(['/applications', result.id]);
      },
      error: () => {
        this.toastService.error(this.translate.instant('applications.toast.createFailed'));
        this.creating.set(false);
      },
    });
  }

  private load(): void {
    this.applicationService.list(null, null, null, null, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.applications.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
      },
      error: () => this.toastService.error(this.translate.instant('applications.toast.loadFailed')),
    });
  }
}
