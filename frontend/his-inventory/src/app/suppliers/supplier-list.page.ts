import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent,
  ButtonComponent,
  ConfirmDialogService,
  InputComponent,
  ToastService,
} from '@greenland/his-shared';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Supplier } from './supplier.models';
import { SupplierService } from './supplier.service';

@Component({
  selector: 'his-inventory-supplier-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, InventoryNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="supplier-page">
        <h1>Suppliers</h1>

        <form [formGroup]="form" (ngSubmit)="create()" class="supplier-page__inline-form">
          <gl-input label="Code" formControlName="code" />
          <gl-input label="Name" formControlName="name" />
          <gl-input label="Contact Email" formControlName="contactEmail" />
          <gl-input label="Contact Phone" formControlName="contactPhone" />
          <gl-button [loading]="creating()" [disabled]="form.invalid">Add Supplier</gl-button>
        </form>

        <ul class="supplier-page__list">
          @for (supplier of suppliers(); track supplier.id) {
            <li class="supplier-page__list-row">
              <span>{{ supplier.code }} — {{ supplier.name }}</span>
              <gl-button variant="ghost" (pressed)="deactivate(supplier)">Deactivate</gl-button>
            </li>
          } @empty {
            <li>No suppliers yet.</li>
          }
        </ul>
      </div>
    </gl-app-shell-layout>
  `,
})
export class SupplierListPage {
  private readonly supplierService = inject(SupplierService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly suppliers = signal<Supplier[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    contactEmail: [''],
    contactPhone: [''],
  });

  constructor() {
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

  protected async deactivate(supplier: Supplier): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Deactivate supplier',
      message: `Deactivate "${supplier.name}"? It will no longer appear when creating purchase orders.`,
      confirmLabel: 'Deactivate',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.supplierService.setActive(supplier.id, false).subscribe({
      next: () => {
        this.toastService.success('Supplier deactivated.');
        this.load();
      },
      error: () => this.toastService.error('Failed to deactivate supplier.'),
    });
  }

  private load(): void {
    this.supplierService.list().subscribe((suppliers) => this.suppliers.set(suppliers));
  }
}
