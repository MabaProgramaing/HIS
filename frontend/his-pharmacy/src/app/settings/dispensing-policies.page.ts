import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, AutocompleteComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { FormsModule } from '@angular/forms';
import { LotSelectionPolicy, ReservationPolicy } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { PharmacyFacility, PharmacyReferenceService } from '../shared/pharmacy-reference.service';

/**
 * Settings → Dispensing policies (HIS-073, HIS-074; spec §8.1, §10): per facility, or the
 * enterprise default when no facility is chosen -- how much shelf life a lot must keep and what a
 * pharmacist may override, and which verified orders hold their stock and for how long. Both
 * policies are structured settings, never free text; the page shows where the values in force come
 * from (the facility's own row, the enterprise default, or the built-in fallback).
 */
@Component({
  selector: 'his-pharmacy-dispensing-policies-page',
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
            <h1>{{ 'dispensingPolicies.title' | translate }}</h1>
            <p class="policies__subtitle">{{ 'dispensingPolicies.subtitle' | translate }}</p>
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

        <section class="policies__card">
          <h2>
            {{ 'dispensingPolicies.lots.title' | translate }}
            @if (lotPolicy(); as p) {
              <p-tag severity="secondary" [value]="'dispensingPolicies.source.' + p.source | translate" />
            }
          </h2>
          <p class="policies__hint">{{ 'dispensingPolicies.lots.hint' | translate }}</p>
          <form [formGroup]="lotForm" (ngSubmit)="saveLotPolicy()" class="policies__form">
            <label class="policies__field" for="lot-margin">
              {{ 'dispensingPolicies.lots.margin' | translate }}
              <p-inputnumber inputId="lot-margin" formControlName="shelfLifeMarginDays" [min]="0" [max]="365" suffix=" d" />
            </label>
            <label class="policies__check" for="lot-override">
              <p-checkbox inputId="lot-override" formControlName="allowLotOverride" [binary]="true" />
              {{ 'dispensingPolicies.lots.allowOverride' | translate }}
            </label>
            <label class="policies__check" for="lot-short-override">
              <p-checkbox inputId="lot-short-override" formControlName="allowShortShelfLifeOverride" [binary]="true" />
              {{ 'dispensingPolicies.lots.allowShortOverride' | translate }}
            </label>
            @if (canWrite()) {
              <div class="policies__actions">
                <p-button type="submit" [loading]="savingLots()" [disabled]="lotForm.invalid" [label]="'common.save' | translate" />
              </div>
            }
          </form>
        </section>

        <section class="policies__card">
          <h2>
            {{ 'dispensingPolicies.reservations.title' | translate }}
            @if (reservationPolicy(); as p) {
              <p-tag severity="secondary" [value]="'dispensingPolicies.source.' + p.source | translate" />
            }
          </h2>
          <p class="policies__hint">{{ 'dispensingPolicies.reservations.hint' | translate }}</p>
          <form [formGroup]="reservationForm" (ngSubmit)="saveReservationPolicy()" class="policies__form">
            <label class="policies__check" for="rsv-controlled">
              <p-checkbox inputId="rsv-controlled" formControlName="reserveControlled" [binary]="true" />
              {{ 'dispensingPolicies.reservations.controlled' | translate }}
            </label>
            <label class="policies__check" for="rsv-high-alert">
              <p-checkbox inputId="rsv-high-alert" formControlName="reserveHighAlert" [binary]="true" />
              {{ 'dispensingPolicies.reservations.highAlert' | translate }}
            </label>
            <label class="policies__check" for="rsv-high-cost">
              <p-checkbox inputId="rsv-high-cost" formControlName="reserveHighCost" [binary]="true" />
              {{ 'dispensingPolicies.reservations.highCost' | translate }}
            </label>
            @if (reservationForm.controls.reserveHighCost.value) {
              <label class="policies__field" for="rsv-threshold">
                {{ 'dispensingPolicies.reservations.highCostThreshold' | translate }}
                <p-inputnumber inputId="rsv-threshold" formControlName="highCostUnitThreshold" [min]="0" [maxFractionDigits]="4" />
              </label>
            }
            <label class="policies__check" for="rsv-all">
              <p-checkbox inputId="rsv-all" formControlName="reserveAllByDefault" [binary]="true" />
              {{ 'dispensingPolicies.reservations.all' | translate }}
            </label>
            <label class="policies__field" for="rsv-ttl">
              {{ 'dispensingPolicies.reservations.ttl' | translate }}
              <p-inputnumber inputId="rsv-ttl" formControlName="reservationTtlHours" [min]="1" [max]="720" suffix=" h" />
            </label>
            @if (canWrite()) {
              <div class="policies__actions">
                <p-button type="submit" [loading]="savingReservations()" [disabled]="reservationForm.invalid" [label]="'common.save' | translate" />
              </div>
            }
          </form>
        </section>

        @if (errorMessage(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './dispensing-policies.page.scss',
})
export class DispensingPoliciesPage {
  private readonly queueService = inject(QueueService);
  private readonly referenceService = inject(PharmacyReferenceService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('pharmacy:locations:write'));
  protected readonly facility = signal<PharmacyFacility | null>(null);
  protected readonly facilitySuggestions = signal<PharmacyFacility[]>([]);
  protected readonly lotPolicy = signal<LotSelectionPolicy | null>(null);
  protected readonly reservationPolicy = signal<ReservationPolicy | null>(null);
  protected readonly savingLots = signal(false);
  protected readonly savingReservations = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly lotForm = this.formBuilder.nonNullable.group({
    shelfLifeMarginDays: [7, [Validators.required, Validators.min(0), Validators.max(365)]],
    allowLotOverride: [true],
    allowShortShelfLifeOverride: [false],
  });

  protected readonly reservationForm = this.formBuilder.nonNullable.group({
    reserveControlled: [true],
    reserveHighAlert: [true],
    reserveHighCost: [false],
    highCostUnitThreshold: [null as number | null],
    reserveAllByDefault: [false],
    reservationTtlHours: [24, [Validators.required, Validators.min(1), Validators.max(720)]],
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

  protected saveLotPolicy(): void {
    if (this.lotForm.invalid) {
      return;
    }
    const value = this.lotForm.getRawValue();
    this.savingLots.set(true);
    this.errorMessage.set(null);
    this.queueService.saveLotSelectionPolicy({ facilityId: this.facility()?.id ?? null, ...value }).subscribe({
      next: () => {
        this.savingLots.set(false);
        this.toastService.success(this.translate.instant('dispensingPolicies.savedToast'));
        this.load();
      },
      error: (error: { message?: string }) => {
        this.savingLots.set(false);
        this.errorMessage.set(error?.message || this.translate.instant('dispensingPolicies.saveError'));
      },
    });
  }

  protected saveReservationPolicy(): void {
    if (this.reservationForm.invalid) {
      return;
    }
    const value = this.reservationForm.getRawValue();
    this.savingReservations.set(true);
    this.errorMessage.set(null);
    this.queueService
      .saveReservationPolicy({
        facilityId: this.facility()?.id ?? null,
        reserveControlled: value.reserveControlled,
        reserveHighAlert: value.reserveHighAlert,
        reserveHighCost: value.reserveHighCost,
        highCostUnitThreshold: value.reserveHighCost ? value.highCostUnitThreshold : null,
        reserveAllByDefault: value.reserveAllByDefault,
        reservationTtlHours: value.reservationTtlHours,
      })
      .subscribe({
        next: () => {
          this.savingReservations.set(false);
          this.toastService.success(this.translate.instant('dispensingPolicies.savedToast'));
          this.load();
        },
        error: (error: { message?: string }) => {
          this.savingReservations.set(false);
          this.errorMessage.set(error?.message || this.translate.instant('dispensingPolicies.saveError'));
        },
      });
  }

  private load(): void {
    const facilityId = this.facility()?.id ?? null;
    this.queueService.lotSelectionPolicy(facilityId).subscribe({
      next: (policy) => {
        this.lotPolicy.set(policy);
        this.lotForm.patchValue({
          shelfLifeMarginDays: policy.shelfLifeMarginDays,
          allowLotOverride: policy.allowLotOverride,
          allowShortShelfLifeOverride: policy.allowShortShelfLifeOverride,
        });
      },
      error: () => this.errorMessage.set(this.translate.instant('dispensingPolicies.loadError')),
    });
    this.queueService.reservationPolicy(facilityId).subscribe({
      next: (policy) => {
        this.reservationPolicy.set(policy);
        this.reservationForm.patchValue({
          reserveControlled: policy.reserveControlled,
          reserveHighAlert: policy.reserveHighAlert,
          reserveHighCost: policy.reserveHighCost,
          highCostUnitThreshold: policy.highCostUnitThreshold,
          reserveAllByDefault: policy.reserveAllByDefault,
          reservationTtlHours: policy.reservationTtlHours,
        });
      },
      error: () => this.errorMessage.set(this.translate.instant('dispensingPolicies.loadError')),
    });
  }
}
