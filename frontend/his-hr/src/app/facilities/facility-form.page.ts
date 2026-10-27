import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { FACILITY_TYPES } from './facility.models';
import { FacilityService } from './facility.service';

@Component({
  selector: 'his-hr-facility-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, DynamicFormComponent, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="facility-form">
        <h1>{{ 'facilities.form.editTitle' | translate }}</h1>

        <form (ngSubmit)="save()" class="facility-form__card">
          <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

          <div class="facility-form__actions">
            <gl-button variant="secondary" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
            <gl-button variant="danger" [loading]="togglingActive()" (pressed)="toggleActive()">
              {{ (isActive() ? 'common.deactivate' : 'common.activate') | translate }}
            </gl-button>
            <gl-button [loading]="saving()" [disabled]="!formState.valid()" (pressed)="save()">{{ 'common.save' | translate }}</gl-button>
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
  private readonly translate = inject(TranslateService);

  protected readonly facilityTypes = computed(() => {
    this.translate.currentLang();
    return FACILITY_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`facilities.types.${t.translationKey}`) }));
  });
  protected readonly facilityTypeFieldOptions = computed<readonly FieldOption[]>(() => this.facilityTypes().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly saving = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);

  private readonly facilityId: string;

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'name', fieldType: 'text', required: true },
    { key: 'type', fieldType: 'select', required: true },
    { key: 'arabicName', fieldType: 'text', props: { dir: 'rtl' } },
    { key: 'country', fieldType: 'text' },
    { key: 'city', fieldType: 'text' },
    { key: 'address', fieldType: 'text' },
    { key: 'timeZone', fieldType: 'text' },
    { key: 'currency', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup({ id: 'facility', fields: FacilityFormPage.FIELDS }, { type: '1' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'facility',
      fields: [
        { ...FacilityFormPage.FIELDS[0], label: this.translate.instant('common.nameEnglish'), props: { placeholder: 'GreenLand Main Hospital' } },
        { ...FacilityFormPage.FIELDS[1], label: this.translate.instant('common.type'), props: { options: this.facilityTypeFieldOptions() } },
        { ...FacilityFormPage.FIELDS[2], label: this.translate.instant('common.nameArabic'), props: { dir: 'rtl', placeholder: 'مستشفى جرين لاند الرئيسي' } },
        { ...FacilityFormPage.FIELDS[3], label: this.translate.instant('common.country'), props: { placeholder: 'e.g. JO' } },
        { ...FacilityFormPage.FIELDS[4], label: this.translate.instant('common.city'), props: { placeholder: 'e.g. Ramallah' } },
        { ...FacilityFormPage.FIELDS[5], label: this.translate.instant('common.address'), props: { placeholder: 'Street address' } },
        { ...FacilityFormPage.FIELDS[6], label: this.translate.instant('common.timeZone'), props: { placeholder: 'e.g. Asia/Hebron' } },
        { ...FacilityFormPage.FIELDS[7], label: this.translate.instant('common.currency'), props: { placeholder: 'e.g. USD' } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.facilityId = this.route.snapshot.paramMap.get('id') as string;

    this.facilityService.getById(this.facilityId).subscribe((facility) => {
      this.form.patchValue({
        name: facility.name,
        type: String(FACILITY_TYPES.find((t) => t.name === facility.type)?.value ?? 1),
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
        type: Number(value.type),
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
