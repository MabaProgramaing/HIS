import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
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
  imports: [AppShellLayoutComponent, ButtonComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent, DecimalPipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Recruitment Pipeline</h1>

        @if (analytics(); as a) {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Recruitment Analytics</h2>
            <div class="application-list__analytics">
              <div class="application-list__stat">
                <span class="application-list__stat-value">{{ a.totalApplications }}</span>
                <span class="application-list__stat-label">Applications</span>
              </div>
              <div class="application-list__stat">
                <span class="application-list__stat-value">{{ a.totalHires }}</span>
                <span class="application-list__stat-label">Hires</span>
              </div>
              <div class="application-list__stat">
                <span class="application-list__stat-value">{{ a.conversionRatePercent ? (a.conversionRatePercent | number: '1.0-1') : '—' }}%</span>
                <span class="application-list__stat-label">Conversion Rate</span>
              </div>
              <div class="application-list__stat">
                <span class="application-list__stat-value">{{ a.offerAcceptanceRatePercent ? (a.offerAcceptanceRatePercent | number: '1.0-1') : '—' }}%</span>
                <span class="application-list__stat-label">Offer Acceptance</span>
              </div>
              <div class="application-list__stat">
                <span class="application-list__stat-value">{{ a.averageTimeToFillDays ? (a.averageTimeToFillDays | number: '1.0-0') : '—' }}</span>
                <span class="application-list__stat-label">Avg. Time to Fill (days)</span>
              </div>
              <div class="application-list__stat">
                <span class="application-list__stat-value">{{ a.averageTimeToHireDays ? (a.averageTimeToHireDays | number: '1.0-0') : '—' }}</span>
                <span class="application-list__stat-label">Avg. Time to Hire (days)</span>
              </div>
            </div>
          </section>
        }

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Application</h2>

            <form [formGroup]="createForm" (ngSubmit)="createApplication()" class="master-data-page__form">
              <label class="master-data-page__field" for="application-candidate">
                Candidate <span aria-hidden="true">*</span>
                <p-select
                  inputId="application-candidate"
                  formControlName="candidateId"
                  [options]="candidateOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select candidate..."
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="application-requisition">
                Requisition (published) <span aria-hidden="true">*</span>
                <p-select
                  inputId="application-requisition"
                  formControlName="requisitionId"
                  [options]="requisitionOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select requisition..."
                  [filter]="true"
                  fluid
                />
              </label>
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="createForm.invalid" (pressed)="createApplication()">Create Application</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Applications</h2>

            <p-table [value]="applications()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Application #</th>
                  <th>Candidate</th>
                  <th>Requisition</th>
                  <th>Stage</th>
                  <th>Applied</th>
                </tr>
              </ng-template>
              <ng-template #body let-app>
                <tr (click)="open(app)" class="master-data-page__row">
                  <td>{{ app.applicationNumber }}</td>
                  <td>{{ app.candidateName }}</td>
                  <td>{{ app.requisitionNumber }}</td>
                  <td>{{ app.stage }}</td>
                  <td>{{ app.appliedAt.substring(0, 10) }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="master-data-page__empty">No applications found.</td></tr>
              </ng-template>
            </p-table>

            @if (totalCount() > 0) {
              <div class="master-data-page__form-actions">
                <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">Previous</gl-button>
                <span>Page {{ pageNumber() }} of {{ totalPages() }}</span>
                <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">Next</gl-button>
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
        this.toastService.success('Application created.');
        this.creating.set(false);
        this.router.navigate(['/applications', result.id]);
      },
      error: () => {
        this.toastService.error('Failed to create application.');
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
      error: () => this.toastService.error('Failed to load applications.'),
    });
  }
}
