import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { TabsModule } from 'primeng/tabs';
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
    DynamicFormComponent,
    FormsModule,
    TabsModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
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

              <form (ngSubmit)="createFamily()" class="master-data-page__form">
                <pf-dynamic-form [definition]="familyFormDefinition()" [form]="familyForm" />

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingFamily()" [disabled]="!familyFormState.valid()" (pressed)="createFamily()">
                    {{ 'jobMasterData.families.addButton' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <gl-data-table
                [items]="jobFamilies()"
                [columns]="familyColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'jobMasterData.families.listTitle' | translate"
                [showFiltersButton]="true"
                [activeFilterSummary]="showInactiveFamilies() ? [('common.showInactive' | translate)] : []"
                (clearFilters)="showInactiveFamilies.set(false); loadFamilies()"
                [rowActions]="familyRowActions()"
              >
                <ng-template glFilters>
                  <label class="master-data-page__toggle" for="job-families-show-inactive">
                    <p-checkbox
                      inputId="job-families-show-inactive"
                      [binary]="true"
                      [ngModel]="showInactiveFamilies()"
                      (onChange)="toggleShowInactiveFamilies()"
                    />
                    {{ 'common.showInactive' | translate }}
                  </label>
                </ng-template>
                <ng-template glCell="arabicName" let-family>
                  <span class="gl-rtl-field">{{ family.arabicName || '—' }}</span>
                </ng-template>
                <ng-template glCell="status" let-family>
                  <p-tag [severity]="family.isActive ? 'success' : 'secondary'" [value]="(family.isActive ? 'common.active' : 'common.inactive') | translate" />
                </ng-template>
              </gl-data-table>
            </section>
          </div>
        }

        @if (activeTab() === 'grades') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'jobMasterData.grades.newTitle' | translate }}</h2>

              <form (ngSubmit)="createGrade()" class="master-data-page__form">
                <pf-dynamic-form [definition]="gradeFormDefinition()" [form]="gradeForm" />

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingGrade()" [disabled]="!gradeFormState.valid()" (pressed)="createGrade()">
                    {{ 'jobMasterData.grades.addButton' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <gl-data-table
                [items]="jobGrades()"
                [columns]="gradeColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'jobMasterData.grades.listTitle' | translate"
                [showFiltersButton]="true"
                [activeFilterSummary]="showInactiveGrades() ? [('common.showInactive' | translate)] : []"
                (clearFilters)="showInactiveGrades.set(false); loadGrades()"
                [rowActions]="gradeRowActions()"
              >
                <ng-template glFilters>
                  <label class="master-data-page__toggle" for="job-grades-show-inactive">
                    <p-checkbox
                      inputId="job-grades-show-inactive"
                      [binary]="true"
                      [ngModel]="showInactiveGrades()"
                      (onChange)="toggleShowInactiveGrades()"
                    />
                    {{ 'common.showInactive' | translate }}
                  </label>
                </ng-template>
                <ng-template glCell="arabicName" let-grade>
                  <span class="gl-rtl-field">{{ grade.arabicName || '—' }}</span>
                </ng-template>
                <ng-template glCell="status" let-grade>
                  <p-tag [severity]="grade.isActive ? 'success' : 'secondary'" [value]="(grade.isActive ? 'common.active' : 'common.inactive') | translate" />
                </ng-template>
              </gl-data-table>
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

  private static readonly FAMILY_FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'arabicName', fieldType: 'text', props: { dir: 'rtl' } },
  ];
  private static readonly GRADE_FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'level', fieldType: 'number', required: true },
    { key: 'arabicName', fieldType: 'text', props: { dir: 'rtl' } },
  ];

  protected readonly familyForm = buildFormGroup({ id: 'job-family', fields: JobMasterDataPage.FAMILY_FIELDS });
  protected readonly familyFormState = trackFormInstanceState(this.familyForm);
  protected readonly gradeForm = buildFormGroup({ id: 'job-grade', fields: JobMasterDataPage.GRADE_FIELDS }, { level: 1 });
  protected readonly gradeFormState = trackFormInstanceState(this.gradeForm);

  protected readonly familyFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'job-family',
      fields: [
        { ...JobMasterDataPage.FAMILY_FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: 'e.g. NURS' } },
        { ...JobMasterDataPage.FAMILY_FIELDS[1], label: this.translate.instant('common.nameEnglish'), props: { placeholder: 'Nursing' } },
        { ...JobMasterDataPage.FAMILY_FIELDS[2], label: this.translate.instant('common.nameArabic'), props: { dir: 'rtl', placeholder: 'التمريض' } },
      ],
    };
  });

  protected readonly gradeFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'job-grade',
      fields: [
        { ...JobMasterDataPage.GRADE_FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: 'e.g. G5' } },
        { ...JobMasterDataPage.GRADE_FIELDS[1], label: this.translate.instant('common.nameEnglish'), props: { placeholder: 'Grade 5' } },
        { ...JobMasterDataPage.GRADE_FIELDS[2], label: this.translate.instant('jobMasterData.grades.level'), props: { placeholder: '5' } },
        { ...JobMasterDataPage.GRADE_FIELDS[3], label: this.translate.instant('common.nameArabic'), props: { dir: 'rtl', placeholder: 'الدرجة الخامسة' } },
      ],
    };
  });

  protected readonly familyColumns = computed<DataTableColumn<JobFamily>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('jobMasterData.columnNameEn'), cell: (row) => row.name },
      { key: 'arabicName', header: this.translate.instant('jobMasterData.columnNameAr') },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly gradeColumns = computed<DataTableColumn<JobGrade>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('jobMasterData.columnNameEn'), cell: (row) => row.name },
      { key: 'level', header: this.translate.instant('jobMasterData.grades.level'), cell: (row) => String(row.level) },
      { key: 'arabicName', header: this.translate.instant('jobMasterData.columnNameAr') },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly familyRowActions = computed<DataTableRowAction<JobFamily>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-ban', label: this.translate.instant('common.deactivate'), visible: (row) => row.isActive, onClick: (row) => this.toggleFamilyActive(row) },
      { icon: 'pi pi-check', label: this.translate.instant('common.activate'), visible: (row) => !row.isActive, onClick: (row) => this.toggleFamilyActive(row) },
    ];
  });

  protected readonly gradeRowActions = computed<DataTableRowAction<JobGrade>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-ban', label: this.translate.instant('common.deactivate'), visible: (row) => row.isActive, onClick: (row) => this.toggleGradeActive(row) },
      { icon: 'pi pi-check', label: this.translate.instant('common.activate'), visible: (row) => !row.isActive, onClick: (row) => this.toggleGradeActive(row) },
    ];
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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

  protected loadFamilies(): void {
    this.jobMasterDataService.listJobFamilies(this.showInactiveFamilies()).subscribe((families) => this.jobFamilies.set(families));
  }

  protected loadGrades(): void {
    this.jobMasterDataService.listJobGrades(this.showInactiveGrades()).subscribe((grades) => this.jobGrades.set(grades));
  }
}
