import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable, Subject, debounceTime } from 'rxjs';
import { AppShellLayoutComponent, ConfirmDialogService, PermissionService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Supplier } from './supplier.models';
import { SupplierService } from './supplier.service';

@Component({
  selector: 'his-inventory-supplier-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    RouterLink,
    FormsModule,
    ReactiveFormsModule,
    InventoryNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    DialogModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="supplier-page">
        <header class="supplier-page__header">
          <div>
            <h1>Suppliers</h1>
            <p class="supplier-page__subtitle">Manage supplier records used on purchase orders.</p>
          </div>
          @if (permissionService.hasPermission('inventory:suppliers:write')) {
            <p-button icon="pi pi-plus" label="New Supplier" (onClick)="openNewSupplierDialog()" />
          }
        </header>

        <p-dialog
          [(visible)]="supplierDialogVisible"
          (onHide)="cancelEditSupplier()"
          [modal]="true"
          [style]="{ width: '28rem' }"
          [header]="editingSupplierId() ? 'Edit Supplier' : 'New Supplier'"
        >
          <p class="supplier-page__hint">Suppliers are the vendors items are purchased from; they appear as choices when creating purchase orders.</p>
          <form [formGroup]="form" (ngSubmit)="saveSupplier()" class="supplier-page__form">
            @if (!editingSupplierId()) {
              <label class="supplier-page__field">
                Code <span class="supplier-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
            }
            <label class="supplier-page__field">
              Name <span class="supplier-page__required" aria-hidden="true">*</span>
              <input pInputText formControlName="name" />
            </label>
            <label class="supplier-page__field">
              Name (Arabic)
              <input pInputText formControlName="arabicName" class="gl-rtl-field" placeholder="اسم المورد" />
            </label>
            <label class="supplier-page__field">
              Contact Email
              <input pInputText type="email" formControlName="contactEmail" />
            </label>
            <label class="supplier-page__field">
              Contact Phone
              <input pInputText formControlName="contactPhone" />
            </label>

            <div class="supplier-page__form-actions">
              @if (editingSupplierId()) {
                <p-button severity="secondary" [text]="true" label="Cancel" (onClick)="supplierDialogVisible.set(false)" />
              }
              <p-button
                type="submit"
                [loading]="creating()"
                [disabled]="form.invalid"
                [label]="editingSupplierId() ? 'Save Changes' : 'Add Supplier'"
              />
            </div>
          </form>
        </p-dialog>

        <p-card>
            <ng-template #header>
              <div class="supplier-page__card-header">
                <span class="supplier-page__card-title">Suppliers</span>
                <label class="supplier-page__toggle" for="supplier-show-inactive">
                  <p-checkbox
                    inputId="supplier-show-inactive"
                    [ngModel]="showInactive()"
                    (ngModelChange)="toggleShowInactive()"
                    [binary]="true"
                  />
                  Show inactive
                </label>
              </div>
            </ng-template>

            <p-iconfield class="supplier-page__search">
              <p-inputicon styleClass="pi pi-search" />
              <input
                pInputText
                placeholder="Search suppliers..."
                [ngModel]="search()"
                (ngModelChange)="onSearchChange($event)"
                [ngModelOptions]="{ standalone: true }"
              />
            </p-iconfield>

            <p-table [value]="suppliers()" dataKey="id" [rowHover]="true" styleClass="inventory-table">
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
                  <td>
                    <p-tag [severity]="supplier.isActive ? 'success' : 'secondary'" [value]="supplier.isActive ? 'Active' : 'Inactive'" />
                  </td>
                  <td class="supplier-page__actions-col">
                    <p-button
                      severity="secondary"
                      [text]="true"
                      icon="pi pi-chart-bar"
                      label="Scorecard"
                      [routerLink]="['/suppliers', supplier.id, 'scorecard']"
                    />
                    @if (permissionService.hasPermission('inventory:suppliers:write')) {
                      <p-button severity="secondary" [text]="true" icon="pi pi-pencil" (onClick)="startEditSupplier(supplier)" />
                      <p-button
                        severity="secondary"
                        [text]="true"
                        [label]="supplier.isActive ? 'Deactivate' : 'Activate'"
                        (onClick)="toggleActive(supplier)"
                      />
                    }
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr>
                  <td colspan="6">
                    <div class="supplier-page__empty">
                      <span class="inventory-empty__icon"><i class="pi pi-truck" aria-hidden="true"></i></span>
                      <p class="inventory-empty__title">No suppliers yet</p>
                      <p class="inventory-empty__subtitle">Add one using the 'New Supplier' button above.</p>
                    </div>
                  </td>
                </tr>
              </ng-template>
            </p-table>
          </p-card>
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
  protected readonly permissionService = inject(PermissionService);

  protected readonly suppliers = signal<Supplier[]>([]);
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);
  protected readonly search = signal('');
  protected readonly editingSupplierId = signal<string | null>(null);
  protected readonly supplierDialogVisible = signal(false);

  private readonly searchChanged = new Subject<string>();

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
    contactEmail: [''],
    contactPhone: [''],
  });

  constructor() {
    this.load();

    this.searchChanged.pipe(debounceTime(300)).subscribe((search) => {
      this.search.set(search);
      this.load();
    });
  }

  protected onSearchChange(search: string): void {
    this.searchChanged.next(search);
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
    this.load();
  }

  protected openNewSupplierDialog(): void {
    this.cancelEditSupplier();
    this.supplierDialogVisible.set(true);
  }

  protected startEditSupplier(supplier: Supplier): void {
    this.editingSupplierId.set(supplier.id);
    this.form.patchValue({
      code: supplier.code,
      name: supplier.name,
      arabicName: supplier.arabicName ?? '',
      contactEmail: supplier.contactEmail ?? '',
      contactPhone: supplier.contactPhone ?? '',
    });
    this.supplierDialogVisible.set(true);
  }

  protected cancelEditSupplier(): void {
    this.editingSupplierId.set(null);
    this.form.reset();
  }

  protected saveSupplier(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    const editingId = this.editingSupplierId();
    this.creating.set(true);

    const request$: Observable<unknown> = editingId
      ? this.supplierService.update({
          id: editingId,
          name: value.name,
          arabicName: value.arabicName || null,
          contactEmail: value.contactEmail || null,
          contactPhone: value.contactPhone || null,
        })
      : this.supplierService.create(
          {
            code: value.code,
            name: value.name,
            arabicName: value.arabicName || null,
            contactEmail: value.contactEmail || null,
            contactPhone: value.contactPhone || null,
          },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(editingId ? 'Supplier updated.' : 'Supplier created.');
        this.form.reset();
        this.editingSupplierId.set(null);
        this.creating.set(false);
        this.supplierDialogVisible.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(editingId ? 'Failed to update supplier.' : 'Failed to create supplier.');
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
    this.supplierService.list(this.showInactive(), this.search() || null).subscribe((suppliers) => this.suppliers.set(suppliers));
  }
}
