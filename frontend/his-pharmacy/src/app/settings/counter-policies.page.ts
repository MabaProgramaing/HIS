import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, AutocompleteComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { OutpatientDispensingPolicy } from '../outpatient/outpatient.models';
import { OutpatientPrescriptionService } from '../outpatient/outpatient.service';
import { CounselingPolicy } from '../pickup/pickup.models';
import { PickupService } from '../pickup/pickup.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { PharmacyFacility, PharmacyReferenceService } from '../shared/pharmacy-reference.service';

/**
 * Settings → At the counter (HIS-107; spec §30, §31): the two rules that decide what has to happen
 * before a patient walks away — which medicines a pharmacist must counsel on, and what an outpatient
 * prescription may be refilled or re-dispensed against.
 *
 * Both were endpoint-only. The counseling policy had a read and no save in the app at all, so a
 * pharmacy could see that counselling was required for controlled medicines and had no way to change
 * it; the outpatient page read its policy to drive behaviour and never offered to edit it.
 */
@Component({
  selector: 'his-pharmacy-counter-policies-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    AutocompleteComponent,
    ButtonModule,
    CheckboxModule,
    FormsModule,
    InputNumberModule,
    MessageModule,
    PharmacyNavComponent,
    ReactiveFormsModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="policies">
        <header class="policies__header">
          <div>
            <h1>{{ 'counterPolicies.title' | translate }}</h1>
            <p class="policies__subtitle">{{ 'counterPolicies.subtitle' | translate }}</p>
          </div>
        </header>

        <div class="policies__scope">
          <gl-autocomplete
            [label]="'dispensingPolicies.facility' | translate"
            [placeholder]="'dispensingPolicies.enterpriseDefault' | translate"
            [hint]="'dispensingPolicies.facilityHint' | translate"
            [suggestions]="facilitySuggestions()"
            optionLabel="name"
            [dropdown]="true"
            [showClear]="true"
            [minQueryLength]="0"
            [ngModel]="facility()"
            (ngModelChange)="onFacilityChange($event)"
            (queryChange)="searchFacilities($event)"
          />
        </div>

        @if (errorMessage(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <section class="policies__card">
          <h2>
            {{ 'counterPolicies.counseling.title' | translate }}
            @if (counselingPolicy(); as p) {
              <p-tag severity="secondary" [value]="'dispensingPolicies.source.' + p.source | translate" />
            }
          </h2>
          <p class="policies__hint">{{ 'counterPolicies.counseling.hint' | translate }}</p>

          <form [formGroup]="counselingForm" (ngSubmit)="saveCounseling()" class="policies__form">
            <label class="policies__check" for="ctr-require-for-controlled">
              <p-checkbox inputId="ctr-require-for-controlled" formControlName="requireForControlled" [binary]="true" />
              <span>{{ 'counterPolicies.counseling.controlled' | translate }}</span>
            </label>

            <label class="policies__check" for="ctr-require-for-high-alert">
              <p-checkbox inputId="ctr-require-for-high-alert" formControlName="requireForHighAlert" [binary]="true" />
              <span>{{ 'counterPolicies.counseling.highAlert' | translate }}</span>
            </label>

            <label class="policies__check" for="ctr-require-for-hazardous">
              <p-checkbox inputId="ctr-require-for-hazardous" formControlName="requireForHazardous" [binary]="true" />
              <span>{{ 'counterPolicies.counseling.hazardous' | translate }}</span>
            </label>

            <label class="policies__check" for="ctr-require-for-first-fill">
              <p-checkbox inputId="ctr-require-for-first-fill" formControlName="requireForFirstFill" [binary]="true" />
              <span>{{ 'counterPolicies.counseling.firstFill' | translate }}</span>
            </label>

            <label class="policies__check" for="ctr-blocks-handover">
              <p-checkbox inputId="ctr-blocks-handover" formControlName="blocksHandover" [binary]="true" />
              <span>{{ 'counterPolicies.counseling.blocks' | translate }}</span>
            </label>
            <p class="policies__hint">{{ 'counterPolicies.counseling.blocksHint' | translate }}</p>

            <p-button
              type="submit"
              [label]="'common.save' | translate"
              [disabled]="!canWriteCounseling() || counselingForm.invalid || savingCounseling()"
              [loading]="savingCounseling()"
            />
          </form>
        </section>

        <section class="policies__card">
          <h2>
            {{ 'counterPolicies.outpatient.title' | translate }}
            @if (outpatientPolicy(); as p) {
              <p-tag severity="secondary" [value]="'dispensingPolicies.source.' + p.source | translate" />
            }
          </h2>
          <p class="policies__hint">{{ 'counterPolicies.outpatient.hint' | translate }}</p>

          <form [formGroup]="outpatientForm" (ngSubmit)="saveOutpatient()" class="policies__form">
            <label class="policies__field" for="ctr-default-validity-days">
              <span>{{ 'counterPolicies.outpatient.validity' | translate }}</span>
              <p-inputnumber inputId="ctr-default-validity-days" formControlName="defaultValidityDays" [min]="1" [max]="730" [showButtons]="true" />
            </label>

            <label class="policies__field" for="ctr-max-refills">
              <span>{{ 'counterPolicies.outpatient.maxRefills' | translate }}</span>
              <p-inputnumber inputId="ctr-max-refills" formControlName="maxRefills" [min]="0" [max]="24" [showButtons]="true" />
            </label>

            <label class="policies__field" for="ctr-refill-tolerance-percent">
              <span>{{ 'counterPolicies.outpatient.tolerance' | translate }}</span>
              <p-inputnumber inputId="ctr-refill-tolerance-percent" formControlName="refillTolerancePercent" [min]="0" [max]="100" [showButtons]="true" />
            </label>

            <label class="policies__field" for="ctr-duplicate-window-days">
              <span>{{ 'counterPolicies.outpatient.duplicateWindow' | translate }}</span>
              <p-inputnumber inputId="ctr-duplicate-window-days" formControlName="duplicateWindowDays" [min]="0" [max]="365" [showButtons]="true" />
            </label>

            <label class="policies__check" for="ctr-allow-pharmacist-override">
              <p-checkbox inputId="ctr-allow-pharmacist-override" formControlName="allowPharmacistOverride" [binary]="true" />
              <span>{{ 'counterPolicies.outpatient.allowOverride' | translate }}</span>
            </label>

            <label class="policies__check" for="ctr-allow-external-prescription-entry">
              <p-checkbox inputId="ctr-allow-external-prescription-entry" formControlName="allowExternalPrescriptionEntry" [binary]="true" />
              <span>{{ 'counterPolicies.outpatient.allowExternal' | translate }}</span>
            </label>

            <p-button
              type="submit"
              [label]="'common.save' | translate"
              [disabled]="!canWriteOutpatient() || outpatientForm.invalid || savingOutpatient()"
              [loading]="savingOutpatient()"
            />
          </form>
        </section>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './counter-policies.page.scss',
})
export class CounterPoliciesPage {
  private readonly pickupService = inject(PickupService);
  private readonly outpatientService = inject(OutpatientPrescriptionService);
  private readonly referenceService = inject(PharmacyReferenceService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly canWriteCounseling = computed(() =>
    this.permissionService.hasPermission('pharmacy:counseling:govern'),
  );

  protected readonly canWriteOutpatient = computed(() =>
    this.permissionService.hasPermission('pharmacy:outpatient:govern'),
  );

  protected readonly facility = signal<PharmacyFacility | null>(null);
  protected readonly facilitySuggestions = signal<PharmacyFacility[]>([]);
  protected readonly counselingPolicy = signal<CounselingPolicy | null>(null);
  protected readonly outpatientPolicy = signal<OutpatientDispensingPolicy | null>(null);
  protected readonly savingCounseling = signal(false);
  protected readonly savingOutpatient = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly counselingForm = this.formBuilder.nonNullable.group({
    requireForControlled: [true],
    requireForHighAlert: [true],
    requireForHazardous: [true],
    requireForFirstFill: [false],
    blocksHandover: [false],
  });

  protected readonly outpatientForm = this.formBuilder.nonNullable.group({
    refillTolerancePercent: [20, [Validators.required, Validators.min(0), Validators.max(100)]],
    duplicateWindowDays: [7, [Validators.required, Validators.min(0), Validators.max(365)]],
    defaultValidityDays: [180, [Validators.required, Validators.min(1), Validators.max(730)]],
    maxRefills: [6, [Validators.required, Validators.min(0), Validators.max(24)]],
    allowPharmacistOverride: [true],
    allowExternalPrescriptionEntry: [false],
  });

  constructor() {
    this.load();
  }

  protected searchFacilities(query: string): void {
    this.referenceService.facilities(query || null).subscribe({
      next: (rows) => this.facilitySuggestions.set(rows),
      error: () => this.facilitySuggestions.set([]),
    });
  }

  protected onFacilityChange(value: unknown): void {
    this.facility.set(value && typeof value === 'object' ? (value as PharmacyFacility) : null);
    this.load();
  }

  protected saveCounseling(): void {
    if (this.counselingForm.invalid) {
      return;
    }

    this.savingCounseling.set(true);
    this.errorMessage.set(null);

    this.pickupService
      .saveCounselingPolicy({ facilityId: this.facility()?.id ?? null, ...this.counselingForm.getRawValue() })
      .subscribe({
        next: () => this.afterSave(() => this.savingCounseling.set(false)),
        error: (error: { message?: string }) => this.afterError(error, () => this.savingCounseling.set(false)),
      });
  }

  protected saveOutpatient(): void {
    if (this.outpatientForm.invalid) {
      return;
    }

    this.savingOutpatient.set(true);
    this.errorMessage.set(null);

    this.outpatientService
      .savePolicy({ facilityId: this.facility()?.id ?? null, ...this.outpatientForm.getRawValue() })
      .subscribe({
        next: () => this.afterSave(() => this.savingOutpatient.set(false)),
        error: (error: { message?: string }) => this.afterError(error, () => this.savingOutpatient.set(false)),
      });
  }

  private afterSave(stop: () => void): void {
    stop();
    this.toastService.success(this.translate.instant('dispensingPolicies.savedToast'));
    this.load();
  }

  private afterError(error: { message?: string }, stop: () => void): void {
    stop();
    this.errorMessage.set(error?.message || this.translate.instant('dispensingPolicies.saveError'));
  }

  private load(): void {
    const facilityId = this.facility()?.id ?? null;

    this.pickupService.counselingPolicy(facilityId).subscribe({
      next: (policy) => {
        this.counselingPolicy.set(policy);
        this.counselingForm.patchValue({
          requireForControlled: policy.requireForControlled,
          requireForHighAlert: policy.requireForHighAlert,
          requireForHazardous: policy.requireForHazardous,
          requireForFirstFill: policy.requireForFirstFill,
          blocksHandover: policy.blocksHandover,
        });
      },
      error: () => this.errorMessage.set(this.translate.instant('dispensingPolicies.loadError')),
    });

    this.outpatientService.policy(facilityId).subscribe({
      next: (policy) => {
        this.outpatientPolicy.set(policy);
        this.outpatientForm.patchValue({
          refillTolerancePercent: policy.refillTolerancePercent,
          duplicateWindowDays: policy.duplicateWindowDays,
          defaultValidityDays: policy.defaultValidityDays,
          maxRefills: policy.maxRefills,
          allowPharmacistOverride: policy.allowPharmacistOverride,
          allowExternalPrescriptionEntry: policy.allowExternalPrescriptionEntry,
        });
      },
      error: () => this.errorMessage.set(this.translate.instant('dispensingPolicies.loadError')),
    });
  }
}
