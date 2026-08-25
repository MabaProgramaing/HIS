import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { CostCenterService } from './cost-center.service';

@Component({
  selector: 'his-hr-cost-center-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="cost-center-form">
        <h1>{{ isEditMode() ? 'Edit Cost Center' : 'New Cost Center' }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="cost-center-form__card">
          <div class="cost-center-form__row">
            @if (!isEditMode()) {
              <label class="cost-center-form__field" for="cost-center-facility">
                Facility <span class="cost-center-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="cost-center-facility"
                  formControlName="facilityId"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="Select facility..."
                  fluid
                />
              </label>
              <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. CC-ICU" />
            }
          </div>

          <div class="cost-center-form__row">
            <gl-input label="Name (English)" formControlName="name" [required]="true" placeholder="ICU Cost Center" />
            <gl-input label="Name (Arabic)" formControlName="arabicName" dir="rtl" placeholder="مركز تكلفة العناية المركزة" />
          </div>

          <div class="cost-center-form__actions">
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
  styleUrl: './cost-center-form.page.scss',
})
export class CostCenterFormPage {
  private readonly costCenterService = inject(CostCenterService);
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);

  private costCenterId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null, Validators.required],
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
  });

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.costCenterId = id;
      this.isEditMode.set(true);
      this.form.controls.facilityId.disable();
      this.form.controls.code.disable();

      this.costCenterService.getById(id).subscribe((costCenter) => {
        this.form.patchValue({
          facilityId: costCenter.facilityId,
          code: costCenter.code,
          name: costCenter.name,
          arabicName: costCenter.arabicName ?? '',
        });
        this.isActive.set(costCenter.isActive);
      });
    }
  }

  protected cancel(): void {
    this.router.navigate(['/cost-centers']);
  }

  protected toggleActive(): void {
    if (!this.costCenterId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.costCenterService.setActive(this.costCenterId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(nextActive ? 'Cost center activated.' : 'Cost center deactivated.');
        this.togglingActive.set(false);
      },
      error: () => {
        this.toastService.error('Failed to update cost center status.');
        this.togglingActive.set(false);
      },
    });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.facilityId === null) {
      return;
    }

    this.saving.set(true);

    const request$: Observable<unknown> = this.isEditMode()
      ? this.costCenterService.update({
          id: this.costCenterId as string,
          name: value.name,
          arabicName: value.arabicName || null,
        })
      : this.costCenterService.create(
          {
            facilityId: value.facilityId,
            code: value.code,
            name: value.name,
            arabicName: value.arabicName || null,
          },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(this.isEditMode() ? 'Cost center updated.' : 'Cost center created.');
        this.router.navigate(['/cost-centers']);
      },
      error: () => {
        this.toastService.error('Failed to save cost center.');
        this.saving.set(false);
      },
    });
  }
}
