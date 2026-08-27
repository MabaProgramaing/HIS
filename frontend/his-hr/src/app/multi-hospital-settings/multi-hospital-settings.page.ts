import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Multi-Hospital Settings</h1>

        <div class="master-data-page__tabs" role="tablist">
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'bankAccounts'"
            [attr.aria-selected]="activeTab() === 'bankAccounts'"
            (click)="activeTab.set('bankAccounts')"
          >
            Facility Bank Accounts
          </button>
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'sequences'"
            [attr.aria-selected]="activeTab() === 'sequences'"
            (click)="activeTab.set('sequences')"
          >
            Numbering Sequences
          </button>
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'eosPolicies'"
            [attr.aria-selected]="activeTab() === 'eosPolicies'"
            (click)="activeTab.set('eosPolicies')"
          >
            End-of-Service Policies
          </button>
        </div>

        @if (activeTab() === 'bankAccounts') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ editingBankAccountId() ? 'Edit Bank Account' : 'New Bank Account' }}</h2>

              <form [formGroup]="bankAccountForm" (ngSubmit)="saveBankAccount()" class="master-data-page__form">
                <label class="master-data-page__field">
                  Facility <span class="master-data-page__required" aria-hidden="true">*</span>
                  <select class="master-data-page__select" formControlName="facilityId">
                    <option [ngValue]="null">Select facility...</option>
                    @for (facility of facilities(); track facility.id) {
                      <option [ngValue]="facility.id">{{ facility.name }}</option>
                    }
                  </select>
                </label>

                <gl-input label="Bank Name" formControlName="bankName" [required]="true" placeholder="e.g. National Bank" />
                <gl-input label="Account Number" formControlName="accountNumber" [required]="true" placeholder="e.g. 1234567890" />
                <gl-input label="IBAN" formControlName="iban" placeholder="e.g. EG380019000500000000263180002" />

                <div class="master-data-page__form-actions">
                  @if (editingBankAccountId()) {
                    <gl-button type="button" variant="secondary" (pressed)="cancelEditBankAccount()">Cancel</gl-button>
                  }
                  <gl-button [loading]="savingBankAccount()" [disabled]="bankAccountForm.invalid" (pressed)="saveBankAccount()">
                    {{ editingBankAccountId() ? 'Update' : 'Create' }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">Facility Bank Accounts</h2>
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showInactiveBankAccounts()" (change)="toggleShowInactiveBankAccounts()" />
                  Show inactive
                </label>
              </div>

              @if (bankAccounts().length === 0) {
                <p class="master-data-page__empty">No facility bank accounts yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Facility</th>
                        <th>Bank Name</th>
                        <th>Account Number</th>
                        <th>IBAN</th>
                        <th>Status</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (account of bankAccounts(); track account.id) {
                        <tr (click)="editBankAccount(account)" class="master-data-page__row">
                          <td>{{ account.facilityName }}</td>
                          <td>{{ account.bankName }}</td>
                          <td class="master-data-page__code">{{ account.accountNumber }}</td>
                          <td>{{ account.iban || '—' }}</td>
                          <td>{{ account.isActive ? 'Active' : 'Inactive' }}</td>
                          <td class="master-data-page__actions-col" (click)="$event.stopPropagation()">
                            <gl-button variant="ghost" (pressed)="toggleBankAccountActive(account)">
                              {{ account.isActive ? 'Deactivate' : 'Activate' }}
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
              <h2 class="master-data-page__card-title">New Numbering Sequence</h2>

              <form [formGroup]="sequenceForm" (ngSubmit)="createSequence()" class="master-data-page__form">
                <label class="master-data-page__field">
                  Facility
                  <select class="master-data-page__select" formControlName="facilityId">
                    <option [ngValue]="null">— All facilities (global) —</option>
                    @for (facility of facilities(); track facility.id) {
                      <option [ngValue]="facility.id">{{ facility.name }}</option>
                    }
                  </select>
                </label>

                <label class="master-data-page__field">
                  Sequence Type <span class="master-data-page__required" aria-hidden="true">*</span>
                  <select class="master-data-page__select" formControlName="sequenceType">
                    @for (t of sequenceTypes; track t.value) {
                      <option [ngValue]="t.value">{{ t.label }}</option>
                    }
                  </select>
                </label>

                <gl-input label="Prefix" formControlName="prefix" [required]="true" placeholder="e.g. EMP-" />
                <gl-input label="Padding" type="number" formControlName="padding" [required]="true" placeholder="5" />
                <gl-input label="Starting Value" type="number" formControlName="startingValue" [required]="true" placeholder="1" />

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingSequence()" [disabled]="sequenceForm.invalid" (pressed)="createSequence()">
                    Add Sequence
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">Numbering Sequences</h2>
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showInactiveSequences()" (change)="toggleShowInactiveSequences()" />
                  Show inactive
                </label>
              </div>

              @if (sequences().length === 0) {
                <p class="master-data-page__empty">No numbering sequences yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Facility</th>
                        <th>Type</th>
                        <th>Prefix</th>
                        <th>Next Value</th>
                        <th>Padding</th>
                        <th>Status</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (sequence of sequences(); track sequence.id) {
                        <tr>
                          <td>{{ sequence.facilityName ?? 'All facilities' }}</td>
                          <td>{{ sequenceTypeLabel(sequence.sequenceType) }}</td>
                          <td class="master-data-page__code">{{ sequence.prefix }}</td>
                          <td>{{ sequence.nextValue }}</td>
                          <td>{{ sequence.padding }}</td>
                          <td>{{ sequence.isActive ? 'Active' : 'Inactive' }}</td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="toggleSequenceActive(sequence)">
                              {{ sequence.isActive ? 'Deactivate' : 'Activate' }}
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
              <h2 class="master-data-page__card-title">{{ editingEosPolicyId() ? 'Edit End-of-Service Policy' : 'New End-of-Service Policy' }}</h2>

              <form [formGroup]="eosPolicyForm" (ngSubmit)="saveEosPolicy()" class="master-data-page__form">
                <label class="master-data-page__field">
                  Facility
                  <select class="master-data-page__select" formControlName="facilityId">
                    <option [ngValue]="null">— All facilities (global) —</option>
                    @for (facility of facilities(); track facility.id) {
                      <option [ngValue]="facility.id">{{ facility.name }}</option>
                    }
                  </select>
                </label>

                <gl-input label="Days Per Year" type="number" formControlName="daysPerYear" [required]="true" placeholder="e.g. 30" />

                <div class="master-data-page__form-actions">
                  @if (editingEosPolicyId()) {
                    <gl-button type="button" variant="secondary" (pressed)="cancelEditEosPolicy()">Cancel</gl-button>
                  }
                  <gl-button [loading]="savingEosPolicy()" [disabled]="eosPolicyForm.invalid" (pressed)="saveEosPolicy()">
                    {{ editingEosPolicyId() ? 'Update' : 'Create' }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">End-of-Service Policies</h2>
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showInactiveEosPolicies()" (change)="toggleShowInactiveEosPolicies()" />
                  Show inactive
                </label>
              </div>

              @if (eosPolicies().length === 0) {
                <p class="master-data-page__empty">No end-of-service policies yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Facility</th>
                        <th>Days / Year</th>
                        <th>Status</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (policy of eosPolicies(); track policy.id) {
                        <tr (click)="editEosPolicy(policy)" class="master-data-page__row">
                          <td>{{ policy.facilityName ?? 'All facilities' }}</td>
                          <td>{{ policy.daysPerYear }}</td>
                          <td>{{ policy.isActive ? 'Active' : 'Inactive' }}</td>
                          <td class="master-data-page__actions-col" (click)="$event.stopPropagation()">
                            <gl-button variant="ghost" (pressed)="toggleEosPolicyActive(policy)">
                              {{ policy.isActive ? 'Deactivate' : 'Activate' }}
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
  private readonly formBuilder = inject(FormBuilder);

  protected readonly sequenceTypes = NUMBERING_SEQUENCE_TYPES;
  protected readonly activeTab = signal<SettingsTab>('bankAccounts');
  protected readonly facilities = signal<Facility[]>([]);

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

  protected readonly bankAccountForm = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null, Validators.required],
    bankName: ['', Validators.required],
    accountNumber: ['', Validators.required],
    iban: [''],
  });

  protected readonly sequenceForm = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null],
    sequenceType: [0, Validators.required],
    prefix: ['', Validators.required],
    padding: [4, [Validators.required, Validators.min(1)]],
    startingValue: [1, [Validators.required, Validators.min(0)]],
  });

  protected readonly eosPolicyForm = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null],
    daysPerYear: [21, [Validators.required, Validators.min(0)]],
  });

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.loadBankAccounts();
    this.loadSequences();
    this.loadEosPolicies();
  }

  protected sequenceTypeLabel(value: number): string {
    return this.sequenceTypes.find((t) => t.value === value)?.label ?? String(value);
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
    this.bankAccountForm.controls.facilityId.disable();
  }

  protected cancelEditBankAccount(): void {
    this.editingBankAccountId.set(null);
    this.bankAccountForm.controls.facilityId.enable();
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
        this.toastService.success(nextActive ? 'Bank account activated.' : 'Bank account deactivated.');
        this.loadBankAccounts();
      },
      error: () => this.toastService.error('Failed to update bank account status.'),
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
        this.toastService.success(editingId ? 'Bank account updated.' : 'Bank account created.');
        this.savingBankAccount.set(false);
        this.cancelEditBankAccount();
        this.loadBankAccounts();
      },
      error: () => {
        this.toastService.error('Failed to save bank account.');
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
        this.toastService.success(nextActive ? 'Numbering sequence activated.' : 'Numbering sequence deactivated.');
        this.loadSequences();
      },
      error: () => this.toastService.error('Failed to update numbering sequence status.'),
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
          sequenceType: value.sequenceType,
          prefix: value.prefix,
          padding: value.padding,
          startingValue: value.startingValue,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Numbering sequence created.');
          this.sequenceForm.reset({ facilityId: null, sequenceType: 0, padding: 4, startingValue: 1 });
          this.creatingSequence.set(false);
          this.loadSequences();
        },
        error: () => {
          this.toastService.error('Failed to create numbering sequence.');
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

  protected editEosPolicy(policy: EndOfServicePolicy): void {
    this.editingEosPolicyId.set(policy.id);
    this.eosPolicyForm.patchValue({
      facilityId: policy.facilityId,
      daysPerYear: policy.daysPerYear,
    });
    this.eosPolicyForm.controls.facilityId.disable();
  }

  protected cancelEditEosPolicy(): void {
    this.editingEosPolicyId.set(null);
    this.eosPolicyForm.controls.facilityId.enable();
    this.eosPolicyForm.reset({ facilityId: null, daysPerYear: 21 });
  }

  protected toggleShowInactiveEosPolicies(): void {
    this.showInactiveEosPolicies.update((value) => !value);
    this.loadEosPolicies();
  }

  protected toggleEosPolicyActive(policy: EndOfServicePolicy): void {
    const nextActive = !policy.isActive;

    this.endOfServicePolicyService.setActive(policy.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Policy activated.' : 'Policy deactivated.');
        this.loadEosPolicies();
      },
      error: () => this.toastService.error('Failed to update policy status.'),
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
      ? this.endOfServicePolicyService.update({ id: editingId, daysPerYear: value.daysPerYear })
      : this.endOfServicePolicyService.create(
          { facilityId: value.facilityId, daysPerYear: value.daysPerYear },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(editingId ? 'Policy updated.' : 'Policy created.');
        this.savingEosPolicy.set(false);
        this.cancelEditEosPolicy();
        this.loadEosPolicies();
      },
      error: () => {
        this.toastService.error('Failed to save policy.');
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
