import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable, Subject, debounceTime } from 'rxjs';
import { AppShellLayoutComponent, ConfirmDialogService, LocalizedNamePipe, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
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
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="supplier-page">
        <header class="supplier-page__header">
          <div>
            <h1>{{ 'nav.suppliers' | translate }}</h1>
            <p class="supplier-page__subtitle">{{ 'suppliers.list.subtitle' | translate }}</p>
          </div>
          @if (permissionService.hasPermission('inventory:suppliers:write')) {
            <p-button icon="pi pi-plus" [label]="'suppliers.list.newButton' | translate" (onClick)="openNewSupplierDialog()" />
          }
        </header>

        <p-dialog
          [(visible)]="supplierDialogVisible"
          (onHide)="cancelEditSupplier()"
          [modal]="true"
          [style]="{ width: '28rem' }"
          [header]="(editingSupplierId() ? 'suppliers.list.editSupplier' : 'suppliers.list.newButton') | translate"
        >
          <p class="supplier-page__hint">{{ 'suppliers.list.dialogHint' | translate }}</p>
          <form [formGroup]="form" (ngSubmit)="saveSupplier()" class="supplier-page__form">
            @if (!editingSupplierId()) {
              <label class="supplier-page__field">
                {{ 'common.code' | translate }} <span class="supplier-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
            }
            <label class="supplier-page__field">
              {{ 'common.name' | translate }} <span class="supplier-page__required" aria-hidden="true">*</span>
              <input pInputText formControlName="name" />
            </label>
            <label class="supplier-page__field">
              {{ 'items.form.nameArLabel' | translate }}
              <input pInputText formControlName="arabicName" class="gl-rtl-field" placeholder="اسم المورد" />
            </label>
            <label class="supplier-page__field">
              {{ 'suppliers.list.contactEmail' | translate }}
              <input pInputText type="email" formControlName="contactEmail" />
            </label>
            <label class="supplier-page__field">
              {{ 'suppliers.list.contactPhone' | translate }}
              <input pInputText formControlName="contactPhone" />
            </label>

            <div class="supplier-page__form-actions">
              @if (editingSupplierId()) {
                <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="supplierDialogVisible.set(false)" />
              }
              <p-button
                type="submit"
                [loading]="creating()"
                [disabled]="form.invalid"
                [label]="(editingSupplierId() ? 'suppliers.list.saveChanges' : 'suppliers.list.addSupplier') | translate"
              />
            </div>
          </form>
        </p-dialog>

        <p-card>
            <ng-template #header>
              <div class="supplier-page__card-header">
                <span class="supplier-page__card-title">{{ 'nav.suppliers' | translate }}</span>
                <label class="supplier-page__toggle" for="supplier-show-inactive">
                  <p-checkbox
                    inputId="supplier-show-inactive"
                    [ngModel]="showInactive()"
                    (ngModelChange)="toggleShowInactive()"
                    [binary]="true"
                  />
                  {{ 'suppliers.list.showInactive' | translate }}
                </label>
              </div>
            </ng-template>

            <p-iconfield class="supplier-page__search">
              <p-inputicon styleClass="pi pi-search" />
              <input
                pInputText
                [placeholder]="'suppliers.list.searchPlaceholder' | translate"
                [ngModel]="search()"
                (ngModelChange)="onSearchChange($event)"
                [ngModelOptions]="{ standalone: true }"
              />
            </p-iconfield>

            <p-table [value]="suppliers()" dataKey="id" [rowHover]="true" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.code' | translate }}</th>
                  <th>{{ 'common.name' | translate }}</th>
                  <th>{{ 'suppliers.list.email' | translate }}</th>
                  <th>{{ 'suppliers.list.phone' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th class="supplier-page__actions-col">{{ 'common.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-supplier>
                <tr>
                  <td class="supplier-page__code">{{ supplier.code }}</td>
                  <td>{{ supplier.name | localizedName: supplier.arabicName }}</td>
                  <td>{{ supplier.contactEmail || '—' }}</td>
                  <td>{{ supplier.contactPhone || '—' }}</td>
                  <td>
                    <p-tag
                      [severity]="supplier.isActive ? 'success' : 'secondary'"
                      [value]="supplier.isActive ? ('common.active' | translate) : ('common.inactive' | translate)"
                    />
                  </td>
                  <td class="supplier-page__actions-col">
                    <p-button
                      severity="secondary"
                      [text]="true"
                      icon="pi pi-chart-bar"
                      [label]="'suppliers.list.scorecard' | translate"
                      [routerLink]="['/suppliers', supplier.id, 'scorecard']"
                    />
                    <p-button
                      severity="secondary"
                      [text]="true"
                      icon="pi pi-book"
                      [label]="'supplierItems.title' | translate"
                      [routerLink]="['/suppliers', supplier.id, 'catalog']"
                    />
                    @if (permissionService.hasPermission('inventory:suppliers:write')) {
                      <p-button severity="secondary" [text]="true" icon="pi pi-pencil" (onClick)="startEditSupplier(supplier)" />
                      <p-button
                        severity="secondary"
                        [text]="true"
                        [label]="(supplier.isActive ? 'items.form.deactivate' : 'items.form.activate') | translate"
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
                      <p class="inventory-empty__title">{{ 'suppliers.list.emptyTitle' | translate }}</p>
                      <p class="inventory-empty__subtitle">{{ 'suppliers.list.emptySubtitle' | translate }}</p>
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
  private readonly translate = inject(TranslateService);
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
        this.toastService.success(this.translate.instant(editingId ? 'suppliers.list.updatedToast' : 'suppliers.list.createdToast'));
        this.form.reset();
        this.editingSupplierId.set(null);
        this.creating.set(false);
        this.supplierDialogVisible.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant(editingId ? 'suppliers.list.updateError' : 'suppliers.list.createError'));
        this.creating.set(false);
      },
    });
  }

  protected async toggleActive(supplier: Supplier): Promise<void> {
    const nextActive = !supplier.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('suppliers.list.deactivateConfirmTitle'),
        message: `${this.translate.instant('suppliers.list.deactivateConfirmMessagePrefix')} "${supplier.name}"? ${this.translate.instant('suppliers.list.deactivateConfirmMessageSuffix')}`,
        confirmLabel: this.translate.instant('items.form.deactivate'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.supplierService.setActive(supplier.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'suppliers.list.activatedToast' : 'suppliers.list.deactivatedToast'));
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('suppliers.list.statusUpdateError')),
    });
  }

  private load(): void {
    this.supplierService.list(this.showInactive(), this.search() || null).subscribe((suppliers) => this.suppliers.set(suppliers));
  }
}
