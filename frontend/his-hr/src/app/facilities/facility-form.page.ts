import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Organization } from '../organizations/organization.models';
import { OrganizationService } from '../organizations/organization.service';
import { FACILITY_TYPES } from './facility.models';
import { FacilityService } from './facility.service';

@Component({
  selector: 'his-hr-facility-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="facility-form">
        <h1>{{ (isEditMode() ? 'facilities.form.editTitle' : 'facilities.form.newTitle') | translate }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="facility-form__card">
          <div class="facility-form__section-title">{{ 'facilities.form.sectionIdentification' | translate }}</div>

          <div class="facility-form__row">
            @if (!isEditMode()) {
              <label class="facility-form__field" for="facility-organization">
                {{ 'facilities.form.organization' | translate }} <span class="facility-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="facility-organization"
                  formControlName="organizationId"
                  [options]="organizations()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'facilities.form.selectOrganization' | translate"
                  fluid
                />
              </label>
              <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" placeholder="e.g. GLH-MAIN" />
            } @else {
              <gl-input [label]="'common.nameEnglish' | translate" formControlName="name" [required]="true" placeholder="GreenLand Main Hospital" />
            }
          </div>

          @if (!isEditMode()) {
            <div class="facility-form__row">
              <gl-input [label]="'common.nameEnglish' | translate" formControlName="name" [required]="true" placeholder="GreenLand Main Hospital" />

              <label class="facility-form__field" for="facility-type-new">
                {{ 'common.type' | translate }} <span class="facility-form__required" aria-hidden="true">*</span>
                <p-select inputId="facility-type-new" formControlName="type" [options]="facilityTypes()" optionLabel="label" optionValue="value" fluid />
              </label>
            </div>
          } @else {
            <div class="facility-form__row">
              <label class="facility-form__field" for="facility-type-edit">
                {{ 'common.type' | translate }} <span class="facility-form__required" aria-hidden="true">*</span>
                <p-select inputId="facility-type-edit" formControlName="type" [options]="facilityTypes()" optionLabel="label" optionValue="value" fluid />
              </label>
              <gl-input [label]="'common.timeZone' | translate" formControlName="timeZone" placeholder="e.g. Asia/Amman" />
            </div>
          }

          <div class="facility-form__row">
            <gl-input [label]="'common.nameArabic' | translate" formControlName="arabicName" dir="rtl" placeholder="مستشفى جرين لاند الرئيسي" />
            @if (isEditMode()) {
              <gl-input [label]="'common.country' | translate" formControlName="country" placeholder="e.g. JO" />
            }
          </div>

          <div class="facility-form__section-title">{{ 'facilities.form.sectionLocation' | translate }}</div>

          <div class="facility-form__row">
            @if (!isEditMode()) {
              <gl-input [label]="'common.country' | translate" formControlName="country" placeholder="e.g. JO" />
            }
            <gl-input [label]="'common.city' | translate" formControlName="city" placeholder="e.g. Amman" />
          </div>

          <div class="facility-form__row">
            <gl-input [label]="'common.address' | translate" formControlName="address" placeholder="Street address" />
            @if (!isEditMode()) {
              <gl-input [label]="'common.timeZone' | translate" formControlName="timeZone" placeholder="e.g. Asia/Amman" />
            }
          </div>

          <div class="facility-form__row">
            <gl-input [label]="'common.currency' | translate" formControlName="currency" placeholder="e.g. USD" />
          </div>

          <div class="facility-form__actions">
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
  styleUrl: './facility-form.page.scss',
})
export class FacilityFormPage {
  private readonly facilityService = inject(FacilityService);
  private readonly organizationService = inject(OrganizationService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly facilityTypes = computed(() => {
    this.translate.currentLang();
    return FACILITY_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`facilities.types.${t.translationKey}`) }));
  });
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
    currency: [''],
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
          currency: value.currency || null,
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
            currency: value.currency || null,
          },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(this.isEditMode() ? 'facilities.toast.updated' : 'facilities.toast.created'));
        this.router.navigate(['/facilities']);
      },
      error: () => {
        this.toastService.error(this.translate.instant('facilities.toast.saveFailed'));
        this.saving.set(false);
      },
    });
  }
}
