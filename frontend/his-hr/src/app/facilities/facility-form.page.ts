import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Organization } from '../organizations/organization.models';
import { OrganizationService } from '../organizations/organization.service';
import { FACILITY_TYPES } from './facility.models';
import { FacilityService } from './facility.service';

@Component({
  selector: 'his-hr-facility-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="facility-form">
        <h1>{{ isEditMode() ? 'Edit Facility' : 'New Facility' }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="facility-form__card">
          <div class="facility-form__section-title">Identification</div>

          <div class="facility-form__row">
            @if (!isEditMode()) {
              <label class="facility-form__field">
                Organization <span class="facility-form__required" aria-hidden="true">*</span>
                <select class="facility-form__select" formControlName="organizationId">
                  <option [ngValue]="null">Select organization...</option>
                  @for (org of organizations(); track org.id) {
                    <option [ngValue]="org.id">{{ org.name }}</option>
                  }
                </select>
              </label>
              <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. GLH-MAIN" />
            } @else {
              <gl-input label="Name (English)" formControlName="name" [required]="true" placeholder="GreenLand Main Hospital" />
            }
          </div>

          @if (!isEditMode()) {
            <div class="facility-form__row">
              <gl-input label="Name (English)" formControlName="name" [required]="true" placeholder="GreenLand Main Hospital" />

              <label class="facility-form__field">
                Type <span class="facility-form__required" aria-hidden="true">*</span>
                <select class="facility-form__select" formControlName="type">
                  @for (type of facilityTypes; track type.value) {
                    <option [ngValue]="type.value">{{ type.label }}</option>
                  }
                </select>
              </label>
            </div>
          } @else {
            <div class="facility-form__row">
              <label class="facility-form__field">
                Type <span class="facility-form__required" aria-hidden="true">*</span>
                <select class="facility-form__select" formControlName="type">
                  @for (type of facilityTypes; track type.value) {
                    <option [ngValue]="type.value">{{ type.label }}</option>
                  }
                </select>
              </label>
              <gl-input label="Time Zone" formControlName="timeZone" placeholder="e.g. Asia/Amman" />
            </div>
          }

          <div class="facility-form__row">
            <gl-input label="Name (Arabic)" formControlName="arabicName" dir="rtl" placeholder="مستشفى جرين لاند الرئيسي" />
            @if (isEditMode()) {
              <gl-input label="Country" formControlName="country" placeholder="e.g. JO" />
            }
          </div>

          <div class="facility-form__section-title">Location</div>

          <div class="facility-form__row">
            @if (!isEditMode()) {
              <gl-input label="Country" formControlName="country" placeholder="e.g. JO" />
            }
            <gl-input label="City" formControlName="city" placeholder="e.g. Amman" />
          </div>

          <div class="facility-form__row">
            <gl-input label="Address" formControlName="address" placeholder="Street address" />
            @if (!isEditMode()) {
              <gl-input label="Time Zone" formControlName="timeZone" placeholder="e.g. Asia/Amman" />
            }
          </div>

          <div class="facility-form__actions">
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
  styleUrl: './facility-form.page.scss',
})
export class FacilityFormPage {
  private readonly facilityService = inject(FacilityService);
  private readonly organizationService = inject(OrganizationService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly facilityTypes = FACILITY_TYPES;
  protected readonly organizations = signal<Organization[]>([]);
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);

  private facilityId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    organizationId: [null as string | null, Validators.required],
    code: ['', Validators.required],
    name: ['', Validators.required],
    type: [1, Validators.required],
    arabicName: [''],
    country: [''],
    city: [''],
    address: [''],
    timeZone: [''],
  });

  constructor() {
    this.organizationService.list(null, false, 1, 200).subscribe((page) => this.organizations.set([...page.items]));

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.facilityId = id;
      this.isEditMode.set(true);
      this.form.controls.organizationId.disable();
      this.form.controls.code.disable();

      this.facilityService.getById(id).subscribe((facility) => {
        this.form.patchValue({
          organizationId: facility.organizationId,
          code: facility.code,
          name: facility.name,
          type: this.facilityTypes.find((t) => t.name === facility.type)?.value ?? 1,
          arabicName: facility.arabicName ?? '',
          country: facility.country ?? '',
          city: facility.city ?? '',
          address: facility.address ?? '',
          timeZone: facility.timeZone ?? '',
        });
        this.isActive.set(facility.isActive);
      });
    }
  }

  protected cancel(): void {
    this.router.navigate(['/facilities']);
  }

  protected toggleActive(): void {
    if (!this.facilityId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.facilityService.setActive(this.facilityId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(nextActive ? 'Facility activated.' : 'Facility deactivated.');
        this.togglingActive.set(false);
      },
      error: () => {
        this.toastService.error('Failed to update facility status.');
        this.togglingActive.set(false);
      },
    });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.organizationId === null) {
      return;
    }

    this.saving.set(true);

    const request$: Observable<unknown> = this.isEditMode()
      ? this.facilityService.update({
          id: this.facilityId as string,
          name: value.name,
          type: value.type,
          arabicName: value.arabicName || null,
          country: value.country || null,
          city: value.city || null,
          address: value.address || null,
          timeZone: value.timeZone || null,
        })
      : this.facilityService.create(
          {
            organizationId: value.organizationId,
            code: value.code,
            name: value.name,
            type: value.type,
            arabicName: value.arabicName || null,
            country: value.country || null,
            city: value.city || null,
            address: value.address || null,
            timeZone: value.timeZone || null,
          },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(this.isEditMode() ? 'Facility updated.' : 'Facility created.');
        this.router.navigate(['/facilities']);
      },
      error: () => {
        this.toastService.error('Failed to save facility.');
        this.saving.set(false);
      },
    });
  }
}
