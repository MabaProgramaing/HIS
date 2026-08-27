import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CREDENTIAL_CATEGORIES, ClinicalPrivilege, PRIVILEGE_TYPES, PrivilegeRequest } from './privilege.models';
import { PrivilegeService } from './privilege.service';

type PrivilegesTab = 'catalog' | 'requests';

@Component({
  selector: 'his-hr-privileges-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    CheckboxModule,
    SelectModule,
    TableModule,
    TabsModule,
    TagModule,
    HrNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Clinical Privileging</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="catalog">Privilege Catalog</p-tab>
            <p-tab value="requests">Privilege Requests</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() === 'catalog') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Privilege</h2>

              <form [formGroup]="catalogForm" (ngSubmit)="createCatalogEntry()" class="master-data-page__form">
                <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. APPY" />
                <gl-input label="Name" formControlName="name" [required]="true" placeholder="e.g. Perform appendectomy" />
                <gl-input label="Specialty" formControlName="specialty" />
                <label class="master-data-page__field" for="privilege-credential-category">
                  Required Credential Category
                  <p-select
                    inputId="privilege-credential-category"
                    formControlName="requiredCredentialCategory"
                    [options]="credentialCategories"
                    optionLabel="label"
                    optionValue="value"
                    placeholder="— (none)"
                    [showClear]="true"
                    fluid
                  />
                </label>
                <gl-input label="Description" formControlName="description" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingCatalogEntry()" [disabled]="catalogForm.invalid" (pressed)="createCatalogEntry()">
                    Add Privilege
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">Privilege Catalog</h2>
                <label class="master-data-page__toggle" for="privilege-catalog-show-inactive">
                  <p-checkbox
                    inputId="privilege-catalog-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactiveCatalog()"
                    (onChange)="toggleShowInactiveCatalog()"
                  />
                  Show inactive
                </label>
              </div>

              <p-table [value]="catalog()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Specialty</th>
                    <th>Status</th>
                    <th class="master-data-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-p>
                  <tr>
                    <td class="master-data-page__code">{{ p.code }}</td>
                    <td>{{ p.name }}</td>
                    <td>{{ p.specialty ?? '—' }}</td>
                    <td><p-tag [severity]="p.isActive ? 'success' : 'secondary'" [value]="p.isActive ? 'Active' : 'Inactive'" /></td>
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="toggleCatalogActive(p)">
                        {{ p.isActive ? 'Deactivate' : 'Activate' }}
                      </gl-button>
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="5" class="master-data-page__empty">No privileges defined yet.</td></tr>
                </ng-template>
              </p-table>
            </section>
          </div>
        }

        @if (activeTab() === 'requests') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Privilege Request</h2>

              <form [formGroup]="requestForm" (ngSubmit)="createRequest()" class="master-data-page__form">
                <label class="master-data-page__field" for="privilege-request-employee">
                  Employee <span aria-hidden="true">*</span>
                  <p-select
                    inputId="privilege-request-employee"
                    formControlName="employeeId"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    placeholder="Select employee..."
                    [filter]="true"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="privilege-request-privilege">
                  Privilege <span aria-hidden="true">*</span>
                  <p-select
                    inputId="privilege-request-privilege"
                    formControlName="clinicalPrivilegeId"
                    [options]="activeCatalog()"
                    optionLabel="name"
                    optionValue="id"
                    placeholder="Select privilege..."
                    [filter]="true"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="privilege-request-type">
                  Type <span aria-hidden="true">*</span>
                  <p-select
                    inputId="privilege-request-type"
                    formControlName="privilegeType"
                    [options]="privilegeTypes"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <gl-input label="Justification" formControlName="justification" [required]="true" />
                <gl-input label="Supporting Evidence" formControlName="supportingEvidence" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingRequest()" [disabled]="requestForm.invalid" (pressed)="createRequest()">
                    Create Request
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Privilege Requests</h2>

              <p-table [value]="requests()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>Employee</th>
                    <th>Privilege</th>
                    <th>Type</th>
                    <th>Status</th>
                    <th>Stage</th>
                  </tr>
                </ng-template>
                <ng-template #body let-r>
                  <tr (click)="openRequest(r)" class="master-data-page__row">
                    <td>{{ r.employeeName }}</td>
                    <td>{{ r.clinicalPrivilegeName }}</td>
                    <td>{{ r.privilegeType }}</td>
                    <td>{{ r.status }}</td>
                    <td>{{ r.currentApprovalStage ?? '—' }}</td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="5" class="master-data-page__empty">No privilege requests yet.</td></tr>
                </ng-template>
              </p-table>
            </section>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './privileges.page.scss',
})
export class PrivilegesPage {
  private readonly privilegeService = inject(PrivilegeService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly credentialCategories = [...CREDENTIAL_CATEGORIES];
  protected readonly privilegeTypes = [...PRIVILEGE_TYPES];
  protected readonly activeTab = signal<PrivilegesTab>('catalog');
  protected readonly catalog = signal<ClinicalPrivilege[]>([]);
  protected readonly activeCatalog = computed(() => this.catalog().filter((p) => p.isActive));
  protected readonly requests = signal<PrivilegeRequest[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly showInactiveCatalog = signal(false);
  protected readonly creatingCatalogEntry = signal(false);
  protected readonly creatingRequest = signal(false);

  protected readonly catalogForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    specialty: [null as string | null],
    requiredCredentialCategory: [null as number | null],
    description: [null as string | null],
  });

  protected readonly requestForm = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    clinicalPrivilegeId: [null as string | null, Validators.required],
    privilegeType: [1, Validators.required],
    justification: ['', Validators.required],
    supportingEvidence: [null as string | null],
  });

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as PrivilegesTab);
    }
  }

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadCatalog();
    this.loadRequests();
  }

  protected toggleShowInactiveCatalog(): void {
    this.showInactiveCatalog.update((value) => !value);
    this.loadCatalog();
  }

  protected createCatalogEntry(): void {
    if (this.catalogForm.invalid) {
      return;
    }

    const value = this.catalogForm.getRawValue();
    this.creatingCatalogEntry.set(true);

    this.privilegeService.createCatalogEntry(value, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Privilege added.');
        this.creatingCatalogEntry.set(false);
        this.catalogForm.reset({ requiredCredentialCategory: null });
        this.loadCatalog();
      },
      error: () => {
        this.toastService.error('Failed to add privilege.');
        this.creatingCatalogEntry.set(false);
      },
    });
  }

  protected toggleCatalogActive(privilege: ClinicalPrivilege): void {
    const nextActive = !privilege.isActive;

    this.privilegeService.setCatalogEntryActive(privilege.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Privilege activated.' : 'Privilege deactivated.');
        this.loadCatalog();
      },
      error: () => this.toastService.error('Failed to update privilege status.'),
    });
  }

  protected createRequest(): void {
    if (this.requestForm.invalid) {
      return;
    }

    const value = this.requestForm.getRawValue();

    if (!value.employeeId || !value.clinicalPrivilegeId) {
      return;
    }

    this.creatingRequest.set(true);

    this.privilegeService
      .createRequest(
        {
          employeeId: value.employeeId,
          clinicalPrivilegeId: value.clinicalPrivilegeId,
          privilegeType: value.privilegeType,
          justification: value.justification,
          supportingEvidence: value.supportingEvidence,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success('Privilege request created.');
          this.creatingRequest.set(false);
          this.router.navigate(['/privileges/requests', result.id]);
        },
        error: () => {
          this.toastService.error('Failed to create privilege request.');
          this.creatingRequest.set(false);
        },
      });
  }

  protected openRequest(request: PrivilegeRequest): void {
    this.router.navigate(['/privileges/requests', request.id]);
  }

  private loadCatalog(): void {
    this.privilegeService.listCatalog(this.showInactiveCatalog()).subscribe((catalog) => this.catalog.set([...catalog]));
  }

  private loadRequests(): void {
    this.privilegeService.listRequests(null, null, 1, 50).subscribe((page) => this.requests.set([...page.items]));
  }
}
