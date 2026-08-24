import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { TableModule } from 'primeng/table';
import { CheckboxModule } from 'primeng/checkbox';
import {
  AppShellLayoutComponent,
  ButtonComponent,
  ConfirmDialogService,
  InputComponent,
  ToastService,
} from '@greenland/his-shared';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { StatusBadgeComponent } from '../shared/status-badge.component';
import { Supplier } from './supplier.models';
import { SupplierService } from './supplier.service';

@Component({
  selector: 'his-inventory-supplier-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    TableModule,
    CheckboxModule,
    InventoryNavComponent,
    EmptyStateComponent,
    StatusBadgeComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="supplier-page">
        <h1>Suppliers</h1>

        <div class="supplier-page__grid">
          <section class="supplier-page__card">
            <h2 class="supplier-page__card-title">New Supplier</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="supplier-page__form">
              <gl-input label="Code" formControlName="code" [required]="true" />
              <gl-input label="Name" formControlName="name" [required]="true" />
              <gl-input label="Contact Email" formControlName="contactEmail" type="email" />
              <gl-input label="Contact Phone" formControlName="contactPhone" />

              <div class="supplier-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Add Supplier</gl-button>
              </div>
            </form>
          </section>

          <section class="supplier-page__card">
            <div class="supplier-page__card-header">
              <h2 class="supplier-page__card-title">Suppliers</h2>
              <label class="supplier-page__toggle" for="supplier-show-inactive">
                <p-checkbox
                  inputId="supplier-show-inactive"
                  [binary]="true"
                  [ngModel]="showInactive()"
                  (onChange)="toggleShowInactive()"
                />
                Show inactive
              </label>
            </div>

            @if (suppliers().length === 0) {
              <his-inventory-empty-state icon="pi-truck" title="No suppliers yet" subtitle="Add one using the form on the left." />
            } @else {
              <p-table [value]="suppliers()">
                <ng-template #header>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Email</th>
                    <th>Phone</th>
                    <th>Status</th>
                    <th class="supplier-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-supplier>
                  <tr>
                    <td class="supplier-page__code">{{ supplier.code }}</td>
                    <td>{{ supplier.name }}</td>
                    <td>{{ supplier.contactEmail || '—' }}</td>
                    <td>{{ supplier.contactPhone || '—' }}</td>
                    <td><his-inventory-status-badge [isActive]="supplier.isActive" /></td>
                    <td class="supplier-page__actions-col">
                      <gl-button variant="ghost" (pressed)="toggleActive(supplier)">
                        {{ supplier.isActive ? 'Deactivate' : 'Activate' }}
                      </gl-button>
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './supplier-list.page.scss',
})
export class SupplierListPage {
  private readonly supplierService = inject(SupplierService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly suppliers = signal<Supplier[]>([]);
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    contactEmail: [''],
    contactPhone: [''],
  });

  constructor() {
    this.load();
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
    this.load();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.supplierService
      .create(
        {
          code: value.code,
          name: value.name,
          contactEmail: value.contactEmail || null,
          contactPhone: value.contactPhone || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Supplier created.');
          this.form.reset();
          this.creating.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to create supplier.');
          this.creating.set(false);
        },
      });
  }

  protected async toggleActive(supplier: Supplier): Promise<void> {
    const nextActive = !supplier.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: 'Deactivate supplier',
        message: `Deactivate "${supplier.name}"? It will no longer appear when creating purchase orders.`,
        confirmLabel: 'Deactivate',
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.supplierService.setActive(supplier.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Supplier activated.' : 'Supplier deactivated.');
        this.load();
      },
      error: () => this.toastService.error('Failed to update supplier status.'),
    });
  }

  private load(): void {
    this.supplierService.list(this.showInactive()).subscribe((suppliers) => this.suppliers.set(suppliers));
  }
}
