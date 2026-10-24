import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable, Subject, debounceTime } from 'rxjs';
import {ConfirmDialogService, LocalizedNamePipe, PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { MenuItem } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { ListExportRequest } from '../shared/list-export.service';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryRowActionsComponent } from '../shared/inventory-row-actions.component';
import { Supplier } from './supplier.models';
import { SupplierService } from './supplier.service';

@Component({
  selector: 'his-inventory-supplier-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryListPageComponent,
    InventoryFormDialogComponent,
    InventoryRowActionsComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    TableModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page [title]="'nav.suppliers' | translate" [subtitle]="'suppliers.list.subtitle' | translate">
      @if (permissionService.hasPermission('inventory:suppliers:write')) {
        <p-button
          actions
          icon="pi pi-plus"
          [label]="'suppliers.list.newButton' | translate"
          (onClick)="openNewSupplierDialog()"
        />
      }

      <his-inventory-form-dialog
        [(visible)]="supplierDialogVisible"
        [header]="(editingSupplierId() ? 'suppliers.list.editSupplier' : 'suppliers.list.newButton') | translate"
        [saving]="creating()"
        [submitDisabled]="form.invalid"
        [error]="saveError()"
        [submitLabel]="(editingSupplierId() ? 'suppliers.list.saveChanges' : 'suppliers.list.addSupplier') | translate"
        (submitted)="saveSupplier()"
        (cancelled)="cancelEditSupplier()"
      >
        <p class="inventory-section-hint">{{ 'suppliers.list.dialogHint' | translate }}</p>

        <div [formGroup]="form" class="inventory-control-grid">
          @if (!editingSupplierId()) {
            <label class="inventory-field" for="supplier-code">
              {{ 'common.code' | translate }} <span aria-hidden="true">*</span>
              <input id="supplier-code" pInputText formControlName="code" [placeholder]="'suppliers.codePlaceholder' | translate" />
            </label>
          }
          <label class="inventory-field" for="supplier-name">
            {{ 'common.name' | translate }} <span aria-hidden="true">*</span>
            <input id="supplier-name" pInputText formControlName="name" [placeholder]="'suppliers.namePlaceholder' | translate" />
          </label>
          <label class="inventory-field" for="supplier-arabic-name">
            {{ 'items.form.nameArLabel' | translate }}
            <input id="supplier-arabic-name" pInputText formControlName="arabicName" class="gl-rtl-field" [placeholder]="'suppliers.arabicNamePlaceholder' | translate" />
          </label>
          <label class="inventory-field" for="supplier-email">
            {{ 'suppliers.list.contactEmail' | translate }}
            <input id="supplier-email" pInputText type="email" formControlName="contactEmail" />
          </label>
          <label class="inventory-field" for="supplier-phone">
            {{ 'suppliers.list.contactPhone' | translate }}
            <input id="supplier-phone" pInputText formControlName="contactPhone" />
          </label>
        </div>
      </his-inventory-form-dialog>

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="suppliers().length"
        [error]="loadError()"
        [filterSummary]="filterSummary()"
        [exportRequest]="exportRequest()"
        (retry)="reload()"
        (clearFilters)="clearFilters()"
      >
        <ng-container filters>
          <p-iconfield class="supplier-page__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'suppliers.list.searchPlaceholder' | translate"
              [attr.aria-label]="'suppliers.list.searchPlaceholder' | translate"
              [ngModel]="search()"
              (ngModelChange)="onSearchChange($event)"
              [ngModelOptions]="{ standalone: true }"
            />
          </p-iconfield>

          <label class="inventory-checkbox" for="supplier-show-inactive">
            <p-checkbox
              inputId="supplier-show-inactive"
              [ngModel]="showInactive()"
              (ngModelChange)="toggleShowInactive()"
              [binary]="true"
            />
            {{ 'suppliers.list.showInactive' | translate }}
          </label>
        </ng-container>

        <p-table [value]="suppliers()" [loading]="loading()" dataKey="id" [rowHover]="true" styleClass="inventory-table">
          <ng-template #header>
            <tr>
              <th>{{ 'common.name' | translate }}</th>
              <th>{{ 'suppliers.list.email' | translate }}</th>
              <th>{{ 'suppliers.list.phone' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
              <th></th>
            </tr>
          </ng-template>
          <ng-template #body let-supplier>
            <tr>
              <td>
                <div class="inventory-identity">
                  <span class="inventory-identity__primary">{{ supplier.code }}</span>
                  <span class="inventory-identity__secondary">{{ supplier.name | localizedName: supplier.arabicName }}</span>
                </div>
              </td>
              <td>{{ supplier.contactEmail || '&mdash;' }}</td>
              <td>{{ supplier.contactPhone || '&mdash;' }}</td>
              <td>
                <p-tag
                  [severity]="supplier.isActive ? 'success' : 'secondary'"
                  [value]="supplier.isActive ? ('common.active' | translate) : ('common.inactive' | translate)"
                />
              </td>
              <td>
                <!-- Four text buttons per row put more chrome in the table than data. They are all
                     one-per-row actions, which is what the shared kebab is for. -->
                <his-inventory-row-actions [items]="rowActions(supplier)" />
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="5">
                <div class="inventory-empty">
                  <span class="inventory-empty__icon"><i class="pi pi-truck" aria-hidden="true"></i></span>
                  <p class="inventory-empty__title">{{ 'suppliers.list.emptyTitle' | translate }}</p>
                  <p class="inventory-empty__subtitle">{{ 'suppliers.list.emptySubtitle' | translate }}</p>
                </div>
              </td>
            </tr>
          </ng-template>
        </p-table>
      </his-inventory-list-page>
    </his-inventory-page>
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
  protected readonly loading = signal(false);

  /**
   * A failed load in place of the table, with a retry. This page previously had no error handler on
   * its load at all -- a failure left the previous rows on screen with nothing to say they were
   * stale, which is worse than an empty table.
   */
  protected readonly loadError = signal<string | null>(null);

  /** A failed save, shown inside the dialog the person is still looking at. */
  protected readonly saveError = signal<string | null>(null);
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

  /** The same list and filters the page loads, for the frame's Export CSV. */
  protected readonly exportRequest = computed<ListExportRequest>(() => ({
    path: '/inventory/suppliers',
    name: 'suppliers',
    params: { includeInactive: this.showInactive(), search: this.search() || undefined },
  }));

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
    this.saveError.set(null);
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
        this.saveError.set(this.translate.instant(editingId ? 'suppliers.list.updateError' : 'suppliers.list.createError'));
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

  /** What is narrowing the list, so a short list is explicable without re-reading each control. */
  protected readonly filterSummary = computed(() => {
    const chips: string[] = [];

    if (this.search()) {
      chips.push(`${this.translate.instant('common.search')}: ${this.search()}`);
    }

    if (this.showInactive()) {
      chips.push(this.translate.instant('suppliers.list.showInactive'));
    }

    return chips;
  });

  /**
   * The per-row actions, as a menu. Two are navigations and two change the record, so the
   * destructive-ish deactivate sits last behind its existing confirmation.
   */
  protected rowActions(supplier: Supplier): MenuItem[] {
    const items: MenuItem[] = [
      {
        label: this.translate.instant('suppliers.list.scorecard'),
        icon: 'pi pi-chart-bar',
        routerLink: ['/suppliers', supplier.id, 'scorecard'],
      },
      {
        label: this.translate.instant('supplierItems.title'),
        icon: 'pi pi-book',
        routerLink: ['/suppliers', supplier.id, 'catalog'],
      },
    ];

    if (this.permissionService.hasPermission('inventory:suppliers:write')) {
      items.push({
        label: this.translate.instant('common.edit'),
        icon: 'pi pi-pencil',
        command: () => this.startEditSupplier(supplier),
      });
      items.push({
        label: this.translate.instant(supplier.isActive ? 'items.form.deactivate' : 'items.form.activate'),
        icon: supplier.isActive ? 'pi pi-ban' : 'pi pi-check',
        styleClass: supplier.isActive ? 'inventory-menu-item--danger' : undefined,
        command: () => void this.toggleActive(supplier),
      });
    }

    return items;
  }

  protected clearFilters(): void {
    this.search.set('');
    this.showInactive.set(false);
    this.load();
  }

  protected reload(): void {
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.loadError.set(null);

    this.supplierService.list(this.showInactive(), this.search() || null).subscribe({
      next: (suppliers) => {
        this.suppliers.set(suppliers);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('suppliers.list.loadError'));
        this.loading.set(false);
      },
    });
  }
}
