import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CREDENTIAL_CATEGORIES, ClinicalPrivilege, PRIVILEGE_TYPES, PrivilegeRequest } from './privilege.models';
import { PrivilegeService } from './privilege.service';

type PrivilegesTab = 'catalog' | 'requests';

@Component({
  selector: 'his-hr-privileges-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Clinical Privileging</h1>

        <div class="master-data-page__tabs" role="tablist">
          <button type="button" role="tab" class="master-data-page__tab" [class.master-data-page__tab--active]="activeTab() === 'catalog'" (click)="activeTab.set('catalog')">
            Privilege Catalog
          </button>
          <button type="button" role="tab" class="master-data-page__tab" [class.master-data-page__tab--active]="activeTab() === 'requests'" (click)="activeTab.set('requests')">
            Privilege Requests
          </button>
        </div>

        @if (activeTab() === 'catalog') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Privilege</h2>

              <form [formGroup]="catalogForm" (ngSubmit)="createCatalogEntry()" class="master-data-page__form">
                <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. APPY" />
                <gl-input label="Name" formControlName="name" [required]="true" placeholder="e.g. Perform appendectomy" />
                <gl-input label="Specialty" formControlName="specialty" />
                <label class="master-data-page__field">
                  Required Credential Category
                  <select class="master-data-page__select" formControlName="requiredCredentialCategory">
                    <option [ngValue]="null">— (none)</option>
                    @for (c of credentialCategories; track c.value) {
                      <option [ngValue]="c.value">{{ c.label }}</option>
                    }
                  </select>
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
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showInactiveCatalog()" (change)="toggleShowInactiveCatalog()" />
                  Show inactive
                </label>
              </div>

              @if (catalog().length === 0) {
                <p class="master-data-page__empty">No privileges defined yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Code</th>
                        <th>Name</th>
                        <th>Specialty</th>
                        <th>Status</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (p of catalog(); track p.id) {
                        <tr>
                          <td class="master-data-page__code">{{ p.code }}</td>
                          <td>{{ p.name }}</td>
                          <td>{{ p.specialty ?? '—' }}</td>
                          <td>{{ p.isActive ? 'Active' : 'Inactive' }}</td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="toggleCatalogActive(p)">
                              {{ p.isActive ? 'Deactivate' : 'Activate' }}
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

        @if (activeTab() === 'requests') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Privilege Request</h2>

              <form [formGroup]="requestForm" (ngSubmit)="createRequest()" class="master-data-page__form">
                <label class="master-data-page__field">
                  Employee <span aria-hidden="true">*</span>
                  <select class="master-data-page__select" formControlName="employeeId">
                    <option [ngValue]="null">Select employee...</option>
                    @for (employee of employees(); track employee.id) {
                      <option [ngValue]="employee.id">{{ employee.fullName }}</option>
                    }
                  </select>
                </label>
                <label class="master-data-page__field">
                  Privilege <span aria-hidden="true">*</span>
                  <select class="master-data-page__select" formControlName="clinicalPrivilegeId">
                    <option [ngValue]="null">Select privilege...</option>
                    @for (p of activeCatalog(); track p.id) {
                      <option [ngValue]="p.id">{{ p.name }}</option>
                    }
                  </select>
                </label>
                <label class="master-data-page__field">
                  Type <span aria-hidden="true">*</span>
                  <select class="master-data-page__select" formControlName="privilegeType">
                    @for (t of privilegeTypes; track t.value) {
                      <option [ngValue]="t.value">{{ t.label }}</option>
                    }
                  </select>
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

              @if (requests().length === 0) {
                <p class="master-data-page__empty">No privilege requests yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Employee</th>
                        <th>Privilege</th>
                        <th>Type</th>
                        <th>Status</th>
                        <th>Stage</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (r of requests(); track r.id) {
                        <tr (click)="openRequest(r)" class="master-data-page__row">
                          <td>{{ r.employeeName }}</td>
                          <td>{{ r.clinicalPrivilegeName }}</td>
                          <td>{{ r.privilegeType }}</td>
                          <td>{{ r.status }}</td>
                          <td>{{ r.currentApprovalStage ?? '—' }}</td>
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
  styleUrl: './privileges.page.scss',
})
export class PrivilegesPage {
  private readonly privilegeService = inject(PrivilegeService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly credentialCategories = CREDENTIAL_CATEGORIES;
  protected readonly privilegeTypes = PRIVILEGE_TYPES;
  protected readonly activeTab = signal<PrivilegesTab>('catalog');
  protected readonly catalog = signal<ClinicalPrivilege[]>([]);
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

  protected get activeCatalog(): () => ClinicalPrivilege[] {
    return () => this.catalog().filter((p) => p.isActive);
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
