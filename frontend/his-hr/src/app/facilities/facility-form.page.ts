import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { FACILITY_TYPES } from './facility.models';
import { FacilityService } from './facility.service';

@Component({
  selector: 'his-hr-facility-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="facility-form">
        <h1>{{ 'facilities.form.editTitle' | translate }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="facility-form__card">
          <div class="facility-form__row">
            <gl-input [label]="'common.nameEnglish' | translate" formControlName="name" [required]="true" placeholder="GreenLand Main Hospital" />

            <label class="facility-form__field" for="facility-type-edit">
              {{ 'common.type' | translate }} <span class="facility-form__required" aria-hidden="true">*</span>
              <p-select inputId="facility-type-edit" formControlName="type" [options]="facilityTypes()" optionLabel="label" optionValue="value" fluid />
            </label>
          </div>

          <div class="facility-form__row">
            <gl-input [label]="'common.nameArabic' | translate" formControlName="arabicName" dir="rtl" placeholder="مستشفى جرين لاند الرئيسي" />
            <gl-input [label]="'common.country' | translate" formControlName="country" placeholder="e.g. JO" />
          </div>

          <div class="facility-form__row">
            <gl-input [label]="'common.city' | translate" formControlName="city" placeholder="e.g. Ramallah" />
            <gl-input [label]="'common.address' | translate" formControlName="address" placeholder="Street address" />
          </div>

          <div class="facility-form__row">
            <gl-input [label]="'common.timeZone' | translate" formControlName="timeZone" placeholder="e.g. Asia/Hebron" />
            <gl-input [label]="'common.currency' | translate" formControlName="currency" placeholder="e.g. USD" />
          </div>

          <div class="facility-form__actions">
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
  styleUrl: './facility-form.page.scss',
})
export class FacilityFormPage {
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly facilityTypes = computed(() => {
    this.translate.currentLang();
    return FACILITY_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`facilities.types.${t.translationKey}`) }));
  });
  protected readonly saving = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);

  private readonly facilityId: string;

  protected readonly form = this.formBuilder.nonNullable.group({
    name: ['', Validators.required],
    type: [1, Validators.required],
    arabicName: [''],
    country: [''],
    city: [''],
    address: [''],
    timeZone: [''],
    currency: [''],
  });

  constructor() {
    this.facilityId = this.route.snapshot.paramMap.get('id') as string;

    this.facilityService.getById(this.facilityId).subscribe((facility) => {
      this.form.patchValue({
        name: facility.name,
        type: FACILITY_TYPES.find((t) => t.name === facility.type)?.value ?? 1,
        arabicName: facility.arabicName ?? '',
        country: facility.country ?? '',
        city: facility.city ?? '',
        address: facility.address ?? '',
        timeZone: facility.timeZone ?? '',
        currency: facility.currency ?? '',
      });
      this.isActive.set(facility.isActive);
    });
  }

  protected cancel(): void {
    this.router.navigate(['/facilities']);
  }

  protected toggleActive(): void {
    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.facilityService.setActive(this.facilityId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(this.translate.instant(nextActive ? 'facilities.toast.activated' : 'facilities.toast.deactivated'));
        this.togglingActive.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('facilities.toast.updateStatusFailed'));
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

    this.facilityService
      .update({
        id: this.facilityId,
        name: value.name,
        type: value.type,
        arabicName: value.arabicName || null,
        country: value.country || null,
        city: value.city || null,
        address: value.address || null,
        timeZone: value.timeZone || null,
        currency: value.currency || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('facilities.toast.updated'));
          this.router.navigate(['/facilities']);
        },
        error: () => {
          this.toastService.error(this.translate.instant('facilities.toast.saveFailed'));
          this.saving.set(false);
        },
      });
  }
}
