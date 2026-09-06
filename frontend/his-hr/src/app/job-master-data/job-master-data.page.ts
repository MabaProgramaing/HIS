import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'jobMasterData.title' | translate }}</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="families">{{ 'jobMasterData.tabs.families' | translate }}</p-tab>
            <p-tab value="grades">{{ 'jobMasterData.tabs.grades' | translate }}</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() === 'families') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'jobMasterData.families.newTitle' | translate }}</h2>

              <form [formGroup]="familyForm" (ngSubmit)="createFamily()" class="master-data-page__form">
                <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" placeholder="e.g. NURS" />
                <gl-input [label]="'common.nameEnglish' | translate" formControlName="name" [required]="true" placeholder="Nursing" />
                <gl-input [label]="'common.nameArabic' | translate" formControlName="arabicName" dir="rtl" placeholder="التمريض" />

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingFamily()" [disabled]="familyForm.invalid" (pressed)="createFamily()">
                    {{ 'jobMasterData.families.addButton' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'jobMasterData.families.listTitle' | translate }}</h2>
                <label class="master-data-page__toggle" for="job-families-show-inactive">
                  <p-checkbox
                    inputId="job-families-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactiveFamilies()"
                    (onChange)="toggleShowInactiveFamilies()"
                  />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>

              @if (jobFamilies().length === 0) {
                <p class="master-data-page__empty">{{ 'jobMasterData.families.empty' | translate }}</p>
              } @else {
                <p-table [value]="jobFamilies()">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'common.code' | translate }}</th>
                      <th>{{ 'jobMasterData.columnNameEn' | translate }}</th>
                      <th>{{ 'jobMasterData.columnNameAr' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-family>
                    <tr>
                      <td class="master-data-page__code">{{ family.code }}</td>
                      <td>{{ family.name }}</td>
                      <td class="master-data-page__arabic gl-rtl-field">{{ family.arabicName || '—' }}</td>
                      <td><p-tag [severity]="family.isActive ? 'success' : 'secondary'" [value]="(family.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                      <td class="master-data-page__actions-col">
                        <gl-button variant="ghost" (pressed)="toggleFamilyActive(family)">
                          {{ (family.isActive ? 'common.deactivate' : 'common.activate') | translate }}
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
              <h2 class="master-data-page__card-title">{{ 'jobMasterData.grades.newTitle' | translate }}</h2>

              <form [formGroup]="gradeForm" (ngSubmit)="createGrade()" class="master-data-page__form">
                <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" placeholder="e.g. G5" />
                <gl-input [label]="'common.nameEnglish' | translate" formControlName="name" [required]="true" placeholder="Grade 5" />
                <gl-input [label]="'jobMasterData.grades.level' | translate" formControlName="level" type="number" [required]="true" placeholder="5" />
                <gl-input [label]="'common.nameArabic' | translate" formControlName="arabicName" dir="rtl" placeholder="الدرجة الخامسة" />

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingGrade()" [disabled]="gradeForm.invalid" (pressed)="createGrade()">
                    {{ 'jobMasterData.grades.addButton' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'jobMasterData.grades.listTitle' | translate }}</h2>
                <label class="master-data-page__toggle" for="job-grades-show-inactive">
                  <p-checkbox
                    inputId="job-grades-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactiveGrades()"
                    (onChange)="toggleShowInactiveGrades()"
                  />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>

              @if (jobGrades().length === 0) {
                <p class="master-data-page__empty">{{ 'jobMasterData.grades.empty' | translate }}</p>
              } @else {
                <p-table [value]="jobGrades()">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'common.code' | translate }}</th>
                      <th>{{ 'jobMasterData.columnNameEn' | translate }}</th>
                      <th>{{ 'jobMasterData.grades.level' | translate }}</th>
                      <th>{{ 'jobMasterData.columnNameAr' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-grade>
                    <tr>
                      <td class="master-data-page__code">{{ grade.code }}</td>
                      <td>{{ grade.name }}</td>
                      <td>{{ grade.level }}</td>
                      <td class="master-data-page__arabic gl-rtl-field">{{ grade.arabicName || '—' }}</td>
                      <td><p-tag [severity]="grade.isActive ? 'success' : 'secondary'" [value]="(grade.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                      <td class="master-data-page__actions-col">
                        <gl-button variant="ghost" (pressed)="toggleGradeActive(grade)">
                          {{ (grade.isActive ? 'common.deactivate' : 'common.activate') | translate }}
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
  private readonly translate = inject(TranslateService);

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
          this.toastService.success(this.translate.instant('jobMasterData.families.toast.created'));
          this.familyForm.reset();
          this.creatingFamily.set(false);
          this.loadFamilies();
        },
        error: () => {
          this.toastService.error(this.translate.instant('jobMasterData.families.toast.createFailed'));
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
          this.toastService.success(this.translate.instant('jobMasterData.grades.toast.created'));
          this.gradeForm.reset({ level: 1 });
          this.creatingGrade.set(false);
          this.loadGrades();
        },
        error: () => {
          this.toastService.error(this.translate.instant('jobMasterData.grades.toast.createFailed'));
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
        this.toastService.success(this.translate.instant(nextActive ? 'jobMasterData.families.toast.activated' : 'jobMasterData.families.toast.deactivated'));
        this.loadFamilies();
      },
      error: () => this.toastService.error(this.translate.instant('jobMasterData.families.toast.updateStatusFailed')),
    });
  }

  protected toggleGradeActive(grade: JobGrade): void {
    const nextActive = !grade.isActive;

    this.jobMasterDataService.setJobGradeActive(grade.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'jobMasterData.grades.toast.activated' : 'jobMasterData.grades.toast.deactivated'));
        this.loadGrades();
      },
      error: () => this.toastService.error(this.translate.instant('jobMasterData.grades.toast.updateStatusFailed')),
    });
  }

  private loadFamilies(): void {
    this.jobMasterDataService.listJobFamilies(this.showInactiveFamilies()).subscribe((families) => this.jobFamilies.set(families));
  }

  private loadGrades(): void {
    this.jobMasterDataService.listJobGrades(this.showInactiveGrades()).subscribe((grades) => this.jobGrades.set(grades));
  }
}
