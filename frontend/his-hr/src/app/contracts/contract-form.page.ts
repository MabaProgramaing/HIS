import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CONTRACT_REVISION_TYPES, CONTRACT_STATUSES, CONTRACT_TYPES, Contract } from './contract.models';
import { ContractService } from './contract.service';

@Component({
  selector: 'his-hr-contract-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, DynamicFormComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-form">
        <h1>{{ translate.instant(isEditMode() ? 'contracts.form.editTitle' : 'contracts.form.newTitle', { number: contractNumber() }) }}</h1>

        @if (isEditMode() && status()) {
          <div class="contract-form__status-bar">
            <span>{{ 'common.status' | translate }}: <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(status())">{{ statusLabel() }}</span> ({{ translate.instant('contracts.form.versionLabel', { version: version() }) }})</span>
            <div class="contract-form__status-actions">
              @if (status() === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="activate()">{{ 'contracts.form.activateButton' | translate }}</gl-button>
              }
              @if (status() === 'Active') {
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="suspend()">{{ 'contracts.form.suspendButton' | translate }}</gl-button>
              }
              @if (status() === 'Suspended') {
                <gl-button [loading]="actionLoading()" (pressed)="reactivate()">{{ 'contracts.form.reactivateButton' | translate }}</gl-button>
              }
            </div>
          </div>
        }

        @if (isEditMode() && (status() === 'Active' || status() === 'Suspended')) {
          <div class="contract-form__card contract-form__actions-card">
            <div class="contract-form__section-title">{{ 'contracts.form.sectionSignatures' | translate }}</div>
            <div class="contract-form__row">
              <gl-input [label]="'contracts.form.employeeSignedBy' | translate" [(ngModel)]="employeeSignedByInput" [ngModelOptions]="{ standalone: true }" />
              <gl-button
                variant="secondary"
                [disabled]="!!employeeSignedAt() || !employeeSignedByInput"
                [loading]="actionLoading()"
                (pressed)="signAsEmployee()"
              >
                {{ employeeSignButtonLabel() }}
              </gl-button>
            </div>
            <div class="contract-form__row">
              <gl-input [label]="'contracts.form.hrSignedBy' | translate" [(ngModel)]="hrSignedByInput" [ngModelOptions]="{ standalone: true }" />
              <gl-button
                variant="secondary"
                [disabled]="!!hrSignedAt() || !hrSignedByInput"
                [loading]="actionLoading()"
                (pressed)="signAsHr()"
              >
                {{ hrSignButtonLabel() }}
              </gl-button>
            </div>

            @if (status() === 'Active') {
              <div class="contract-form__section-title">{{ 'contracts.form.sectionExtend' | translate }}</div>
              <div class="contract-form__row">
                <gl-input
                  [label]="'contracts.form.newEndDate' | translate"
                  type="date"
                  placeholder="YYYY-MM-DD"
                  [(ngModel)]="extendDateInput"
                  [ngModelOptions]="{ standalone: true }"
                />
                <gl-button variant="secondary" [disabled]="!extendDateInput" [loading]="actionLoading()" (pressed)="extend()">{{ 'contracts.form.extendButton' | translate }}</gl-button>
              </div>

              <div class="contract-form__section-title">{{ 'contracts.form.sectionTerminate' | translate }}</div>
              <div class="contract-form__row">
                <gl-input
                  [label]="'contracts.form.terminationDate' | translate"
                  type="date"
                  placeholder="YYYY-MM-DD"
                  [(ngModel)]="terminateDateInput"
                  [ngModelOptions]="{ standalone: true }"
                />
                <gl-input [multiline]="true" [label]="'contracts.form.reason' | translate" [(ngModel)]="terminateReasonInput" [ngModelOptions]="{ standalone: true }" />
              </div>
              <gl-button variant="danger" [disabled]="!terminateDateInput" [loading]="actionLoading()" (pressed)="terminate()">
                {{ 'contracts.form.terminateButton' | translate }}
              </gl-button>

              <div class="contract-form__section-title">{{ 'contracts.form.sectionRevise' | translate }}</div>
              <gl-button variant="secondary" (pressed)="revising.set(!revising())">
                {{ (revising() ? 'contracts.form.cancelRevision' : 'contracts.form.startRevision') | translate }}
              </gl-button>

              @if (revising()) {
                <form (ngSubmit)="submitRevision()" class="contract-form__revise">
                  <pf-dynamic-form [definition]="reviseDefinition()" [form]="reviseForm" />
                  <gl-button [loading]="actionLoading()" [disabled]="!reviseFormState.valid()" (pressed)="submitRevision()">{{ 'contracts.form.createRevisionButton' | translate }}</gl-button>
                </form>
              }
            }
          </div>
        }

        @if (!isEditMode() || status() === 'Draft') {
          <form (ngSubmit)="save()" class="contract-form__card">
            <div class="contract-form__section-title">{{ 'contracts.form.sectionParties' | translate }}</div>
            <pf-dynamic-form [definition]="partiesDefinition()" [form]="form" />

            <div class="contract-form__section-title">{{ 'contracts.form.sectionTerms' | translate }}</div>
            <pf-dynamic-form [definition]="termsDefinition()" [form]="form" />

            <div class="contract-form__section-title">{{ 'contracts.form.sectionCompensation' | translate }}</div>
            <pf-dynamic-form [definition]="compensationDefinition()" [form]="form" />

            <div class="contract-form__section-title">{{ 'contracts.form.sectionClauses' | translate }}</div>
            <pf-dynamic-form [definition]="clausesDefinition()" [form]="form" />

            <div class="contract-form__actions">
              <gl-button variant="secondary" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
              <gl-button [loading]="saving()" [disabled]="!formState.valid()" (pressed)="save()">{{ 'common.save' | translate }}</gl-button>
            </div>
          </form>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './contract-form.page.scss',
})
export class ContractFormPage {
  private readonly contractService = inject(ContractService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly translate = inject(TranslateService);

  protected readonly badgeTone = statusBadgeTone;

  protected readonly contractTypes = computed(() => {
    this.translate.currentLang();
    return CONTRACT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`contracts.types.${t.translationKey}`) }));
  });
  protected readonly revisionTypes = computed(() => {
    this.translate.currentLang();
    return CONTRACT_REVISION_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`contracts.revisionTypes.${t.translationKey}`) }));
  });
  protected readonly contractTypeFieldOptions = computed<readonly FieldOption[]>(() => this.contractTypes().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly revisionTypeFieldOptions = computed<readonly FieldOption[]>(() => this.revisionTypes().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly statusLabel = computed(() => {
    this.translate.currentLang();
    const current = this.status();
    if (!current) {
      return '';
    }
    const match = CONTRACT_STATUSES.find((s) => s.name === current);
    return match ? this.translate.instant(`contracts.statuses.${match.translationKey}`) : current;
  });
  protected readonly employeeSignButtonLabel = computed(() => {
    this.translate.currentLang();
    const at = this.employeeSignedAt();
    return at ? this.translate.instant('contracts.form.signedOn', { date: at }) : this.translate.instant('contracts.form.signAsEmployee');
  });
  protected readonly hrSignButtonLabel = computed(() => {
    this.translate.currentLang();
    const at = this.hrSignedAt();
    return at ? this.translate.instant('contracts.form.signedOn', { date: at }) : this.translate.instant('contracts.form.signAsHr');
  });
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() =>
    this.employees().map((e) => ({ id: e.id, label: `${e.fullName} (${e.employeeNumber})` })),
  );
  protected readonly saving = signal(false);
  protected readonly actionLoading = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly status = signal<string | null>(null);
  protected readonly version = signal(1);
  protected readonly contractNumber = signal('');
  protected readonly employeeSignedAt = signal<string | null>(null);
  protected readonly hrSignedAt = signal<string | null>(null);
  protected readonly revising = signal(false);

  protected employeeSignedByInput = '';
  protected hrSignedByInput = '';
  protected extendDateInput = '';
  protected terminateDateInput = '';
  protected terminateReasonInput = '';

  private contractId: string | null = null;

  private static readonly PARTIES_FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'contractNumber', fieldType: 'text', required: true },
  ];
  private static readonly TERMS_FIELDS: readonly FieldDefinition[] = [
    { key: 'contractType', fieldType: 'select', required: true },
    { key: 'startDate', fieldType: 'date', required: true },
    { key: 'endDate', fieldType: 'date' },
    { key: 'probationMonths', fieldType: 'number' },
    { key: 'noticePeriodDays', fieldType: 'number' },
    { key: 'workHoursPerWeek', fieldType: 'number' },
  ];
  private static readonly COMPENSATION_FIELDS: readonly FieldDefinition[] = [
    { key: 'baseSalary', fieldType: 'number' },
    { key: 'allowancesTotal', fieldType: 'number' },
    { key: 'currency', fieldType: 'text' },
  ];
  private static readonly CLAUSES_FIELD: FieldDefinition = { key: 'clauses', fieldType: 'textarea' };

  private static readonly REVISE_FIELDS: readonly FieldDefinition[] = [
    { key: 'newContractNumber', fieldType: 'text', required: true },
    { key: 'revisionType', fieldType: 'select', required: true },
    { key: 'contractType', fieldType: 'select', required: true },
    { key: 'startDate', fieldType: 'date', required: true },
    { key: 'endDate', fieldType: 'date' },
    { key: 'baseSalary', fieldType: 'number' },
  ];

  protected readonly form = buildFormGroup(
    {
      id: 'contract-form',
      fields: [
        ...ContractFormPage.PARTIES_FIELDS,
        ...ContractFormPage.TERMS_FIELDS,
        ...ContractFormPage.COMPENSATION_FIELDS,
        ContractFormPage.CLAUSES_FIELD,
      ],
    },
    { contractType: '0' },
  );
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly reviseForm = buildFormGroup({ id: 'contract-revise-form', fields: ContractFormPage.REVISE_FIELDS }, { revisionType: '0', contractType: '0' });
  protected readonly reviseFormState = trackFormInstanceState(this.reviseForm);

  protected readonly partiesDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'contract-parties',
      fields: [
        { ...ContractFormPage.PARTIES_FIELDS[0], label: this.translate.instant('contracts.form.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('contracts.form.selectEmployee') } },
        { ...ContractFormPage.PARTIES_FIELDS[1], label: this.translate.instant('contracts.form.contractNumber') },
      ],
    };
  });

  protected readonly termsDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'contract-terms',
      fields: [
        { ...ContractFormPage.TERMS_FIELDS[0], label: this.translate.instant('contracts.form.contractType'), props: { options: this.contractTypeFieldOptions() } },
        { ...ContractFormPage.TERMS_FIELDS[1], label: this.translate.instant('contracts.form.startDate') },
        { ...ContractFormPage.TERMS_FIELDS[2], label: this.translate.instant('contracts.form.endDate'), props: { placeholder: this.translate.instant('contracts.form.endDatePlaceholder') } },
        { ...ContractFormPage.TERMS_FIELDS[3], label: this.translate.instant('contracts.form.probationMonths') },
        { ...ContractFormPage.TERMS_FIELDS[4], label: this.translate.instant('contracts.form.noticePeriodDays') },
        { ...ContractFormPage.TERMS_FIELDS[5], label: this.translate.instant('contracts.form.workHoursPerWeek') },
      ],
    };
  });

  protected readonly compensationDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'contract-compensation',
      fields: [
        { ...ContractFormPage.COMPENSATION_FIELDS[0], label: this.translate.instant('contracts.form.baseSalary') },
        { ...ContractFormPage.COMPENSATION_FIELDS[1], label: this.translate.instant('contracts.form.allowancesTotal') },
        { ...ContractFormPage.COMPENSATION_FIELDS[2], label: this.translate.instant('common.currency'), props: { placeholder: 'e.g. USD' } },
      ],
    };
  });

  protected readonly clausesDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'contract-clauses',
      fields: [{ ...ContractFormPage.CLAUSES_FIELD, label: '', props: { rows: 4, placeholder: this.translate.instant('contracts.form.clausesPlaceholder') } }],
    };
  });

  protected readonly reviseDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'contract-revise',
      fields: [
        { ...ContractFormPage.REVISE_FIELDS[0], label: this.translate.instant('contracts.form.newContractNumber') },
        { ...ContractFormPage.REVISE_FIELDS[1], label: this.translate.instant('contracts.form.revisionType'), props: { options: this.revisionTypeFieldOptions() } },
        { ...ContractFormPage.REVISE_FIELDS[2], label: this.translate.instant('contracts.form.contractType'), props: { options: this.contractTypeFieldOptions() } },
        { ...ContractFormPage.REVISE_FIELDS[3], label: this.translate.instant('contracts.form.startDate') },
        { ...ContractFormPage.REVISE_FIELDS[4], label: this.translate.instant('contracts.form.endDate'), props: { placeholder: this.translate.instant('contracts.form.endDatePlaceholder') } },
        { ...ContractFormPage.REVISE_FIELDS[5], label: this.translate.instant('contracts.form.baseSalary') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.contractId = id;
        this.isEditMode.set(true);
        this.form.controls['employeeId'].disable();
        this.form.controls['contractNumber'].disable();
        this.load();
      } else {
        this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
      }
    });
  }

  private load(): void {
    if (!this.contractId) {
      return;
    }

    this.revising.set(false);
    this.contractService.getById(this.contractId).subscribe((contract) => this.applyContract(contract));
  }

  private applyContract(contract: Contract): void {
    this.status.set(contract.status);
    this.version.set(contract.version);
    this.contractNumber.set(contract.contractNumber);
    this.employeeSignedAt.set(contract.employeeSignedAt);
    this.hrSignedAt.set(contract.hrSignedAt);

    this.form.patchValue({
      employeeId: contract.employeeId,
      contractNumber: contract.contractNumber,
      contractType: String(this.contractTypeValue(contract.contractType)),
      startDate: contract.startDate,
      endDate: contract.endDate,
      probationMonths: contract.probationMonths,
      noticePeriodDays: contract.noticePeriodDays,
      baseSalary: contract.baseSalary,
      allowancesTotal: contract.allowancesTotal,
      workHoursPerWeek: contract.workHoursPerWeek,
      currency: contract.currency,
      clauses: contract.clauses,
    });

    this.employees.set([
      {
        id: contract.employeeId,
        fullName: contract.employeeName,
        employeeNumber: contract.employeeNumber,
      } as Employee,
    ]);
  }

  private contractTypeValue(name: string): number {
    return CONTRACT_TYPES.find((t) => t.name === name)?.value ?? 0;
  }

  protected cancel(): void {
    this.router.navigate(['/contracts']);
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.employeeId === null) {
      return;
    }

    this.saving.set(true);

    if (this.isEditMode() && this.contractId) {
      this.contractService
        .update({
          id: this.contractId,
          contractType: Number(value.contractType),
          startDate: value.startDate,
          endDate: value.endDate,
          probationMonths: value.probationMonths,
          noticePeriodDays: value.noticePeriodDays,
          baseSalary: value.baseSalary,
          allowancesTotal: value.allowancesTotal,
          workHoursPerWeek: value.workHoursPerWeek,
          currency: value.currency,
          clauses: value.clauses,
        })
        .subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('contracts.toast.updated'));
            this.load();
            this.saving.set(false);
          },
          error: () => {
            this.toastService.error(this.translate.instant('contracts.toast.saveFailed'));
            this.saving.set(false);
          },
        });
      return;
    }

    this.contractService
      .create(
        {
          contractNumber: value.contractNumber,
          employeeId: value.employeeId,
          positionId: (this.employees().find((e) => e.id === value.employeeId)?.currentPositionId as string) ?? '',
          contractType: Number(value.contractType),
          startDate: value.startDate,
          endDate: value.endDate,
          probationMonths: value.probationMonths,
          noticePeriodDays: value.noticePeriodDays,
          baseSalary: value.baseSalary,
          allowancesTotal: value.allowancesTotal,
          workHoursPerWeek: value.workHoursPerWeek,
          currency: value.currency,
          clauses: value.clauses,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('contracts.toast.created'));
          this.router.navigate(['/contracts']);
        },
        error: () => {
          this.toastService.error(this.translate.instant('contracts.toast.saveFailed'));
          this.saving.set(false);
        },
      });
  }

  protected activate(): void {
    this.runAction(this.contractService.activate(this.contractId as string), this.translate.instant('contracts.toast.activated'));
  }

  protected suspend(): void {
    this.runAction(this.contractService.suspend(this.contractId as string), this.translate.instant('contracts.toast.suspended'));
  }

  protected reactivate(): void {
    this.runAction(this.contractService.reactivate(this.contractId as string), this.translate.instant('contracts.toast.reactivated'));
  }

  protected signAsEmployee(): void {
    this.runAction(
      this.contractService.signAsEmployee(this.contractId as string, this.employeeSignedByInput),
      this.translate.instant('contracts.toast.signedAsEmployee'),
    );
  }

  protected signAsHr(): void {
    this.runAction(this.contractService.signAsHr(this.contractId as string, this.hrSignedByInput), this.translate.instant('contracts.toast.signedAsHr'));
  }

  protected extend(): void {
    this.runAction(this.contractService.extend(this.contractId as string, this.extendDateInput), this.translate.instant('contracts.toast.extended'));
  }

  protected terminate(): void {
    this.runAction(
      this.contractService.terminate(this.contractId as string, this.terminateDateInput, this.terminateReasonInput || null),
      this.translate.instant('contracts.toast.terminated'),
    );
  }

  protected submitRevision(): void {
    if (this.reviseForm.invalid || !this.contractId) {
      return;
    }

    const value = this.reviseForm.getRawValue();
    this.actionLoading.set(true);

    this.contractService
      .revise(
        {
          contractId: this.contractId,
          newContractNumber: value.newContractNumber,
          revisionType: Number(value.revisionType),
          contractType: Number(value.contractType),
          startDate: value.startDate,
          endDate: value.endDate,
          baseSalary: value.baseSalary,
          probationMonths: null,
          noticePeriodDays: null,
          allowancesTotal: null,
          workHoursPerWeek: null,
          clauses: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success(this.translate.instant('contracts.toast.revisionDrafted'));
          this.actionLoading.set(false);
          this.router.navigate(['/contracts', result.id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('contracts.toast.createRevisionFailed'));
          this.actionLoading.set(false);
        },
      });
  }

  private runAction(request$: import('rxjs').Observable<void>, successMessage: string): void {
    if (!this.contractId) {
      return;
    }

    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(successMessage);
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('contracts.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }
}
