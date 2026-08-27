import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TabsModule } from 'primeng/tabs';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { CheckboxModule } from 'primeng/checkbox';
import { HrNavComponent } from '../shared/hr-nav.component';
import { JobFamily, JobGrade } from './job-master-data.models';
import { JobMasterDataService } from './job-master-data.service';

type MasterDataTab = 'families' | 'grades';

@Component({
  selector: 'his-hr-job-master-data-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    TabsModule,
    TableModule,
    TagModule,
    CheckboxModule,
    HrNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Job Master Data</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="families">Job Families</p-tab>
            <p-tab value="grades">Job Grades</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() === 'families') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Job Family</h2>

              <form [formGroup]="familyForm" (ngSubmit)="createFamily()" class="master-data-page__form">
                <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. NURS" />
                <gl-input label="Name (English)" formControlName="name" [required]="true" placeholder="Nursing" />
                <gl-input label="Name (Arabic)" formControlName="arabicName" dir="rtl" placeholder="التمريض" />

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingFamily()" [disabled]="familyForm.invalid" (pressed)="createFamily()">
                    Add Job Family
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">Job Families</h2>
                <label class="master-data-page__toggle" for="job-families-show-inactive">
                  <p-checkbox
                    inputId="job-families-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactiveFamilies()"
                    (onChange)="toggleShowInactiveFamilies()"
                  />
                  Show inactive
                </label>
              </div>

              @if (jobFamilies().length === 0) {
                <p class="master-data-page__empty">No job families yet.</p>
              } @else {
                <p-table [value]="jobFamilies()">
                  <ng-template #header>
                    <tr>
                      <th>Code</th>
                      <th>Name (EN)</th>
                      <th>Name (AR)</th>
                      <th>Status</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-family>
                    <tr>
                      <td class="master-data-page__code">{{ family.code }}</td>
                      <td>{{ family.name }}</td>
                      <td class="master-data-page__arabic gl-rtl-field">{{ family.arabicName || '—' }}</td>
                      <td><p-tag [severity]="family.isActive ? 'success' : 'secondary'" [value]="family.isActive ? 'Active' : 'Inactive'" /></td>
                      <td class="master-data-page__actions-col">
                        <gl-button variant="ghost" (pressed)="toggleFamilyActive(family)">
                          {{ family.isActive ? 'Deactivate' : 'Activate' }}
                        </gl-button>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              }
            </section>
          </div>
        }

        @if (activeTab() === 'grades') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Job Grade</h2>

              <form [formGroup]="gradeForm" (ngSubmit)="createGrade()" class="master-data-page__form">
                <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. G5" />
                <gl-input label="Name (English)" formControlName="name" [required]="true" placeholder="Grade 5" />
                <gl-input label="Level" formControlName="level" type="number" [required]="true" placeholder="5" />
                <gl-input label="Name (Arabic)" formControlName="arabicName" dir="rtl" placeholder="الدرجة الخامسة" />

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingGrade()" [disabled]="gradeForm.invalid" (pressed)="createGrade()">
                    Add Job Grade
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">Job Grades</h2>
                <label class="master-data-page__toggle" for="job-grades-show-inactive">
                  <p-checkbox
                    inputId="job-grades-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactiveGrades()"
                    (onChange)="toggleShowInactiveGrades()"
                  />
                  Show inactive
                </label>
              </div>

              @if (jobGrades().length === 0) {
                <p class="master-data-page__empty">No job grades yet.</p>
              } @else {
                <p-table [value]="jobGrades()">
                  <ng-template #header>
                    <tr>
                      <th>Code</th>
                      <th>Name (EN)</th>
                      <th>Level</th>
                      <th>Name (AR)</th>
                      <th>Status</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-grade>
                    <tr>
                      <td class="master-data-page__code">{{ grade.code }}</td>
                      <td>{{ grade.name }}</td>
                      <td>{{ grade.level }}</td>
                      <td class="master-data-page__arabic gl-rtl-field">{{ grade.arabicName || '—' }}</td>
                      <td><p-tag [severity]="grade.isActive ? 'success' : 'secondary'" [value]="grade.isActive ? 'Active' : 'Inactive'" /></td>
                      <td class="master-data-page__actions-col">
                        <gl-button variant="ghost" (pressed)="toggleGradeActive(grade)">
                          {{ grade.isActive ? 'Deactivate' : 'Activate' }}
                        </gl-button>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              }
            </section>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './job-master-data.page.scss',
})
export class JobMasterDataPage {
  private readonly jobMasterDataService = inject(JobMasterDataService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly activeTab = signal<MasterDataTab>('families');

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as MasterDataTab);
    }
  }

  protected readonly jobFamilies = signal<JobFamily[]>([]);
  protected readonly jobGrades = signal<JobGrade[]>([]);
  protected readonly creatingFamily = signal(false);
  protected readonly creatingGrade = signal(false);
  protected readonly showInactiveFamilies = signal(false);
  protected readonly showInactiveGrades = signal(false);

  protected readonly familyForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
  });

  protected readonly gradeForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    level: [1, [Validators.required]],
    arabicName: [''],
  });

  constructor() {
    this.loadFamilies();
    this.loadGrades();
  }

  protected createFamily(): void {
    if (this.familyForm.invalid) {
      return;
    }

    const value = this.familyForm.getRawValue();
    this.creatingFamily.set(true);

    this.jobMasterDataService
      .createJobFamily({ code: value.code, name: value.name, arabicName: value.arabicName || null }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success('Job family created.');
          this.familyForm.reset();
          this.creatingFamily.set(false);
          this.loadFamilies();
        },
        error: () => {
          this.toastService.error('Failed to create job family.');
          this.creatingFamily.set(false);
        },
      });
  }

  protected createGrade(): void {
    if (this.gradeForm.invalid) {
      return;
    }

    const value = this.gradeForm.getRawValue();
    this.creatingGrade.set(true);

    this.jobMasterDataService
      .createJobGrade({ code: value.code, name: value.name, level: value.level, arabicName: value.arabicName || null }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success('Job grade created.');
          this.gradeForm.reset({ level: 1 });
          this.creatingGrade.set(false);
          this.loadGrades();
        },
        error: () => {
          this.toastService.error('Failed to create job grade.');
          this.creatingGrade.set(false);
        },
      });
  }

  protected toggleShowInactiveFamilies(): void {
    this.showInactiveFamilies.update((value) => !value);
    this.loadFamilies();
  }

  protected toggleShowInactiveGrades(): void {
    this.showInactiveGrades.update((value) => !value);
    this.loadGrades();
  }

  protected toggleFamilyActive(family: JobFamily): void {
    const nextActive = !family.isActive;

    this.jobMasterDataService.setJobFamilyActive(family.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Job family activated.' : 'Job family deactivated.');
        this.loadFamilies();
      },
      error: () => this.toastService.error('Failed to update job family status.'),
    });
  }

  protected toggleGradeActive(grade: JobGrade): void {
    const nextActive = !grade.isActive;

    this.jobMasterDataService.setJobGradeActive(grade.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Job grade activated.' : 'Job grade deactivated.');
        this.loadGrades();
      },
      error: () => this.toastService.error('Failed to update job grade status.'),
    });
  }

  private loadFamilies(): void {
    this.jobMasterDataService.listJobFamilies(this.showInactiveFamilies()).subscribe((families) => this.jobFamilies.set(families));
  }

  private loadGrades(): void {
    this.jobMasterDataService.listJobGrades(this.showInactiveGrades()).subscribe((grades) => this.jobGrades.set(grades));
  }
}
