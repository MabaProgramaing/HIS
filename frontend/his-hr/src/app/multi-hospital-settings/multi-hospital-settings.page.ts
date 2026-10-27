import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { FacilityBankAccount } from '../facility-bank-accounts/facility-bank-account.models';
import { FacilityBankAccountService } from '../facility-bank-accounts/facility-bank-account.service';
import { NUMBERING_SEQUENCE_TYPES, NumberingSequence } from '../numbering-sequences/numbering-sequence.models';
import { NumberingSequenceService } from '../numbering-sequences/numbering-sequence.service';
import { EndOfServicePolicy } from '../end-of-service-policies/end-of-service-policy.models';
import { EndOfServicePolicyService } from '../end-of-service-policies/end-of-service-policy.service';

type SettingsTab = 'bankAccounts' | 'sequences' | 'eosPolicies';

@Component({
  selector: 'his-hr-multi-hospital-settings-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, DynamicFormComponent, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'multiHospitalSettings.title' | translate }}</h1>

        <div class="master-data-page__tabs" role="tablist">
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'bankAccounts'"
            [attr.aria-selected]="activeTab() === 'bankAccounts'"
            (click)="activeTab.set('bankAccounts')"
          >
            <i class="pi pi-credit-card" aria-hidden="true"></i>
            {{ 'multiHospitalSettings.tabs.bankAccounts' | translate }}
          </button>
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'sequences'"
            [attr.aria-selected]="activeTab() === 'sequences'"
            (click)="activeTab.set('sequences')"
          >
            <i class="pi pi-hashtag" aria-hidden="true"></i>
            {{ 'multiHospitalSettings.tabs.sequences' | translate }}
          </button>
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'eosPolicies'"
            [attr.aria-selected]="activeTab() === 'eosPolicies'"
            (click)="activeTab.set('eosPolicies')"
          >
<i class="pi pi-briefcase" aria-hidden="true"></i>
            {{ 'multiHospitalSettings.tabs.eosPolicies' | translate }}
          </button>
        </div>

        @if (activeTab() === 'bankAccounts') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">
                {{ (editingBankAccountId() ? 'multiHospitalSettings.bankAccounts.editTitle' : 'multiHospitalSettings.bankAccounts.newTitle') | translate }}
              </h2>

              <form (ngSubmit)="saveBankAccount()" class="master-data-page__form">
                <pf-dynamic-form [definition]="bankAccountFormDefinition()" [form]="bankAccountForm" />

                <div class="master-data-page__form-actions">
                  @if (editingBankAccountId()) {
                    <gl-button type="button" variant="secondary" (pressed)="cancelEditBankAccount()">{{ 'common.cancel' | translate }}</gl-button>
                  }
                  <gl-button [loading]="savingBankAccount()" [disabled]="!bankAccountFormState.valid()" (pressed)="saveBankAccount()">
                    {{ (editingBankAccountId() ? 'common.update' : 'common.create') | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'multiHospitalSettings.bankAccounts.listTitle' | translate }}</h2>
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showInactiveBankAccounts()" (change)="toggleShowInactiveBankAccounts()" />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>

              @if (bankAccounts().length === 0) {
                <p class="master-data-page__empty">{{ 'multiHospitalSettings.bankAccounts.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>{{ 'common.facility' | translate }}</th>
                        <th>{{ 'multiHospitalSettings.bankAccounts.bankName' | translate }}</th>
                        <th>{{ 'multiHospitalSettings.bankAccounts.accountNumber' | translate }}</th>
                        <th>{{ 'multiHospitalSettings.bankAccounts.iban' | translate }}</th>
                        <th>{{ 'common.status' | translate }}</th>
                        <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (account of bankAccounts(); track account.id) {
                        <tr (click)="editBankAccount(account)" class="master-data-page__row">
                          <td>{{ account.facilityName }}</td>
                          <td>{{ account.bankName }}</td>
                          <td class="master-data-page__code">{{ account.accountNumber }}</td>
                          <td>{{ account.iban || '—' }}</td>
                          <td>{{ (account.isActive ? 'common.active' : 'common.inactive') | translate }}</td>
                          <td class="master-data-page__actions-col" (click)="$event.stopPropagation()">
                            <gl-button variant="ghost" (pressed)="toggleBankAccountActive(account)">
                              {{ (account.isActive ? 'common.deactivate' : 'common.activate') | translate }}
                            </gl-button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        @if (activeTab() === 'sequences') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'multiHospitalSettings.sequences.newTitle' | translate }}</h2>

              <form (ngSubmit)="createSequence()" class="master-data-page__form">
                <pf-dynamic-form [definition]="sequenceFormDefinition()" [form]="sequenceForm" />

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingSequence()" [disabled]="!sequenceFormState.valid()" (pressed)="createSequence()">
                    {{ 'multiHospitalSettings.sequences.addButton' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'multiHospitalSettings.sequences.listTitle' | translate }}</h2>
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showInactiveSequences()" (change)="toggleShowInactiveSequences()" />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>

              @if (sequences().length === 0) {
                <p class="master-data-page__empty">{{ 'multiHospitalSettings.sequences.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>{{ 'common.facility' | translate }}</th>
                        <th>{{ 'common.type' | translate }}</th>
                        <th>{{ 'multiHospitalSettings.sequences.prefix' | translate }}</th>
                        <th>{{ 'multiHospitalSettings.sequences.columnNextValue' | translate }}</th>
                        <th>{{ 'multiHospitalSettings.sequences.padding' | translate }}</th>
                        <th>{{ 'common.status' | translate }}</th>
                        <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (sequence of sequences(); track sequence.id) {
                        <tr>
                          <td>{{ sequence.facilityName ?? ('multiHospitalSettings.sequences.allFacilities' | translate) }}</td>
                          <td>{{ sequenceTypeLabel(sequence.sequenceType) }}</td>
                          <td class="master-data-page__code">{{ sequence.prefix }}</td>
                          <td>{{ sequence.nextValue }}</td>
                          <td>{{ sequence.padding }}</td>
                          <td>{{ (sequence.isActive ? 'common.active' : 'common.inactive') | translate }}</td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="toggleSequenceActive(sequence)">
                              {{ (sequence.isActive ? 'common.deactivate' : 'common.activate') | translate }}
                            </gl-button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        @if (activeTab() === 'eosPolicies') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">
                {{ (editingEosPolicyId() ? 'multiHospitalSettings.eosPolicies.editTitle' : 'multiHospitalSettings.eosPolicies.newTitle') | translate }}
              </h2>

              <form (ngSubmit)="saveEosPolicy()" class="master-data-page__form">
                <pf-dynamic-form [definition]="eosPolicyFormDefinition()" [form]="eosPolicyForm" />

                <div class="master-data-page__form-actions">
                  @if (editingEosPolicyId()) {
                    <gl-button type="button" variant="secondary" (pressed)="cancelEditEosPolicy()">{{ 'common.cancel' | translate }}</gl-button>
                  }
                  <gl-button [loading]="savingEosPolicy()" [disabled]="!eosPolicyFormState.valid()" (pressed)="saveEosPolicy()">
                    {{ (editingEosPolicyId() ? 'multiHospitalSettings.eosPolicies.reviseButton' : 'common.create') | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'multiHospitalSettings.eosPolicies.listTitle' | translate }}</h2>
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showInactiveEosPolicies()" (change)="toggleShowInactiveEosPolicies()" />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>

              @if (eosPolicies().length === 0) {
                <p class="master-data-page__empty">{{ 'multiHospitalSettings.eosPolicies.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>{{ 'common.facility' | translate }}</th>
                        <th>{{ 'multiHospitalSettings.eosPolicies.columnDaysPerYear' | translate }}</th>
                        <th>{{ 'multiHospitalSettings.eosPolicies.effectiveFrom' | translate }}</th>
                        <th>{{ 'common.status' | translate }}</th>
                        <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (policy of eosPolicies(); track policy.id) {
                        <tr (click)="editEosPolicy(policy)" class="master-data-page__row">
                          <td>{{ policy.facilityName ?? ('multiHospitalSettings.eosPolicies.allFacilities' | translate) }}</td>
                          <td>{{ policy.daysPerYear }}</td>
                          <td>{{ policy.effectiveFrom }}</td>
                          <td>{{ (policy.isActive ? 'common.active' : 'common.inactive') | translate }}</td>
                          <td class="master-data-page__actions-col" (click)="$event.stopPropagation()">
                            <gl-button variant="ghost" (pressed)="toggleEosPolicyActive(policy)">
                              {{ (policy.isActive ? 'common.deactivate' : 'common.activate') | translate }}
                            </gl-button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './multi-hospital-settings.page.scss',
})
export class MultiHospitalSettingsPage {
  private readonly facilityService = inject(FacilityService);
  private readonly facilityBankAccountService = inject(FacilityBankAccountService);
  private readonly numberingSequenceService = inject(NumberingSequenceService);
  private readonly endOfServicePolicyService = inject(EndOfServicePolicyService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly sequenceTypes = computed(() => {
    this.translate.currentLang();
    return NUMBERING_SEQUENCE_TYPES.map((t) => ({
      value: t.value,
      label: this.translate.instant(`multiHospitalSettings.sequences.types.${t.translationKey}`),
    }));
  });
  protected readonly sequenceTypeFieldOptions = computed<readonly FieldOption[]>(() => this.sequenceTypes().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly activeTab = signal<SettingsTab>('bankAccounts');
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityFieldOptions = computed<readonly FieldOption[]>(() => this.facilities().map((f) => ({ id: f.id, label: f.name })));

  protected readonly bankAccounts = signal<FacilityBankAccount[]>([]);
  protected readonly showInactiveBankAccounts = signal(false);
  protected readonly savingBankAccount = signal(false);
  protected readonly editingBankAccountId = signal<string | null>(null);

  protected readonly sequences = signal<NumberingSequence[]>([]);
  protected readonly showInactiveSequences = signal(false);
  protected readonly creatingSequence = signal(false);

  protected readonly eosPolicies = signal<EndOfServicePolicy[]>([]);
  protected readonly showInactiveEosPolicies = signal(false);
  protected readonly savingEosPolicy = signal(false);
  protected readonly editingEosPolicyId = signal<string | null>(null);

  private static readonly BANK_ACCOUNT_FIELDS: readonly FieldDefinition[] = [
    { key: 'facilityId', fieldType: 'select', required: true },
    { key: 'bankName', fieldType: 'text', required: true },
    { key: 'accountNumber', fieldType: 'text', required: true },
    { key: 'iban', fieldType: 'text' },
  ];
  private static readonly SEQUENCE_FIELDS: readonly FieldDefinition[] = [
    { key: 'facilityId', fieldType: 'select' },
    { key: 'sequenceType', fieldType: 'select', required: true },
    { key: 'prefix', fieldType: 'text', required: true },
    { key: 'padding', fieldType: 'number', required: true, validators: [Validators.min(1)] },
    { key: 'startingValue', fieldType: 'number', required: true, validators: [Validators.min(0)] },
  ];
  private static readonly EOS_POLICY_FIELDS: readonly FieldDefinition[] = [
    { key: 'facilityId', fieldType: 'select' },
    { key: 'daysPerYear', fieldType: 'number', required: true, validators: [Validators.min(0)] },
    { key: 'effectiveFrom', fieldType: 'date', required: true },
  ];

  protected readonly bankAccountForm = buildFormGroup({ id: 'facility-bank-account', fields: MultiHospitalSettingsPage.BANK_ACCOUNT_FIELDS });
  protected readonly bankAccountFormState = trackFormInstanceState(this.bankAccountForm);

  protected readonly bankAccountFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'facility-bank-account',
      fields: [
        { ...MultiHospitalSettingsPage.BANK_ACCOUNT_FIELDS[0], label: this.translate.instant('common.facility'), props: { options: this.facilityFieldOptions(), placeholder: this.translate.instant('multiHospitalSettings.bankAccounts.selectFacility') } },
        { ...MultiHospitalSettingsPage.BANK_ACCOUNT_FIELDS[1], label: this.translate.instant('multiHospitalSettings.bankAccounts.bankName'), props: { placeholder: 'e.g. National Bank' } },
        { ...MultiHospitalSettingsPage.BANK_ACCOUNT_FIELDS[2], label: this.translate.instant('multiHospitalSettings.bankAccounts.accountNumber'), props: { placeholder: 'e.g. 1234567890' } },
        { ...MultiHospitalSettingsPage.BANK_ACCOUNT_FIELDS[3], label: this.translate.instant('multiHospitalSettings.bankAccounts.iban'), props: { placeholder: 'e.g. EG380019000500000000263180002' } },
      ],
    };
  });

  protected readonly sequenceForm = buildFormGroup({ id: 'numbering-sequence', fields: MultiHospitalSettingsPage.SEQUENCE_FIELDS }, { sequenceType: '0', padding: 4, startingValue: 1 });
  protected readonly sequenceFormState = trackFormInstanceState(this.sequenceForm);

  protected readonly sequenceFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'numbering-sequence',
      fields: [
        { ...MultiHospitalSettingsPage.SEQUENCE_FIELDS[0], label: this.translate.instant('common.facility'), props: { options: this.facilityFieldOptions(), showClear: true, placeholder: this.translate.instant('multiHospitalSettings.sequences.allFacilitiesGlobal') } },
        { ...MultiHospitalSettingsPage.SEQUENCE_FIELDS[1], label: this.translate.instant('multiHospitalSettings.sequences.type'), props: { options: this.sequenceTypeFieldOptions() } },
        { ...MultiHospitalSettingsPage.SEQUENCE_FIELDS[2], label: this.translate.instant('multiHospitalSettings.sequences.prefix'), props: { placeholder: 'e.g. EMP-' } },
        { ...MultiHospitalSettingsPage.SEQUENCE_FIELDS[3], label: this.translate.instant('multiHospitalSettings.sequences.padding'), props: { placeholder: '5' } },
        { ...MultiHospitalSettingsPage.SEQUENCE_FIELDS[4], label: this.translate.instant('multiHospitalSettings.sequences.startingValue'), props: { placeholder: '1' } },
      ],
    };
  });

  protected readonly eosPolicyForm = buildFormGroup({ id: 'end-of-service-policy', fields: MultiHospitalSettingsPage.EOS_POLICY_FIELDS }, { daysPerYear: 21 });
  protected readonly eosPolicyFormState = trackFormInstanceState(this.eosPolicyForm);

  protected readonly eosPolicyFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'end-of-service-policy',
      fields: [
        { ...MultiHospitalSettingsPage.EOS_POLICY_FIELDS[0], label: this.translate.instant('common.facility'), props: { options: this.facilityFieldOptions(), showClear: true, placeholder: this.translate.instant('multiHospitalSettings.eosPolicies.allFacilitiesGlobal') } },
        { ...MultiHospitalSettingsPage.EOS_POLICY_FIELDS[1], label: this.translate.instant('multiHospitalSettings.eosPolicies.daysPerYear'), props: { placeholder: 'e.g. 30' } },
        { ...MultiHospitalSettingsPage.EOS_POLICY_FIELDS[2], label: this.translate.instant('multiHospitalSettings.eosPolicies.effectiveFrom') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.loadBankAccounts();
    this.loadSequences();
    this.loadEosPolicies();
  }

  protected sequenceTypeLabel(typeName: string): string {
    const type = NUMBERING_SEQUENCE_TYPES.find((t) => t.name === typeName);
    return type ? this.translate.instant(`multiHospitalSettings.sequences.types.${type.translationKey}`) : typeName;
  }

  // --- Facility Bank Accounts ---

  protected editBankAccount(account: FacilityBankAccount): void {
    this.editingBankAccountId.set(account.id);
    this.bankAccountForm.patchValue({
      facilityId: account.facilityId,
      bankName: account.bankName,
      accountNumber: account.accountNumber,
      iban: account.iban ?? '',
    });
    this.bankAccountForm.controls['facilityId'].disable();
  }

  protected cancelEditBankAccount(): void {
    this.editingBankAccountId.set(null);
    this.bankAccountForm.controls['facilityId'].enable();
    this.bankAccountForm.reset();
  }

  protected toggleShowInactiveBankAccounts(): void {
    this.showInactiveBankAccounts.update((value) => !value);
    this.loadBankAccounts();
  }

  protected toggleBankAccountActive(account: FacilityBankAccount): void {
    const nextActive = !account.isActive;

    this.facilityBankAccountService.setActive(account.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(
          this.translate.instant(nextActive ? 'multiHospitalSettings.bankAccounts.toast.activated' : 'multiHospitalSettings.bankAccounts.toast.deactivated'),
        );
        this.loadBankAccounts();
      },
      error: () => this.toastService.error(this.translate.instant('multiHospitalSettings.bankAccounts.toast.updateStatusFailed')),
    });
  }

  protected saveBankAccount(): void {
    if (this.bankAccountForm.invalid) {
      return;
    }

    const value = this.bankAccountForm.getRawValue();
    const editingId = this.editingBankAccountId();

    if (!editingId && value.facilityId === null) {
      return;
    }

    this.savingBankAccount.set(true);

    const request$: Observable<unknown> = editingId
      ? this.facilityBankAccountService.update({
          id: editingId,
          bankName: value.bankName,
          accountNumber: value.accountNumber,
          iban: value.iban || null,
        })
      : this.facilityBankAccountService.create(
          {
            facilityId: value.facilityId as string,
            bankName: value.bankName,
            accountNumber: value.accountNumber,
            iban: value.iban || null,
          },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(
          this.translate.instant(editingId ? 'multiHospitalSettings.bankAccounts.toast.updated' : 'multiHospitalSettings.bankAccounts.toast.created'),
        );
        this.savingBankAccount.set(false);
        this.cancelEditBankAccount();
        this.loadBankAccounts();
      },
      error: () => {
        this.toastService.error(this.translate.instant('multiHospitalSettings.bankAccounts.toast.saveFailed'));
        this.savingBankAccount.set(false);
      },
    });
  }

  private loadBankAccounts(): void {
    this.facilityBankAccountService
      .list(null, this.showInactiveBankAccounts())
      .subscribe((page) => this.bankAccounts.set([...page.items]));
  }

  // --- Numbering Sequences ---

  protected toggleShowInactiveSequences(): void {
    this.showInactiveSequences.update((value) => !value);
    this.loadSequences();
  }

  protected toggleSequenceActive(sequence: NumberingSequence): void {
    const nextActive = !sequence.isActive;

    this.numberingSequenceService.setActive(sequence.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(
          this.translate.instant(nextActive ? 'multiHospitalSettings.sequences.toast.activated' : 'multiHospitalSettings.sequences.toast.deactivated'),
        );
        this.loadSequences();
      },
      error: () => this.toastService.error(this.translate.instant('multiHospitalSettings.sequences.toast.updateStatusFailed')),
    });
  }

  protected createSequence(): void {
    if (this.sequenceForm.invalid) {
      return;
    }

    const value = this.sequenceForm.getRawValue();
    this.creatingSequence.set(true);

    this.numberingSequenceService
      .create(
        {
          facilityId: value.facilityId,
          sequenceType: Number(value.sequenceType),
          prefix: value.prefix,
          padding: value.padding,
          startingValue: value.startingValue,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('multiHospitalSettings.sequences.toast.created'));
          this.sequenceForm.reset({ facilityId: null, sequenceType: '0', padding: 4, startingValue: 1 });
          this.creatingSequence.set(false);
          this.loadSequences();
        },
        error: () => {
          this.toastService.error(this.translate.instant('multiHospitalSettings.sequences.toast.createFailed'));
          this.creatingSequence.set(false);
        },
      });
  }

  private loadSequences(): void {
    this.numberingSequenceService
      .list(null, this.showInactiveSequences())
      .subscribe((sequences) => this.sequences.set(sequences));
  }

  // --- End-of-Service Policies ---
  // Editing a policy means revising it (a new, later-effective row) -- P1 gap-analysis finding: policy
  // versioning. The row being "edited" is never mutated; a brand-new one supersedes it going forward.

  protected editEosPolicy(policy: EndOfServicePolicy): void {
    this.editingEosPolicyId.set(policy.id);
    this.eosPolicyForm.patchValue({
      facilityId: policy.facilityId,
      daysPerYear: policy.daysPerYear,
      effectiveFrom: '',
    });
    this.eosPolicyForm.controls['facilityId'].disable();
  }

  protected cancelEditEosPolicy(): void {
    this.editingEosPolicyId.set(null);
    this.eosPolicyForm.controls['facilityId'].enable();
    this.eosPolicyForm.reset({ facilityId: null, daysPerYear: 21, effectiveFrom: '' });
  }

  protected toggleShowInactiveEosPolicies(): void {
    this.showInactiveEosPolicies.update((value) => !value);
    this.loadEosPolicies();
  }

  protected toggleEosPolicyActive(policy: EndOfServicePolicy): void {
    const nextActive = !policy.isActive;

    this.endOfServicePolicyService.setActive(policy.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(
          this.translate.instant(nextActive ? 'multiHospitalSettings.eosPolicies.toast.activated' : 'multiHospitalSettings.eosPolicies.toast.deactivated'),
        );
        this.loadEosPolicies();
      },
      error: () => this.toastService.error(this.translate.instant('multiHospitalSettings.eosPolicies.toast.updateStatusFailed')),
    });
  }

  protected saveEosPolicy(): void {
    if (this.eosPolicyForm.invalid) {
      return;
    }

    const value = this.eosPolicyForm.getRawValue();
    const editingId = this.editingEosPolicyId();
    this.savingEosPolicy.set(true);

    const request$: Observable<unknown> = editingId
      ? this.endOfServicePolicyService.revise(
          { previousPolicyId: editingId, effectiveFrom: value.effectiveFrom, daysPerYear: value.daysPerYear },
          crypto.randomUUID(),
        )
      : this.endOfServicePolicyService.create(
          { facilityId: value.facilityId, effectiveFrom: value.effectiveFrom, daysPerYear: value.daysPerYear },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(editingId ? 'multiHospitalSettings.eosPolicies.toast.revised' : 'multiHospitalSettings.eosPolicies.toast.created'));
        this.savingEosPolicy.set(false);
        this.cancelEditEosPolicy();
        this.loadEosPolicies();
      },
      error: () => {
        this.toastService.error(this.translate.instant('multiHospitalSettings.eosPolicies.toast.saveFailed'));
        this.savingEosPolicy.set(false);
      },
    });
  }

  private loadEosPolicies(): void {
    this.endOfServicePolicyService
      .list(null, this.showInactiveEosPolicies())
      .subscribe((policies) => this.eosPolicies.set(policies));
  }
}
