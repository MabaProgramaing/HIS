import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { Supplier } from './supplier.models';
import { SupplierService } from './supplier.service';

@Component({
  selector: 'his-billing-supplier-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    InputTextModule,
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="supp-page">
        <header class="supp-page__header">
          <div>
            <h1>Suppliers</h1>
            <p class="supp-page__subtitle">AP supplier accounts.</p>
          </div>
        </header>

        <div class="supp-page__grid">
          <p-card header="New Supplier">
            <form [formGroup]="form" (ngSubmit)="save()" class="supp-page__form">
              <label class="supp-page__field">
                Code <span class="supp-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
              <label class="supp-page__field">
                Name <span class="supp-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <label class="supp-page__field">
                Email
                <input pInputText type="email" formControlName="email" />
              </label>
              <label class="supp-page__field">
                Payment Terms (days)
                <input pInputText type="number" min="0" formControlName="paymentTermsDays" />
              </label>
              <div class="supp-page__form-actions">
                <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" label="Add Supplier" />
              </div>
            </form>
          </p-card>

          <p-card>
            <ng-template #header>
              <div class="supp-page__card-header">
                <span class="supp-page__card-title">Suppliers</span>
                <label class="supp-page__toggle" for="supp-show-inactive">
                  <p-checkbox inputId="supp-show-inactive" [ngModel]="showInactive()" (ngModelChange)="toggleShowInactive()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
                  Show inactive
                </label>
              </div>
            </ng-template>

            @if (suppliers().length === 0) {
              <div class="supp-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-truck" aria-hidden="true"></i></span>
                <p class="billing-empty__title">No suppliers yet</p>
                <p class="billing-empty__subtitle">Add one using the form on the left.</p>
              </div>
            } @else {
              <p-table [value]="suppliers()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Email</th>
                    <th>Terms</th>
                    <th>Status</th>
                    <th class="supp-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-supplier>
                  <tr>
                    <td class="supp-page__code">{{ supplier.code }}</td>
                    <td>{{ supplier.name }}</td>
                    <td>{{ supplier.email }}</td>
                    <td>{{ supplier.paymentTermsDays }}d</td>
                    <td><p-tag [severity]="supplier.isActive ? 'success' : 'secondary'" [value]="supplier.isActive ? 'Active' : 'Inactive'" /></td>
                    <td class="supp-page__actions-col">
                      <p-button severity="secondary" [text]="true" [label]="supplier.isActive ? 'Deactivate' : 'Activate'" (onClick)="toggleActive(supplier)" />
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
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
    email: [''],
    paymentTermsDays: [30, [Validators.min(0)]],
  });

  constructor() {
    this.loadSuppliers();
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
    this.loadSuppliers();
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.supplierService.create({ ...value, email: value.email || null }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Supplier created.');
        this.form.reset({ paymentTermsDays: 30 });
        this.creating.set(false);
        this.loadSuppliers();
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
        message: `Deactivate "${supplier.name}"? It will no longer appear in pickers.`,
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
        this.loadSuppliers();
      },
      error: () => this.toastService.error('Failed to update supplier status.'),
    });
  }

  private loadSuppliers(): void {
    this.supplierService.list(this.showInactive()).subscribe((suppliers) => this.suppliers.set(suppliers));
  }
}
