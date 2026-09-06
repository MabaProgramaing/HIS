import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, FormDialogComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { Job } from '../jobs/job.models';
import { JobService } from '../jobs/job.service';
import { WorkforceEstablishment } from './workforce-establishment.models';
import { WorkforceEstablishmentService } from './workforce-establishment.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-workforce-establishment-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    FormDialogComponent,
    FormsModule,
    ReactiveFormsModule,
    SelectModule,
    TableModule,
    TagModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="we-list">
        <header class="we-list__header">
          <h1>{{ 'workforceEstablishments.list.title' | translate }}</h1>
          <gl-button (pressed)="openCreate()">{{ 'workforceEstablishments.list.new' | translate }}</gl-button>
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
            <tr (click)="openEdit(we)" class="we-list__row">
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

      <gl-form-dialog
        [visible]="showDialog()"
        (visibleChange)="showDialog.set($event)"
        [header]="(isEditMode() ? 'workforceEstablishments.form.editTitle' : 'workforceEstablishments.form.newTitle') | translate"
        [saving]="saving()"
        [saveDisabled]="form.invalid"
        [saveLabel]="'common.save' | translate"
        [cancelLabel]="'common.cancel' | translate"
        (save)="save()"
        (cancelled)="showDialog.set(false)"
      >
        <form [formGroup]="form" class="we-list__dialog-form">
          @if (isEditMode()) {
            <div class="we-list__dialog-status">
              <p-tag [severity]="isActive() ? 'success' : 'secondary'" [value]="(isActive() ? 'common.active' : 'common.inactive') | translate" />
              <gl-button variant="ghost" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ (isActive() ? 'common.deactivate' : 'common.activate') | translate }}
              </gl-button>
            </div>
          }

          @if (!isEditMode()) {
            <div class="we-list__dialog-row">
              <label class="we-list__field" for="we-dlg-facilityId">
                {{ 'common.facility' | translate }} <span class="we-list__required" aria-hidden="true">*</span>
                <p-select
                  inputId="we-dlg-facilityId"
                  formControlName="facilityId"
                  [options]="dialogFacilities()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'workforceEstablishments.form.selectFacility' | translate"
                  fluid
                />
              </label>

              <label class="we-list__field" for="we-dlg-orgUnitId">
                {{ 'workforceEstablishments.form.orgUnit' | translate }} <span class="we-list__required" aria-hidden="true">*</span>
                <p-select
                  inputId="we-dlg-orgUnitId"
                  formControlName="orgUnitId"
                  [options]="dialogOrgUnits()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'workforceEstablishments.form.selectOrgUnit' | translate"
                  fluid
                />
              </label>
            </div>

            <label class="we-list__field" for="we-dlg-jobId">
              {{ 'workforceEstablishments.form.job' | translate }} <span class="we-list__required" aria-hidden="true">*</span>
              <p-select
                inputId="we-dlg-jobId"
                formControlName="jobId"
                [options]="jobs()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'workforceEstablishments.form.selectJob' | translate"
                fluid
              />
            </label>
          }

          <div class="we-list__dialog-row">
            <gl-input [label]="'workforceEstablishments.form.approvedHeadcount' | translate" formControlName="approvedHeadcount" type="number" [required]="true" />
            <gl-input [label]="'workforceEstablishments.form.budgetedSalaryTotal' | translate" formControlName="budgetedSalaryTotal" type="number" />
          </div>

          <div class="we-list__dialog-row">
            <gl-input type="date" [label]="'workforceEstablishments.form.effectiveFrom' | translate" formControlName="effectiveFrom" [required]="true" placeholder="YYYY-MM-DD" />
            <gl-input type="date" [label]="'workforceEstablishments.form.effectiveTo' | translate" formControlName="effectiveTo" placeholder="YYYY-MM-DD (optional)" />
          </div>
        </form>
      </gl-form-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './workforce-establishment-list.page.scss',
})
export class WorkforceEstablishmentListPage {
  private readonly weService = inject(WorkforceEstablishmentService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly jobService = inject(JobService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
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

  protected readonly showDialog = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);
  protected readonly saving = signal(false);

  protected readonly dialogFacilities = signal<Facility[]>([]);
  protected readonly dialogOrgUnits = signal<OrgUnit[]>([]);
  protected readonly jobs = signal<Job[]>([]);

  private editingId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null, Validators.required],
    orgUnitId: [null as string | null, Validators.required],
    jobId: [null as string | null, Validators.required],
    approvedHeadcount: [1, [Validators.required, Validators.min(0)]],
    budgetedSalaryTotal: [null as number | null],
    effectiveFrom: ['', Validators.required],
    effectiveTo: [''],
  });

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => {
      this.facilities.set([...page.items]);
      this.dialogFacilities.set([...page.items]);
    });
    this.jobService.list(null, null, false, 1, 200).subscribe((page) => this.jobs.set([...page.items]));

    this.form.controls.facilityId.valueChanges.subscribe((facilityId) => this.onDialogFacilityChange(facilityId));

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

  private onDialogFacilityChange(facilityId: string | null): void {
    this.form.controls.orgUnitId.setValue(null);
    this.dialogOrgUnits.set([]);

    if (facilityId) {
      this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.dialogOrgUnits.set([...page.items]));
    }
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

  protected openCreate(): void {
    this.editingId = null;
    this.isEditMode.set(false);
    this.dialogOrgUnits.set([]);
    this.form.reset({ facilityId: null, orgUnitId: null, jobId: null, approvedHeadcount: 1, budgetedSalaryTotal: null, effectiveFrom: '', effectiveTo: '' });
    this.form.controls.facilityId.enable();
    this.form.controls.orgUnitId.enable();
    this.form.controls.jobId.enable();
    this.showDialog.set(true);
  }

  protected openEdit(we: WorkforceEstablishment): void {
    this.editingId = we.id;
    this.isEditMode.set(true);
    this.isActive.set(we.isActive);
    this.form.reset({
      facilityId: we.facilityId,
      orgUnitId: we.orgUnitId,
      jobId: we.jobId,
      approvedHeadcount: we.approvedHeadcount,
      budgetedSalaryTotal: we.budgetedSalaryTotal,
      effectiveFrom: we.effectiveFrom,
      effectiveTo: we.effectiveTo ?? '',
    });
    this.form.controls.facilityId.disable();
    this.form.controls.orgUnitId.disable();
    this.form.controls.jobId.disable();
    this.showDialog.set(true);
  }

  protected toggleActive(): void {
    if (!this.editingId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.weService.setActive(this.editingId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(this.translate.instant(nextActive ? 'workforceEstablishments.toast.activated' : 'workforceEstablishments.toast.deactivated'));
        this.togglingActive.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('workforceEstablishments.toast.updateStatusFailed'));
        this.togglingActive.set(false);
      },
    });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);

    if (this.isEditMode()) {
      this.weService
        .update({
          id: this.editingId as string,
          approvedHeadcount: value.approvedHeadcount,
          budgetedSalaryTotal: value.budgetedSalaryTotal,
          effectiveFrom: value.effectiveFrom,
          effectiveTo: value.effectiveTo || null,
        })
        .subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('workforceEstablishments.toast.updated'));
            this.saving.set(false);
            this.showDialog.set(false);
            this.load();
          },
          error: () => {
            this.toastService.error(this.translate.instant('workforceEstablishments.toast.saveFailed'));
            this.saving.set(false);
          },
        });
      return;
    }

    if (value.facilityId === null || value.orgUnitId === null || value.jobId === null) {
      return;
    }

    this.weService
      .create(
        {
          facilityId: value.facilityId,
          orgUnitId: value.orgUnitId,
          jobId: value.jobId,
          approvedHeadcount: value.approvedHeadcount,
          budgetedSalaryTotal: value.budgetedSalaryTotal,
          effectiveFrom: value.effectiveFrom,
          effectiveTo: value.effectiveTo || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('workforceEstablishments.toast.created'));
          this.saving.set(false);
          this.showDialog.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('workforceEstablishments.toast.saveFailed'));
          this.saving.set(false);
        },
      });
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
