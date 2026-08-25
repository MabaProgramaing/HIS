import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { forkJoin, of, switchMap } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { CostCenter } from '../cost-centers/cost-center.models';
import { CostCenterService } from '../cost-centers/cost-center.service';
import { ORG_UNIT_TYPES, OrgUnit } from './org-unit.models';
import { OrgUnitService } from './org-unit.service';

@Component({
  selector: 'his-hr-org-unit-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="org-unit-form">
        <h1>{{ isEditMode() ? 'Edit Org Unit' : 'New Org Unit' }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="org-unit-form__card">
          <div class="org-unit-form__row">
            @if (!isEditMode()) {
              <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. ICU" />
            }
            <gl-input label="Name (English)" formControlName="name" [required]="true" placeholder="ICU Ward" />
          </div>

          <div class="org-unit-form__row">
            <gl-input label="Name (Arabic)" formControlName="arabicName" dir="rtl" placeholder="وحدة العناية المركزة" />

            <label class="org-unit-form__field" for="org-unit-type">
              Type <span class="org-unit-form__required" aria-hidden="true">*</span>
              
                <p-select
                inputId="org-unit-type"
                formControlName="type"
                [options]="orgUnitTypes"
                optionLabel="label"
                optionValue="value"
                fluid
              />
            </label>
          </div>

          <div class="org-unit-form__row">
            <label class="org-unit-form__field" for="org-unit-parent">
              Parent
              
                <p-select
                inputId="org-unit-parent"
                formControlName="parentId"
                [options]="parentOptions()"
                optionLabel="name"
                optionValue="id"
                placeholder="— (root, no parent)"
                [showClear]="true"
                fluid
              />
            </label>

            <label class="org-unit-form__field" for="org-unit-cost-center">
              Cost Center
              
                <p-select
                inputId="org-unit-cost-center"
                formControlName="costCenterId"
                [options]="costCenters()"
                optionLabel="name"
                optionValue="id"
                placeholder="— (none)"
                [showClear]="true"
                fluid
              />
            </label>
          </div>

          <div class="org-unit-form__actions">
            <gl-button variant="secondary" (pressed)="cancel()">Cancel</gl-button>
            @if (isEditMode()) {
              <gl-button variant="danger" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ isActive() ? 'Deactivate' : 'Activate' }}
              </gl-button>
            }
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">Save</gl-button>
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
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly orgUnitTypes = [...ORG_UNIT_TYPES];
  protected readonly parentOptions = signal<OrgUnit[]>([]);
  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);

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
          type: this.orgUnitTypes.find((t) => t.name === unit.type)?.value ?? 5,
          parentId: unit.parentId,
          costCenterId: unit.costCenterId,
        });
        this.isActive.set(unit.isActive);

        this.loadFacilityScopedOptions(unit.facilityId, unit.id);
      });
    } else if (facilityIdParam) {
      this.facilityId = facilityIdParam;
      this.loadFacilityScopedOptions(facilityIdParam, null);
    } else {
      this.toastService.error('A facility must be selected before creating an org unit.');
      this.router.navigate(['/org-units']);
    }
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
        this.toastService.success(nextActive ? 'Org unit activated.' : 'Org unit deactivated.');
        this.togglingActive.set(false);
      },
      error: () => {
        this.toastService.error('Failed to update org unit status.');
        this.togglingActive.set(false);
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
        .pipe(switchMap(() => (parentChanged ? this.orgUnitService.move(this.orgUnitId as string, value.parentId) : of(undefined))))
        .subscribe({
          next: () => {
            this.toastService.success('Org unit updated.');
            this.router.navigate(['/org-units'], { queryParams: { facilityId: this.facilityId } });
          },
          error: () => {
            this.toastService.error('Failed to save org unit.');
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
          this.toastService.success('Org unit created.');
          this.router.navigate(['/org-units'], { queryParams: { facilityId: this.facilityId } });
        },
        error: () => {
          this.toastService.error('Failed to save org unit.');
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
