import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, ToastService,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { DEPENDENT_RELATIONSHIPS, EmployeeDependent } from './employee-dependents.models';
import { EmployeeDependentService } from './employee-dependents.service';

@Component({
  selector: 'his-hr-employee-dependents-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    DynamicFormComponent,
    FormsModule,
    SelectModule,
    DataTableCellDirective,
    DataTableComponent,
    TagModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'employeeDependents.list.title' | translate }}</h1>

        <section class="master-data-page__card">
          <h2 class="master-data-page__card-title">{{ 'employeeDependents.list.employee' | translate }}</h2>
          <label class="master-data-page__field" for="dependent-employee">
            {{ 'employeeDependents.list.employee' | translate }}
            <p-select
              inputId="dependent-employee"
              [(ngModel)]="selectedEmployeeIdInput"
              [ngModelOptions]="{ standalone: true }"
              (ngModelChange)="onEmployeeChange()"
              [options]="employeeOptions()"
              optionLabel="label"
              optionValue="value"
              [placeholder]="'employeeDependents.list.selectEmployeePlaceholder' | translate"
              [showClear]="true"
              [filter]="true"
              fluid
            />
          </label>
        </section>

        @if (selectedEmployeeIdInput) {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'employeeDependents.list.newDependentTitle' | translate }}</h2>

              <form (ngSubmit)="create()" class="master-data-page__form">
                <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">
                    {{ 'employeeDependents.list.addDependent' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <gl-data-table
              [items]="dependents()"
              [columns]="columns()"
              [lazy]="false"
              [rowKey]="'id'"
              [title]="'employeeDependents.list.dependentsTitle' | translate"
              [rowActions]="rowActions()"
            >
              <ng-template glCell="status" let-d>
                <p-tag [severity]="d.isActive ? 'success' : 'secondary'" [value]="(d.isActive ? 'common.active' : 'common.inactive') | translate" />
              </ng-template>
            </gl-data-table>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class EmployeeDependentsPage {
  private readonly dependentService = inject(EmployeeDependentService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly relationshipOptions = computed(() => {
    this.translate.currentLang();
    return DEPENDENT_RELATIONSHIPS.map((r) => ({ value: r.value, label: this.translate.instant(`employeeDependents.relationshipTypes.${r.translationKey}`) }));
  });
  protected readonly relationshipFieldOptions = computed<readonly FieldOption[]>(() => this.relationshipOptions().map((r) => ({ id: String(r.value), label: r.label })));
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((e) => ({ label: `${e.employeeNumber} — ${e.fullName}`, value: e.id })));
  protected readonly dependents = signal<EmployeeDependent[]>([]);
  protected readonly creating = signal(false);

  protected readonly columns = computed<DataTableColumn<EmployeeDependent>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'name', header: this.translate.instant('common.name'), alwaysVisible: true, cell: (row) => row.fullName },
      { key: 'relationship', header: this.translate.instant('employeeDependents.list.relationship'), cell: (row) => this.relationshipLabel(row.relationship) },
      { key: 'dateOfBirth', header: this.translate.instant('employeeDependents.list.dateOfBirth'), cell: (row) => row.dateOfBirth ?? '—' },
      { key: 'nationalId', header: this.translate.instant('employeeDependents.list.nationalId'), cell: (row) => row.nationalId ?? '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<EmployeeDependent>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('common.deactivate'),
        visible: (row) => row.isActive,
        onClick: (row) => this.toggleActive(row),
      },
      {
        icon: 'pi pi-check',
        label: this.translate.instant('common.activate'),
        visible: (row) => !row.isActive,
        onClick: (row) => this.toggleActive(row),
      },
    ];
  });

  protected selectedEmployeeIdInput: string | null = null;

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'fullName', fieldType: 'text', required: true },
    { key: 'relationship', fieldType: 'select' },
    { key: 'dateOfBirth', fieldType: 'date' },
    { key: 'nationalId', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup({ id: 'employee-dependent', fields: EmployeeDependentsPage.FIELDS }, { relationship: '0' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'employee-dependent',
      fields: [
        { ...EmployeeDependentsPage.FIELDS[0], label: this.translate.instant('employeeDependents.list.fullName') },
        { ...EmployeeDependentsPage.FIELDS[1], label: this.translate.instant('employeeDependents.list.relationship'), props: { options: this.relationshipFieldOptions() } },
        { ...EmployeeDependentsPage.FIELDS[2], label: this.translate.instant('employeeDependents.list.dateOfBirth') },
        { ...EmployeeDependentsPage.FIELDS[3], label: this.translate.instant('employeeDependents.list.nationalId'), props: { placeholder: this.translate.instant('employeeDependents.list.optionalPlaceholder') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
  }

  protected onEmployeeChange(): void {
    this.dependents.set([]);
    this.loadDependents();
  }

  private loadDependents(): void {
    if (this.selectedEmployeeIdInput) {
      this.dependentService.list(this.selectedEmployeeIdInput).subscribe((dependents) => this.dependents.set([...dependents]));
    }
  }

  protected create(): void {
    if (this.form.invalid || !this.selectedEmployeeIdInput) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.dependentService
      .create(
        {
          employeeId: this.selectedEmployeeIdInput,
          fullName: value.fullName,
          relationship: Number(value.relationship),
          dateOfBirth: value.dateOfBirth || null,
          nationalId: value.nationalId || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('employeeDependents.toast.added'));
          this.form.reset({ relationship: '0', dateOfBirth: '', nationalId: '' });
          this.creating.set(false);
          this.loadDependents();
        },
        error: () => {
          this.toastService.error(this.translate.instant('employeeDependents.toast.addFailed'));
          this.creating.set(false);
        },
      });
  }

  protected relationshipLabel(name: string): string {
    const relationship = DEPENDENT_RELATIONSHIPS.find((r) => r.name === name);
    return relationship ? this.translate.instant(`employeeDependents.relationshipTypes.${relationship.translationKey}`) : name;
  }

  protected toggleActive(dependent: EmployeeDependent): void {
    const nextActive = !dependent.isActive;

    this.dependentService.setActive(dependent.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'employeeDependents.toast.activated' : 'employeeDependents.toast.deactivated'));
        this.loadDependents();
      },
      error: () => this.toastService.error(this.translate.instant('employeeDependents.toast.updateStatusFailed')),
    });
  }
}
