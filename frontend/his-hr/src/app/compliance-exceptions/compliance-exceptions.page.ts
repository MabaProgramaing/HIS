import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { COMPLIANCE_EXCEPTION_STATUSES, ComplianceException, complianceExceptionStatusTranslationKey } from './compliance-exception.models';
import { ComplianceExceptionService } from './compliance-exception.service';

@Component({
  selector: 'his-hr-compliance-exceptions-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, DynamicFormComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'complianceExceptions.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'complianceExceptions.list.newTitle' | translate }}</h2>

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">
                  {{ 'complianceExceptions.list.addException' | translate }}
                </gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">{{ 'complianceExceptions.list.title' | translate }}</h2>
              <label class="master-data-page__field">
                {{ 'common.status' | translate }}
                <select class="master-data-page__select" [ngModel]="status()" (ngModelChange)="onStatusChange($event)">
                  <option [ngValue]="null">{{ 'complianceExceptions.list.allStatuses' | translate }}</option>
                  @for (s of statusOptions(); track s.value) {
                    <option [ngValue]="s.value">{{ s.label }}</option>
                  }
                </select>
              </label>
            </div>

            @if (exceptions().length === 0) {
              <p class="master-data-page__empty">{{ 'complianceExceptions.list.noResults' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>{{ 'complianceExceptions.list.columnRequirement' | translate }}</th>
                      <th>{{ 'complianceExceptions.list.columnApprover' | translate }}</th>
                      <th>{{ 'complianceExceptions.list.columnStart' | translate }}</th>
                      <th>{{ 'complianceExceptions.list.columnExpiration' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (exception of exceptions(); track exception.id) {
                      <tr>
                        <td>
                          {{ exception.requirement }}
                          @if (exception.riskDescription) {
                            <br /><span style="color: var(--gl-color-text-muted); font-size: var(--gl-font-size-sm);">
                              {{ 'complianceExceptions.list.riskPrefix' | translate }} {{ exception.riskDescription }}
                            </span>
                          }
                        </td>
                        <td>{{ exception.approverEmployeeName }}</td>
                        <td class="master-data-page__code">{{ exception.startDate }}</td>
                        <td class="master-data-page__code">{{ exception.expirationDate }}</td>
                        <td>
                          <span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(exception.status)">
                            {{ statusLabel(exception.status) }}
                          </span>
                          @if (exception.status === 'Revoked' && exception.revocationReason) {
                            <br /><span style="color: var(--gl-color-text-muted); font-size: var(--gl-font-size-sm);">{{ exception.revocationReason }}</span>
                          }
                        </td>
                        <td class="master-data-page__actions-col">
                          @if (exception.status === 'Active') {
                            @if (revokingId() === exception.id) {
                              <div style="display: flex; align-items: center; gap: var(--gl-space-2);">
                                <gl-input [multiline]="true"
                                  [placeholder]="'complianceExceptions.list.revocationReasonPlaceholder' | translate"
                                  [ngModel]="revokeReasonInput()"
                                  [ngModelOptions]="{ standalone: true }"
                                  (ngModelChange)="revokeReasonInput.set($event)"
                                />
                                <gl-button
                                  variant="danger"
                                  [disabled]="!revokeReasonInput().trim()"
                                  [loading]="revoking()"
                                  (pressed)="confirmRevoke(exception.id)"
                                >
                                  {{ 'complianceExceptions.list.confirm' | translate }}
                                </gl-button>
                                <gl-button variant="ghost" (pressed)="cancelRevoke()">{{ 'common.cancel' | translate }}</gl-button>
                              </div>
                            } @else {
                              <gl-button variant="ghost" (pressed)="startRevoke(exception.id)">{{ 'complianceExceptions.list.revoke' | translate }}</gl-button>
                            }
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../public-holidays/public-holidays.page.scss',
})
export class ComplianceExceptionsPage {
  private readonly complianceExceptionService = inject(ComplianceExceptionService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly badgeTone = statusBadgeTone;

  protected readonly statusOptions = computed(() => {
    this.translate.currentLang();
    return COMPLIANCE_EXCEPTION_STATUSES.map((s) => ({ value: s.value, label: this.translate.instant(`complianceExceptions.statuses.${s.translationKey}`) }));
  });
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: `${e.fullName} (${e.employeeNumber})` })));
  protected readonly exceptions = signal<ComplianceException[]>([]);
  protected readonly status = signal<string | null>(null);
  protected readonly creating = signal(false);
  protected readonly revoking = signal(false);
  protected readonly revokingId = signal<string | null>(null);
  protected readonly revokeReasonInput = signal('');

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'requirement', fieldType: 'textarea', required: true },
    { key: 'reason', fieldType: 'textarea', required: true },
    { key: 'approverEmployeeId', fieldType: 'select', required: true },
    { key: 'riskDescription', fieldType: 'textarea' },
    { key: 'compensatingControl', fieldType: 'textarea' },
    { key: 'startDate', fieldType: 'date', required: true },
    { key: 'expirationDate', fieldType: 'date', required: true },
  ];

  protected readonly form = buildFormGroup({ id: 'compliance-exception', fields: ComplianceExceptionsPage.FIELDS });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'compliance-exception',
      fields: [
        { ...ComplianceExceptionsPage.FIELDS[0], label: this.translate.instant('complianceExceptions.list.requirement'), props: { placeholder: 'e.g. Annual fire-safety training' } },
        { ...ComplianceExceptionsPage.FIELDS[1], label: this.translate.instant('complianceExceptions.list.reason') },
        { ...ComplianceExceptionsPage.FIELDS[2], label: this.translate.instant('complianceExceptions.list.approver'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('complianceExceptions.list.selectEmployee') } },
        { ...ComplianceExceptionsPage.FIELDS[3], label: this.translate.instant('complianceExceptions.list.riskDescription') },
        { ...ComplianceExceptionsPage.FIELDS[4], label: this.translate.instant('complianceExceptions.list.compensatingControl') },
        { ...ComplianceExceptionsPage.FIELDS[5], label: this.translate.instant('complianceExceptions.list.startDate') },
        { ...ComplianceExceptionsPage.FIELDS[6], label: this.translate.instant('complianceExceptions.list.expirationDate') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadExceptions();
  }

  protected statusLabel(value: string): string {
    return this.translate.instant(`complianceExceptions.statuses.${complianceExceptionStatusTranslationKey(value)}`);
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.approverEmployeeId === null) {
      return;
    }

    this.creating.set(true);

    this.complianceExceptionService
      .create({
        requirement: value.requirement,
        reason: value.reason,
        approverEmployeeId: value.approverEmployeeId,
        riskDescription: value.riskDescription,
        compensatingControl: value.compensatingControl,
        startDate: value.startDate,
        expirationDate: value.expirationDate,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('complianceExceptions.toast.created'));
          this.form.reset();
          this.creating.set(false);
          this.loadExceptions();
        },
        error: () => {
          this.toastService.error(this.translate.instant('complianceExceptions.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected onStatusChange(value: string | null): void {
    this.status.set(value);
    this.loadExceptions();
  }

  protected startRevoke(id: string): void {
    this.revokingId.set(id);
    this.revokeReasonInput.set('');
  }

  protected cancelRevoke(): void {
    this.revokingId.set(null);
    this.revokeReasonInput.set('');
  }

  protected confirmRevoke(id: string): void {
    const reason = this.revokeReasonInput().trim();

    if (!reason) {
      return;
    }

    this.revoking.set(true);

    this.complianceExceptionService.revoke(id, reason).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('complianceExceptions.toast.revoked'));
        this.revoking.set(false);
        this.cancelRevoke();
        this.loadExceptions();
      },
      error: () => {
        this.toastService.error(this.translate.instant('complianceExceptions.toast.revokeFailed'));
        this.revoking.set(false);
      },
    });
  }

  private loadExceptions(): void {
    this.complianceExceptionService.list(this.status(), 1, 100).subscribe({
      next: (page) => this.exceptions.set([...page.items]),
      error: () => this.toastService.error(this.translate.instant('complianceExceptions.toast.loadFailed')),
    });
  }
}
