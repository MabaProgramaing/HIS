import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { forkJoin, of, switchMap } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { CostCenter } from '../cost-centers/cost-center.models';
import { CostCenterService } from '../cost-centers/cost-center.service';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { ORG_UNIT_TYPES, OrgUnit, OrgUnitParentHistoryEntry } from './org-unit.models';
import { OrgUnitService } from './org-unit.service';

@Component({
  selector: 'his-hr-org-unit-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="org-unit-form">
        <h1>{{ (isEditMode() ? 'orgUnits.form.editTitle' : 'orgUnits.form.newTitle') | translate }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="org-unit-form__card">
          <div class="org-unit-form__row">
            @if (!isEditMode()) {
              <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" placeholder="e.g. ICU" />
            }
            <gl-input [label]="'common.nameEnglish' | translate" formControlName="name" [required]="true" placeholder="ICU Ward" />
          </div>

          <div class="org-unit-form__row">
            <gl-input [label]="'common.nameArabic' | translate" formControlName="arabicName" dir="rtl" placeholder="وحدة العناية المركزة" />

            <label class="org-unit-form__field" for="org-unit-type">
              {{ 'common.type' | translate }} <span class="org-unit-form__required" aria-hidden="true">*</span>

              <p-select
                inputId="org-unit-type"
                formControlName="type"
                [options]="orgUnitTypes()"
                optionLabel="label"
                optionValue="value"
                fluid
              />
            </label>
          </div>

          <div class="org-unit-form__row">
            <label class="org-unit-form__field" for="org-unit-parent">
              {{ 'orgUnits.form.parent' | translate }}

              <p-select
                inputId="org-unit-parent"
                formControlName="parentId"
                [options]="parentOptions()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'orgUnits.form.noParent' | translate"
                [showClear]="true"
                fluid
              />
            </label>

            @if (isEditMode() && parentChangedFromOriginal()) {
              <gl-input
                [label]="'orgUnits.form.parentEffectiveDate' | translate"
                type="date"
                placeholder="YYYY-MM-DD"
                [ngModel]="parentEffectiveDate()"
                (ngModelChange)="parentEffectiveDate.set($event)"
                [ngModelOptions]="{ standalone: true }"
              />
            }

            <label class="org-unit-form__field" for="org-unit-cost-center">
              {{ 'orgUnits.form.costCenter' | translate }}

              <p-select
                inputId="org-unit-cost-center"
                formControlName="costCenterId"
                [options]="costCenters()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'orgUnits.form.noCostCenter' | translate"
                [showClear]="true"
                fluid
              />
            </label>
          </div>

          @if (isEditMode() && parentHistory().length > 0) {
            <div class="org-unit-form__row">
              <div class="org-unit-form__field">
                <span>{{ 'orgUnits.form.parentHistoryTitle' | translate }}</span>
                <ul>
                  @for (entry of parentHistory(); track entry.id) {
                    <li>{{ entry.effectiveFrom }}: {{ entry.parentName ?? ('orgUnits.form.noParent' | translate) }}</li>
                  }
                </ul>
              </div>
            </div>
          }

          @if (isEditMode()) {
            <div class="org-unit-form__row">
              <label class="org-unit-form__field" for="org-unit-head">
                {{ 'orgUnits.form.head' | translate }}

                <p-select
                  inputId="org-unit-head"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [ngModel]="headEmployeeId()"
                  (ngModelChange)="headEmployeeId.set($event)"
                  [ngModelOptions]="{ standalone: true }"
                  [placeholder]="'orgUnits.form.noHead' | translate"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>
              <div class="org-unit-form__field">
                <gl-button variant="secondary" [loading]="savingHead()" (pressed)="saveHead()">{{ 'orgUnits.form.saveHead' | translate }}</gl-button>
              </div>
            </div>
          }

          <div class="org-unit-form__actions">
            <gl-button variant="secondary" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
            @if (isEditMode()) {
              <gl-button variant="danger" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ (isActive() ? 'common.deactivate' : 'common.activate') | translate }}
              </gl-button>
            }
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">{{ 'common.save' | translate }}</gl-button>
          </div>
        </form>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './org-unit-form.page.scss',
})
export class OrgUnitFormPage {
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly costCenterService = inject(CostCenterService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly orgUnitTypes = computed(() => {
    this.translate.currentLang();
    return ORG_UNIT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`orgUnits.types.${t.translationKey}`) }));
  });
  protected readonly parentOptions = signal<OrgUnit[]>([]);
  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly headEmployeeId = signal<string | null>(null);
  protected readonly parentHistory = signal<OrgUnitParentHistoryEntry[]>([]);
  protected readonly parentEffectiveDate = signal('');
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);
  protected readonly savingHead = signal(false);

  private orgUnitId: string | null = null;
  private facilityId: string | null = null;
  private originalParentId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
    type: [5, Validators.required],
    parentId: [null as string | null],
    costCenterId: [null as string | null],
  });

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');
    const facilityIdParam = this.route.snapshot.queryParamMap.get('facilityId');

    if (id) {
      this.orgUnitId = id;
      this.isEditMode.set(true);
      this.form.controls.code.disable();

      this.orgUnitService.getById(id).subscribe((unit) => {
        this.facilityId = unit.facilityId;
        this.originalParentId = unit.parentId;

        this.form.patchValue({
          code: unit.code,
          name: unit.name,
          arabicName: unit.arabicName ?? '',
          type: ORG_UNIT_TYPES.find((t) => t.name === unit.type)?.value ?? 5,
          parentId: unit.parentId,
          costCenterId: unit.costCenterId,
        });
        this.isActive.set(unit.isActive);
        this.headEmployeeId.set(unit.headEmployeeId);

        this.loadFacilityScopedOptions(unit.facilityId, unit.id);
        this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
        this.orgUnitService.listParentHistory(unit.id).subscribe((history) => this.parentHistory.set([...history]));
      });
    } else if (facilityIdParam) {
      this.facilityId = facilityIdParam;
      this.loadFacilityScopedOptions(facilityIdParam, null);
    } else {
      this.toastService.error(this.translate.instant('orgUnits.toast.facilityRequired'));
      this.router.navigate(['/org-units']);
    }
  }

  protected parentChangedFromOriginal(): boolean {
    return this.form.controls.parentId.value !== this.originalParentId;
  }

  protected cancel(): void {
    this.router.navigate(['/org-units'], { queryParams: { facilityId: this.facilityId } });
  }

  protected toggleActive(): void {
    if (!this.orgUnitId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.orgUnitService.setActive(this.orgUnitId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(this.translate.instant(nextActive ? 'orgUnits.toast.activated' : 'orgUnits.toast.deactivated'));
        this.togglingActive.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('orgUnits.toast.updateStatusFailed'));
        this.togglingActive.set(false);
      },
    });
  }

  protected saveHead(): void {
    if (!this.orgUnitId) {
      return;
    }

    this.savingHead.set(true);

    this.orgUnitService.setHead(this.orgUnitId, this.headEmployeeId()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('orgUnits.toast.headUpdated'));
        this.savingHead.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('orgUnits.toast.headUpdateFailed'));
        this.savingHead.set(false);
      },
    });
  }

  protected save(): void {
    if (this.form.invalid || !this.facilityId) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);

    if (this.isEditMode()) {
      const parentChanged = value.parentId !== this.originalParentId;

      this.orgUnitService
        .update({
          id: this.orgUnitId as string,
          name: value.name,
          type: value.type,
          costCenterId: value.costCenterId,
          arabicName: value.arabicName || null,
        })
        .pipe(
          switchMap(() =>
            parentChanged
              ? this.orgUnitService.move(this.orgUnitId as string, value.parentId, this.parentEffectiveDate() || null)
              : of(undefined),
          ),
        )
        .subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('orgUnits.toast.updated'));
            this.router.navigate(['/org-units'], { queryParams: { facilityId: this.facilityId } });
          },
          error: () => {
            this.toastService.error(this.translate.instant('orgUnits.toast.saveFailed'));
            this.saving.set(false);
          },
        });

      return;
    }

    this.orgUnitService
      .create(
        {
          facilityId: this.facilityId,
          code: value.code,
          name: value.name,
          type: value.type,
          parentId: value.parentId,
          costCenterId: value.costCenterId,
          arabicName: value.arabicName || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('orgUnits.toast.created'));
          this.router.navigate(['/org-units'], { queryParams: { facilityId: this.facilityId } });
        },
        error: () => {
          this.toastService.error(this.translate.instant('orgUnits.toast.saveFailed'));
          this.saving.set(false);
        },
      });
  }

  private loadFacilityScopedOptions(facilityId: string, excludeId: string | null): void {
    forkJoin({
      units: this.orgUnitService.list(facilityId, null, false, 1, 500),
      costCenters: this.costCenterService.list(facilityId, null, false, 1, 200),
    }).subscribe(({ units, costCenters }) => {
      this.parentOptions.set(units.items.filter((u) => u.id !== excludeId));
      this.costCenters.set([...costCenters.items]);
    });
  }
}
