import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, FormDialogComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { WORK_AUTHORIZATION_STATUSES, WORK_AUTHORIZATION_TYPES, WorkAuthorization } from './work-authorization.models';
import { WorkAuthorizationService } from './work-authorization.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-work-authorization-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, DynamicFormComponent, FormDialogComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-list">
        <header class="contract-list__header">
          <h1>{{ 'workAuthorizations.list.title' | translate }}</h1>
          <gl-button (pressed)="openCreate()">{{ 'workAuthorizations.list.new' | translate }}</gl-button>
        </header>

        <div class="contract-list__filters">
          <gl-input
            [label]="'workAuthorizations.list.searchEmployee' | translate"
            [placeholder]="'workAuthorizations.list.searchPlaceholder' | translate"
            [ngModel]="employeeSearch()"
            (ngModelChange)="onEmployeeSearchChange($event)"
          />

          @if (employeeOptions().length > 0) {
            <label class="contract-list__field">
              {{ 'workAuthorizations.list.matches' | translate }}
              <select
                class="contract-list__select"
                [ngModel]="null"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="onEmployeeOptionSelected($event)"
              >
                <option [ngValue]="null">{{ 'workAuthorizations.list.selectEmployee' | translate }}</option>
                @for (e of employeeOptions(); track e.id) {
                  <option [ngValue]="e.id">{{ e.fullName }} ({{ e.employeeNumber }})</option>
                }
              </select>
            </label>
          }

          @if (selectedEmployeeLabel()) {
            <gl-button variant="secondary" (pressed)="clearEmployeeFilter()">
              {{ translate.instant('workAuthorizations.list.filteringLabel', { name: selectedEmployeeLabel() }) }}
            </gl-button>
          }

          <label class="contract-list__field">
            {{ 'common.status' | translate }}
            <select class="contract-list__select" [ngModel]="status()" (ngModelChange)="onStatusChange($event)">
              <option [ngValue]="null">{{ 'workAuthorizations.list.allStatuses' | translate }}</option>
              @for (s of statusOptions(); track s.value) {
                <option [ngValue]="s.value">{{ s.label }}</option>
              }
            </select>
          </label>

          <gl-button variant="secondary" (pressed)="loadExpiring()">{{ 'workAuthorizations.list.showExpiring' | translate }}</gl-button>
          @if (showingExpiring()) {
            <gl-button variant="secondary" (pressed)="clearExpiring()">{{ 'workAuthorizations.list.clear' | translate }}</gl-button>
          }
        </div>

        <div class="contract-list__table-wrap">
          <table class="contract-list__table">
            <thead>
              <tr>
                <th>{{ 'workAuthorizations.list.columnEmployee' | translate }}</th>
                <th>{{ 'common.type' | translate }}</th>
                <th>{{ 'workAuthorizations.list.columnDocumentNumber' | translate }}</th>
                <th>{{ 'workAuthorizations.list.columnIssuingAuthority' | translate }}</th>
                <th>{{ 'workAuthorizations.list.columnSponsor' | translate }}</th>
                <th>{{ 'workAuthorizations.list.columnExpiration' | translate }}</th>
                <th>{{ 'workAuthorizations.list.columnVersion' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
              </tr>
            </thead>
            <tbody>
              @if (loading()) {
                <tr><td colspan="8" class="contract-list__loading">{{ 'workAuthorizations.list.loading' | translate }}</td></tr>
              } @else if (workAuthorizationRows().length === 0) {
                <tr><td colspan="8" class="contract-list__loading">{{ 'workAuthorizations.list.noResults' | translate }}</td></tr>
              } @else {
                @for (wa of workAuthorizationRows(); track wa.id) {
                  <tr (click)="open(wa)" class="contract-list__row">
                    <td>{{ wa.employeeName }} ({{ wa.employeeNumber }})</td>
                    <td>{{ wa.authorizationTypeLabel }}</td>
                    <td class="contract-list__code">{{ wa.documentNumber }}</td>
                    <td>{{ wa.issuingAuthority }}</td>
                    <td>{{ wa.sponsorName ?? '—' }}</td>
                    <td>{{ wa.expirationDate ?? '—' }}</td>
                    <td>{{ translate.instant('workAuthorizations.list.versionLabel', { version: wa.version }) }}</td>
                    <td>
                      <span class="contract-list__badge" [class]="'contract-list__badge--' + badgeTone(wa.status)">{{ wa.statusLabel }}</span>
                    </td>
                  </tr>
                }
              }
            </tbody>
          </table>
        </div>

        @if (totalCount() > 0) {
          <div class="contract-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
            <span class="contract-list__pager-label">{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
          </div>
        }
      </div>

      <gl-form-dialog
        [visible]="showDialog()"
        (visibleChange)="showDialog.set($event)"
        [header]="'workAuthorizations.form.newTitle' | translate"
        [saving]="saving()"
        [saveDisabled]="!formState.valid()"
        [saveLabel]="'common.save' | translate"
        [cancelLabel]="'common.cancel' | translate"
        (save)="save()"
        (cancelled)="showDialog.set(false)"
      >
        <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
      </gl-form-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: '../requisitions/requisition-list.page.scss',
})
export class WorkAuthorizationListPage {
  private readonly workAuthorizationService = inject(WorkAuthorizationService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly statusOptions = computed(() => {
    this.translate.currentLang();
    return WORK_AUTHORIZATION_STATUSES.map((s) => ({ label: this.translate.instant(`workAuthorizations.statuses.${s.translationKey}`), value: s.name }));
  });
  protected readonly typeOptions = computed(() => {
    this.translate.currentLang();
    return WORK_AUTHORIZATION_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`workAuthorizations.types.${t.translationKey}`) }));
  });
  protected readonly typeFieldOptions = computed<readonly FieldOption[]>(() => this.typeOptions().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly workAuthorizations = signal<WorkAuthorization[]>([]);
  protected readonly workAuthorizationRows = computed(() => {
    this.translate.currentLang();
    return this.workAuthorizations().map((wa) => ({
      ...wa,
      statusLabel: this.lookupLabel(WORK_AUTHORIZATION_STATUSES, wa.status, 'workAuthorizations.statuses'),
      authorizationTypeLabel: this.lookupLabel(WORK_AUTHORIZATION_TYPES, wa.authorizationType, 'workAuthorizations.types'),
    }));
  });
  protected readonly status = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);
  protected readonly showingExpiring = signal(false);

  protected readonly employeeSearch = signal('');
  protected readonly employeeOptions = signal<Employee[]>([]);
  protected readonly selectedEmployeeId = signal<string | null>(null);
  protected readonly selectedEmployeeLabel = signal<string | null>(null);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: `${e.fullName} (${e.employeeNumber})` })));
  protected readonly showDialog = signal(false);
  protected readonly saving = signal(false);

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'authorizationType', fieldType: 'select', required: true },
    { key: 'documentNumber', fieldType: 'text', required: true },
    { key: 'issuingAuthority', fieldType: 'text', required: true },
    { key: 'sponsorName', fieldType: 'text' },
    { key: 'issueDate', fieldType: 'date' },
    { key: 'expirationDate', fieldType: 'date' },
    { key: 'notes', fieldType: 'textarea' },
  ];

  protected readonly form = buildFormGroup({ id: 'work-authorization', fields: WorkAuthorizationListPage.FIELDS }, { authorizationType: '1' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'work-authorization',
      fields: [
        { ...WorkAuthorizationListPage.FIELDS[0], label: this.translate.instant('workAuthorizations.form.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('workAuthorizations.form.selectEmployee') } },
        { ...WorkAuthorizationListPage.FIELDS[1], label: this.translate.instant('common.type'), props: { options: this.typeFieldOptions() } },
        { ...WorkAuthorizationListPage.FIELDS[2], label: this.translate.instant('workAuthorizations.form.documentNumber') },
        { ...WorkAuthorizationListPage.FIELDS[3], label: this.translate.instant('workAuthorizations.form.issuingAuthority') },
        { ...WorkAuthorizationListPage.FIELDS[4], label: this.translate.instant('workAuthorizations.form.sponsorName') },
        { ...WorkAuthorizationListPage.FIELDS[5], label: this.translate.instant('workAuthorizations.form.issueDate') },
        { ...WorkAuthorizationListPage.FIELDS[6], label: this.translate.instant('workAuthorizations.form.expirationDate') },
        { ...WorkAuthorizationListPage.FIELDS[7], label: this.translate.instant('workAuthorizations.form.notes') },
      ],
    };
  });

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.load();
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
  }

  protected onEmployeeSearchChange(value: string): void {
    this.employeeSearch.set(value);
    clearTimeout(this.searchDebounce);

    if (value.trim().length < 2) {
      this.employeeOptions.set([]);
      return;
    }

    this.searchDebounce = setTimeout(() => {
      this.employeeService.list(null, null, value.trim(), false, 1, 10).subscribe((page) => this.employeeOptions.set([...page.items]));
    }, 300);
  }

  protected onEmployeeOptionSelected(employeeId: string | null): void {
    if (!employeeId) {
      return;
    }

    const employee = this.employeeOptions().find((e) => e.id === employeeId);
    this.selectedEmployeeId.set(employeeId);
    this.selectedEmployeeLabel.set(employee ? `${employee.fullName} (${employee.employeeNumber})` : employeeId);
    this.employeeSearch.set('');
    this.employeeOptions.set([]);
    this.pageNumber.set(1);
    this.showingExpiring.set(false);
    this.load();
  }

  protected clearEmployeeFilter(): void {
    this.selectedEmployeeId.set(null);
    this.selectedEmployeeLabel.set(null);
    this.pageNumber.set(1);
    this.load();
  }

  protected onStatusChange(value: string | null): void {
    this.status.set(value);
    this.pageNumber.set(1);
    this.showingExpiring.set(false);
    this.load();
  }

  protected loadExpiring(): void {
    this.showingExpiring.set(true);
    this.pageNumber.set(1);
    this.loading.set(true);

    this.workAuthorizationService.expiring(90, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.workAuthorizations.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('workAuthorizations.toast.loadExpiringFailed'));
        this.loading.set(false);
      },
    });
  }

  protected clearExpiring(): void {
    this.showingExpiring.set(false);
    this.pageNumber.set(1);
    this.load();
  }

  protected previousPage(): void {
    if (this.pageNumber() > 1) {
      this.pageNumber.update((page) => page - 1);

      if (this.showingExpiring()) {
        this.loadExpiring();
      } else {
        this.load();
      }
    }
  }

  protected nextPage(): void {
    if (this.pageNumber() < this.totalPages()) {
      this.pageNumber.update((page) => page + 1);

      if (this.showingExpiring()) {
        this.loadExpiring();
      } else {
        this.load();
      }
    }
  }

  protected open(wa: WorkAuthorization): void {
    this.router.navigate(['/work-authorizations', wa.id]);
  }

  protected openCreate(): void {
    this.form.reset({
      employeeId: null,
      authorizationType: '1',
      documentNumber: '',
      issuingAuthority: '',
      sponsorName: null,
      issueDate: null,
      expirationDate: null,
      notes: null,
    });
    this.showDialog.set(true);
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

    this.workAuthorizationService
      .create(
        {
          employeeId: value.employeeId,
          authorizationType: Number(value.authorizationType),
          documentNumber: value.documentNumber,
          issuingAuthority: value.issuingAuthority,
          sponsorName: value.sponsorName,
          issueDate: value.issueDate,
          expirationDate: value.expirationDate,
          notes: value.notes,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('workAuthorizations.toast.created'));
          this.saving.set(false);
          this.showDialog.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('workAuthorizations.toast.saveFailed'));
          this.saving.set(false);
        },
      });
  }

  private load(): void {
    this.loading.set(true);

    this.workAuthorizationService.list(this.selectedEmployeeId(), this.status(), true, this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.workAuthorizations.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('workAuthorizations.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }

  private lookupLabel(entries: ReadonlyArray<{ name: string; translationKey: string }>, name: string, namespace: string): string {
    const match = entries.find((e) => e.name === name);
    return match ? this.translate.instant(`${namespace}.${match.translationKey}`) : name;
  }
}
