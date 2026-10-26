import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { of, switchMap } from 'rxjs';
import { forkJoin } from 'rxjs';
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
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, DynamicFormComponent, FormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="org-unit-form">
        <h1>{{ 'orgUnits.form.editTitle' | translate }}</h1>

        <form (ngSubmit)="save()" class="org-unit-form__card">
          <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

          <div class="org-unit-form__row">
            @if (parentChangedFromOriginal()) {
              <gl-input
                [label]="'orgUnits.form.parentEffectiveDate' | translate"
                type="date"
                placeholder="YYYY-MM-DD"
                [ngModel]="parentEffectiveDate()"
                (ngModelChange)="parentEffectiveDate.set($event)"
                [ngModelOptions]="{ standalone: true }"
              />
            }
          </div>

          @if (parentHistory().length > 0) {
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

          <div class="org-unit-form__actions">
            <gl-button variant="secondary" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
            <gl-button variant="danger" [loading]="togglingActive()" (pressed)="toggleActive()">
              {{ (isActive() ? 'common.deactivate' : 'common.activate') | translate }}
            </gl-button>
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
  private readonly translate = inject(TranslateService);

  protected readonly orgUnitTypes = computed(() => {
    this.translate.currentLang();
    return ORG_UNIT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`orgUnits.types.${t.translationKey}`) }));
  });
  protected readonly orgUnitTypeOptions = computed<readonly FieldOption[]>(() => this.orgUnitTypes().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly parentOptions = signal<OrgUnit[]>([]);
  protected readonly parentOptionsField = computed<readonly FieldOption[]>(() => this.parentOptions().map((u) => ({ id: u.id, label: u.name })));
  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly costCenterOptionsField = computed<readonly FieldOption[]>(() => this.costCenters().map((c) => ({ id: c.id, label: c.name })));
  protected readonly employees = signal<Employee[]>([]);
  protected readonly headEmployeeId = signal<string | null>(null);
  protected readonly parentHistory = signal<OrgUnitParentHistoryEntry[]>([]);
  protected readonly parentEffectiveDate = signal('');
  protected readonly saving = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);
  protected readonly savingHead = signal(false);

  private orgUnitId!: string;
  private facilityId: string | null = null;
  private originalParentId: string | null = null;

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'name', fieldType: 'text', required: true },
    { key: 'type', fieldType: 'select', required: true },
    { key: 'arabicName', fieldType: 'text', props: { dir: 'rtl' } },
    { key: 'costCenterId', fieldType: 'select' },
    { key: 'parentId', fieldType: 'select' },
  ];

  protected readonly form = buildFormGroup({ id: 'org-unit-form', fields: OrgUnitFormPage.FIELDS }, { type: '5' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'org-unit-form',
      fields: [
        { ...OrgUnitFormPage.FIELDS[0], label: this.translate.instant('common.nameEnglish'), props: { placeholder: 'ICU Ward' } },
        { ...OrgUnitFormPage.FIELDS[1], label: this.translate.instant('common.type'), props: { options: this.orgUnitTypeOptions() } },
        { ...OrgUnitFormPage.FIELDS[2], label: this.translate.instant('common.nameArabic'), props: { dir: 'rtl', placeholder: 'وحدة العناية المركزة' } },
        { ...OrgUnitFormPage.FIELDS[3], label: this.translate.instant('orgUnits.form.costCenter'), props: { options: this.costCenterOptionsField(), showClear: true, placeholder: this.translate.instant('orgUnits.form.noCostCenter') } },
        { ...OrgUnitFormPage.FIELDS[4], label: this.translate.instant('orgUnits.form.parent'), props: { options: this.parentOptionsField(), showClear: true, placeholder: this.translate.instant('orgUnits.form.noParent') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.orgUnitId = this.route.snapshot.paramMap.get('id') as string;

    this.orgUnitService.getById(this.orgUnitId).subscribe((unit) => {
      this.facilityId = unit.facilityId;
      this.originalParentId = unit.parentId;

      this.form.patchValue({
        name: unit.name,
        arabicName: unit.arabicName ?? '',
        type: String(ORG_UNIT_TYPES.find((t) => t.name === unit.type)?.value ?? 5),
        parentId: unit.parentId,
        costCenterId: unit.costCenterId,
      });
      this.isActive.set(unit.isActive);
      this.headEmployeeId.set(unit.headEmployeeId);

      this.loadFacilityScopedOptions(unit.facilityId, unit.id);
      this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
      this.orgUnitService.listParentHistory(unit.id).subscribe((history) => this.parentHistory.set([...history]));
    });
  }

  protected parentChangedFromOriginal(): boolean {
    return this.form.controls['parentId'].value !== this.originalParentId;
  }

  protected cancel(): void {
    this.router.navigate(['/org-units'], { queryParams: { facilityId: this.facilityId } });
  }

  protected toggleActive(): void {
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
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    const parentChanged = value.parentId !== this.originalParentId;
    this.saving.set(true);

    this.orgUnitService
      .update({
        id: this.orgUnitId,
        name: value.name,
        type: Number(value.type),
        costCenterId: value.costCenterId,
        arabicName: value.arabicName || null,
      })
      .pipe(
        switchMap(() =>
          parentChanged ? this.orgUnitService.move(this.orgUnitId, value.parentId, this.parentEffectiveDate() || null) : of(undefined),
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
