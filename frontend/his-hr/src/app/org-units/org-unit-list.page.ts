import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, FormDialogComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { CostCenter } from '../cost-centers/cost-center.models';
import { CostCenterService } from '../cost-centers/cost-center.service';
import { ORG_UNIT_TYPES, OrgUnit } from './org-unit.models';
import { OrgUnitService } from './org-unit.service';

const PAGE_SIZE = 50;

@Component({
  selector: 'his-hr-org-unit-list-page',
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

      <div class="org-unit-list">
        <header class="org-unit-list__header">
          <h1>{{ 'orgUnits.list.title' | translate }}</h1>
          <gl-button [disabled]="!facilityId()" (pressed)="openCreate()">
            {{ 'orgUnits.list.new' | translate }}
          </gl-button>
        </header>

        <div class="org-unit-list__filters">
          <label class="org-unit-list__field" for="org-unit-facility-filter">
            {{ 'common.facility' | translate }} <span class="org-unit-list__required" aria-hidden="true">*</span>
            <p-select
              inputId="org-unit-facility-filter"
              [options]="facilities()"
              optionLabel="name"
              optionValue="id"
              [ngModel]="facilityId()"
              (ngModelChange)="onFacilityChange($event)"
              [placeholder]="'orgUnits.list.selectFacility' | translate"
              fluid
            />
          </label>

          @if (facilityId()) {
            <gl-input
              [label]="'common.search' | translate"
              [placeholder]="'orgUnits.list.searchPlaceholder' | translate"
              [ngModel]="search()"
              (ngModelChange)="onSearchChange($event)"
            />
          }
        </div>

        @if (!facilityId()) {
          <p class="org-unit-list__hint">{{ 'orgUnits.list.hint' | translate }}</p>
        } @else {
          <p-table [value]="orgUnits()" [loading]="loading()" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'common.code' | translate }}</th>
                <th>{{ 'common.name' | translate }}</th>
                <th>{{ 'common.type' | translate }}</th>
                <th>{{ 'orgUnits.list.parent' | translate }}</th>
                <th>{{ 'orgUnits.list.costCenter' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-unit>
              <tr (click)="edit(unit)" class="org-unit-list__row">
                <td class="org-unit-list__code">{{ unit.code }}</td>
                <td>{{ unit.name }}</td>
                <td>{{ orgUnitTypeLabel(unit.type) }}</td>
                <td>{{ unit.parentName || ('orgUnits.list.rootPlaceholder' | translate) }}</td>
                <td>{{ unit.costCenterName || '—' }}</td>
                <td>
                  <p-tag
                    [severity]="unit.isActive ? 'success' : 'secondary'"
                    [value]="(unit.isActive ? 'common.active' : 'common.inactive') | translate"
                  />
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr><td colspan="6" class="org-unit-list__loading">{{ 'orgUnits.list.noResults' | translate }}</td></tr>
            </ng-template>
          </p-table>
        }
      </div>

      <gl-form-dialog
        [visible]="showDialog()"
        (visibleChange)="showDialog.set($event)"
        [header]="'orgUnits.form.newTitle' | translate"
        [saving]="saving()"
        [saveDisabled]="form.invalid"
        [saveLabel]="'common.save' | translate"
        [cancelLabel]="'common.cancel' | translate"
        (save)="save()"
        (cancel)="showDialog.set(false)"
      >
        <form [formGroup]="form" class="org-unit-list__dialog-form">
          <div class="org-unit-list__dialog-row">
            <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" placeholder="e.g. ICU" />
            <gl-input [label]="'common.nameEnglish' | translate" formControlName="name" [required]="true" placeholder="ICU Ward" />
          </div>

          <div class="org-unit-list__dialog-row">
            <gl-input [label]="'common.nameArabic' | translate" formControlName="arabicName" dir="rtl" placeholder="وحدة العناية المركزة" />

            <label class="org-unit-list__field" for="org-unit-dialog-type">
              {{ 'common.type' | translate }} <span class="org-unit-list__required" aria-hidden="true">*</span>
              <p-select inputId="org-unit-dialog-type" formControlName="type" [options]="orgUnitTypes()" optionLabel="label" optionValue="value" fluid />
            </label>
          </div>

          <div class="org-unit-list__dialog-row">
            <label class="org-unit-list__field" for="org-unit-dialog-parent">
              {{ 'orgUnits.form.parent' | translate }}
              <p-select
                inputId="org-unit-dialog-parent"
                formControlName="parentId"
                [options]="dialogParentOptions()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'orgUnits.form.noParent' | translate"
                [showClear]="true"
                fluid
              />
            </label>

            <label class="org-unit-list__field" for="org-unit-dialog-cost-center">
              {{ 'orgUnits.form.costCenter' | translate }}
              <p-select
                inputId="org-unit-dialog-cost-center"
                formControlName="costCenterId"
                [options]="dialogCostCenters()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'orgUnits.form.noCostCenter' | translate"
                [showClear]="true"
                fluid
              />
            </label>
          </div>
        </form>
      </gl-form-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './org-unit-list.page.scss',
})
export class OrgUnitListPage {
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly facilityService = inject(FacilityService);
  private readonly costCenterService = inject(CostCenterService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly orgUnitTypes = computed(() => {
    this.translate.currentLang();
    return ORG_UNIT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`orgUnits.types.${t.translationKey}`) }));
  });
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly search = signal('');
  protected readonly loading = signal(false);

  protected readonly showDialog = signal(false);
  protected readonly saving = signal(false);
  protected readonly dialogParentOptions = signal<OrgUnit[]>([]);
  protected readonly dialogCostCenters = signal<CostCenter[]>([]);

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
    type: [5, Validators.required],
    parentId: [null as string | null],
    costCenterId: [null as string | null],
  });

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));

    // Kept in the URL so returning from the edit page (or a page refresh) doesn't force
    // re-picking the facility every time.
    const initialFacilityId = this.route.snapshot.queryParamMap.get('facilityId');

    if (initialFacilityId) {
      this.facilityId.set(initialFacilityId);
      this.load();
    }
  }

  protected onFacilityChange(value: string | null): void {
    this.facilityId.set(value);
    this.search.set('');
    this.router.navigate([], { relativeTo: this.route, queryParams: { facilityId: value }, replaceUrl: true });

    if (value) {
      this.load();
    } else {
      this.orgUnits.set([]);
    }
  }

  protected openCreate(): void {
    const facilityId = this.facilityId();

    if (!facilityId) {
      return;
    }

    this.form.reset({ code: '', name: '', arabicName: '', type: 5, parentId: null, costCenterId: null });

    this.orgUnitService.list(facilityId, null, false, 1, 500).subscribe((page) => this.dialogParentOptions.set([...page.items]));
    this.costCenterService.list(facilityId, null, false, 1, 200).subscribe((page) => this.dialogCostCenters.set([...page.items]));

    this.showDialog.set(true);
  }

  protected save(): void {
    const facilityId = this.facilityId();

    if (this.form.invalid || !facilityId) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);

    this.orgUnitService
      .create(
        {
          facilityId,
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
          this.saving.set(false);
          this.showDialog.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('orgUnits.toast.saveFailed'));
          this.saving.set(false);
        },
      });
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(), 300);
  }

  protected edit(unit: OrgUnit): void {
    this.router.navigate(['/org-units', unit.id]);
  }

  protected orgUnitTypeLabel(typeName: string): string {
    const type = ORG_UNIT_TYPES.find((t) => t.name === typeName);
    return type ? this.translate.instant(`orgUnits.types.${type.translationKey}`) : typeName;
  }

  private load(): void {
    const facilityId = this.facilityId();

    if (!facilityId) {
      return;
    }

    this.loading.set(true);

    this.orgUnitService.list(facilityId, this.search() || null, false, 1, PAGE_SIZE).subscribe({
      next: (page) => {
        this.orgUnits.set([...page.items]);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('orgUnits.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
