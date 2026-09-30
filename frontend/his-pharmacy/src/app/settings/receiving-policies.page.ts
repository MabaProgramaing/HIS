import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, AutocompleteComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { PharmaceuticalAcceptancePolicy } from '../acceptance/acceptance.models';
import { PharmaceuticalAcceptanceService } from '../acceptance/acceptance.service';
import { ReturnEligibilityPolicy } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { PharmacyFacility, PharmacyReferenceService } from '../shared/pharmacy-reference.service';

/**
 * Settings → Receiving and returns (HIS-107; spec §11, §28): the two rules about stock crossing the
 * pharmacy counter in the direction nobody plans for — what evidence a delivery must bring before it
 * is accepted, and what lets a dispensed dose go back on the shelf.
 *
 * Both had working endpoints and no page. Acceptance has had its since HIS-077 and the returns
 * policy since HIS-093 — the latter had no controller route at all until this task, so the rule
 * deciding whether a returned dose is saleable was settable only by writing to the database.
 *
 * Per facility, or the enterprise default when no facility is chosen, with where each value in force
 * came from shown beside it — the same provenance the dispensing-policies page established.
 */
@Component({
  selector: 'his-pharmacy-receiving-policies-page',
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
            <h1>{{ 'receivingPolicies.title' | translate }}</h1>
            <p class="policies__subtitle">{{ 'receivingPolicies.subtitle' | translate }}</p>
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
            {{ 'receivingPolicies.acceptance.title' | translate }}
            @if (acceptancePolicy(); as p) {
              <p-tag severity="secondary" [value]="'dispensingPolicies.source.' + p.source | translate" />
            }
          </h2>
          <p class="policies__hint">{{ 'receivingPolicies.acceptance.hint' | translate }}</p>

          <form [formGroup]="acceptanceForm" (ngSubmit)="saveAcceptance()" class="policies__form">
            <label class="policies__check" for="rcv-require-cold-chain-evidence">
              <p-checkbox inputId="rcv-require-cold-chain-evidence" formControlName="requireColdChainEvidence" [binary]="true" />
              <span>{{ 'receivingPolicies.acceptance.coldChainEvidence' | translate }}</span>
            </label>

            <label class="policies__check" for="rcv-require-certificate-of-analysis">
              <p-checkbox inputId="rcv-require-certificate-of-analysis" formControlName="requireCertificateOfAnalysis" [binary]="true" />
              <span>{{ 'receivingPolicies.acceptance.certificate' | translate }}</span>
            </label>

            <p-button
              type="submit"
              [label]="'common.save' | translate"
              [disabled]="!canWrite() || acceptanceForm.invalid || savingAcceptance()"
              [loading]="savingAcceptance()"
            />
          </form>
        </section>

        <section class="policies__card">
          <h2>
            {{ 'receivingPolicies.returns.title' | translate }}
            @if (returnsPolicy(); as p) {
              <p-tag severity="secondary" [value]="'dispensingPolicies.source.' + p.scopeSource | translate" />
            }
          </h2>
          <p class="policies__hint">{{ 'receivingPolicies.returns.hint' | translate }}</p>

          <form [formGroup]="returnsForm" (ngSubmit)="saveReturns()" class="policies__form">
            <label class="policies__field" for="rcv-max-minutes-out-of-storage">
              <span>{{ 'receivingPolicies.returns.maxMinutes' | translate }}</span>
              <p-inputnumber inputId="rcv-max-minutes-out-of-storage" formControlName="maxMinutesOutOfStorage" [min]="0" [max]="1440" [showButtons]="true" />
            </label>

            <label class="policies__field" for="rcv-return-window-hours">
              <span>{{ 'receivingPolicies.returns.window' | translate }}</span>
              <p-inputnumber inputId="rcv-return-window-hours" formControlName="returnWindowHours" [min]="1" [max]="8760" [showButtons]="true" />
            </label>

            <label class="policies__check" for="rcv-require-packaging-intact">
              <p-checkbox inputId="rcv-require-packaging-intact" formControlName="requirePackagingIntact" [binary]="true" />
              <span>{{ 'receivingPolicies.returns.packaging' | translate }}</span>
            </label>

            <p-button
              type="submit"
              [label]="'common.save' | translate"
              [disabled]="!canWrite() || returnsForm.invalid || savingReturns()"
              [loading]="savingReturns()"
            />
          </form>
        </section>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './receiving-policies.page.scss',
})
export class ReceivingPoliciesPage {
  private readonly acceptanceService = inject(PharmaceuticalAcceptanceService);
  private readonly queueService = inject(QueueService);
  private readonly referenceService = inject(PharmacyReferenceService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);

  // Two different grants, because they govern two different jobs: the storeroom accepts a delivery,
  // the dispensary decides what comes back. A pharmacy may well separate them.
  protected readonly canWrite = computed(
    () =>
      this.permissionService.hasPermission('pharmacy:acceptance:govern') ||
      this.permissionService.hasPermission('pharmacy:returns:govern'),
  );

  protected readonly facility = signal<PharmacyFacility | null>(null);
  protected readonly facilitySuggestions = signal<PharmacyFacility[]>([]);
  protected readonly acceptancePolicy = signal<PharmaceuticalAcceptancePolicy | null>(null);
  protected readonly returnsPolicy = signal<ReturnEligibilityPolicy | null>(null);
  protected readonly savingAcceptance = signal(false);
  protected readonly savingReturns = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly acceptanceForm = this.formBuilder.nonNullable.group({
    requireColdChainEvidence: [true],
    requireCertificateOfAnalysis: [false],
  });

  protected readonly returnsForm = this.formBuilder.nonNullable.group({
    maxMinutesOutOfStorage: [60, [Validators.required, Validators.min(0), Validators.max(1440)]],
    returnWindowHours: [24, [Validators.required, Validators.min(1), Validators.max(8760)]],
    requirePackagingIntact: [true],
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

  protected saveAcceptance(): void {
    const current = this.acceptancePolicy();

    if (this.acceptanceForm.invalid || !current) {
      return;
    }

    this.savingAcceptance.set(true);
    this.errorMessage.set(null);

    this.acceptanceService
      .savePolicy({
        facilityId: this.facility()?.id ?? null,
        // The scope is what the policy is about, not something this page changes; it is carried
        // back as read so saving the evidence rules cannot silently re-scope the policy.
        scope: current.scope,
        ...this.acceptanceForm.getRawValue(),
      })
      .subscribe({
        next: () => this.afterSave(() => this.savingAcceptance.set(false)),
        error: (error: { message?: string }) => this.afterError(error, () => this.savingAcceptance.set(false)),
      });
  }

  protected saveReturns(): void {
    if (this.returnsForm.invalid) {
      return;
    }

    this.savingReturns.set(true);
    this.errorMessage.set(null);

    this.queueService
      .saveReturnEligibilityPolicy({
        facilityId: this.facility()?.id ?? null,
        ...this.returnsForm.getRawValue(),
      })
      .subscribe({
        next: () => this.afterSave(() => this.savingReturns.set(false)),
        error: (error: { message?: string }) => this.afterError(error, () => this.savingReturns.set(false)),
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

    this.acceptanceService.policy(facilityId).subscribe({
      next: (policy) => {
        this.acceptancePolicy.set(policy);
        this.acceptanceForm.patchValue({
          requireColdChainEvidence: policy.requireColdChainEvidence,
          requireCertificateOfAnalysis: policy.requireCertificateOfAnalysis,
        });
      },
      error: () => this.errorMessage.set(this.translate.instant('dispensingPolicies.loadError')),
    });

    this.queueService.returnEligibilityPolicy(facilityId).subscribe({
      next: (policy) => {
        this.returnsPolicy.set(policy);
        this.returnsForm.patchValue({
          maxMinutesOutOfStorage: policy.maxMinutesOutOfStorage,
          returnWindowHours: policy.returnWindowHours,
          requirePackagingIntact: policy.requirePackagingIntact,
        });
      },
      error: () => this.errorMessage.set(this.translate.instant('dispensingPolicies.loadError')),
    });
  }
}
