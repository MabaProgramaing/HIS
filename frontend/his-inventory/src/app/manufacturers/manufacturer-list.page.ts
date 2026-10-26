import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable, Subject, debounceTime } from 'rxjs';
import {
  ConfirmDialogService,
  DataTableCellDirective,
  DataTableComponent,
  LocalizedNamePipe,
  PermissionService,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { ListExportRequest } from '../shared/list-export.service';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { Manufacturer } from './manufacturer.models';
import { ManufacturerService } from './manufacturer.service';

/** P47: manufacturer / brand master data (spec §7.1). */
@Component({
  selector: 'his-inventory-manufacturer-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryListPageComponent,
    InventoryFormDialogComponent,
    DataTableCellDirective,
    DataTableComponent,
    ButtonModule,
    CheckboxModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page
      [title]="'manufacturers.title' | translate"
      [subtitle]="'manufacturers.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:manufacturers:write')) {
        <p-button
          actions
          icon="pi pi-plus"
          [label]="'manufacturers.newButton' | translate"
          (onClick)="openNew()"
        />
      }

      <his-inventory-form-dialog
        [(visible)]="dialogVisible"
        [header]="(editingId() ? 'manufacturers.editManufacturer' : 'manufacturers.newButton') | translate"
        [saving]="saving()"
        [submitDisabled]="form.invalid"
        [error]="saveError()"
        [submitLabel]="(editingId() ? 'suppliers.list.saveChanges' : 'manufacturers.addManufacturer') | translate"
        (submitted)="save()"
        (cancelled)="cancelEdit()"
      >
        <div [formGroup]="form" class="inventory-control-grid">
          @if (!editingId()) {
            <label class="inventory-field" for="mfr-code">
              {{ 'common.code' | translate }} <span aria-hidden="true">*</span>
              <input id="mfr-code" pInputText formControlName="code" [placeholder]="'manufacturers.codePlaceholder' | translate" />
            </label>
          }
          <label class="inventory-field" for="mfr-name">
            {{ 'common.name' | translate }} <span aria-hidden="true">*</span>
            <input id="mfr-name" pInputText formControlName="name" [placeholder]="'manufacturers.namePlaceholder' | translate" />
          </label>
          <label class="inventory-field" for="mfr-arabic-name">
            {{ 'common.arabicName' | translate }}
            <input id="mfr-arabic-name" pInputText formControlName="arabicName" class="gl-rtl-field" [placeholder]="'manufacturers.arabicNamePlaceholder' | translate" />
          </label>
          <label class="inventory-field" for="mfr-country">
            {{ 'manufacturers.country' | translate }}
            <input id="mfr-country" pInputText formControlName="country" />
          </label>
        </div>
      </his-inventory-form-dialog>

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="manufacturers().length"
        [error]="loadError()"
        [filterSummary]="filterSummary()"
        [exportRequest]="exportRequest()"
        (retry)="reload()"
        (clearFilters)="clearFilters()"
      >
        <ng-container filters>
          <p-iconfield class="manufacturer-list__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'manufacturers.searchPlaceholder' | translate"
              [attr.aria-label]="'manufacturers.searchPlaceholder' | translate"
              [ngModel]="search()"
              (ngModelChange)="onSearchChange($event)"
            />
          </p-iconfield>

          <label class="inventory-checkbox" for="mfr-show-inactive">
            <p-checkbox
              inputId="mfr-show-inactive"
              [ngModel]="showInactive()"
              (ngModelChange)="toggleShowInactive()"
              [binary]="true"
            />
            {{ 'suppliers.list.showInactive' | translate }}
          </label>
        </ng-container>

        <gl-data-table
          [items]="manufacturers()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [rowActions]="rowActions()"
        >
          <ng-template glCell="name" let-row>
            <div class="inventory-identity">
              <span class="inventory-identity__primary">{{ row.code }}</span>
              <span class="inventory-identity__secondary">{{ row.name | localizedName: row.arabicName }}</span>
            </div>
          </ng-template>
          <ng-template glCell="status" let-row>
            <p-tag
              [severity]="row.isActive ? 'success' : 'secondary'"
              [value]="row.isActive ? ('common.active' | translate) : ('common.inactive' | translate)"
            />
          </ng-template>
        </gl-data-table>
      </his-inventory-list-page>
    </his-inventory-page>
  `,
  styleUrl: './manufacturer-list.page.scss',
})
export class ManufacturerListPage {
  private readonly manufacturerService = inject(ManufacturerService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  protected readonly permissionService = inject(PermissionService);

  protected readonly manufacturers = signal<Manufacturer[]>([]);
  protected readonly search = signal('');
  protected readonly showInactive = signal(false);
  protected readonly dialogVisible = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly saving = signal(false);
  protected readonly loading = signal(false);

  /**
   * A failed load in place of the table, with a retry. As a toast it vanished and left an empty
   * table behind, which reads exactly like "there are no manufacturers".
   */
  protected readonly loadError = signal<string | null>(null);

  /** A failed save, shown inside the dialog the person is still looking at. */
  protected readonly saveError = signal<string | null>(null);

  private readonly searchChanged = new Subject<string>();

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
    country: [''],
  });

  /** The same list and filters the page loads, for the frame's Export CSV. */
  protected readonly exportRequest = computed<ListExportRequest>(() => ({
    path: '/inventory/manufacturers',
    name: 'manufacturers',
    params: { includeInactive: this.showInactive(), search: this.search() || undefined },
  }));

  constructor() {
    this.load();
    this.searchChanged.pipe(debounceTime(300)).subscribe((s) => {
      this.search.set(s);
      this.load();
    });
  }

  protected onSearchChange(value: string): void {
    this.searchChanged.next(value);
  }

  protected toggleShowInactive(): void {
    this.showInactive.set(!this.showInactive());
    this.load();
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

  protected readonly columns = computed<DataTableColumn<Manufacturer>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'name', header: this.translate.instant('common.name'), alwaysVisible: true },
      { key: 'country', header: this.translate.instant('manufacturers.country'), cell: (row) => row.country || '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<Manufacturer>[]>(() => {
    this.translate.currentLang();

    if (!this.permissionService.hasPermission('inventory:manufacturers:write')) {
      return [];
    }

    return [
      {
        icon: 'pi pi-pencil',
        label: this.translate.instant('common.edit'),
        onClick: (row) => this.startEdit(row),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('items.form.deactivate'),
        visible: (row) => row.isActive,
        onClick: (row) => this.toggleActive(row),
      },
      {
        icon: 'pi pi-check-circle',
        label: this.translate.instant('items.form.activate'),
        visible: (row) => !row.isActive,
        onClick: (row) => this.toggleActive(row),
      },
    ];
  });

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

    this.manufacturerService.list(this.showInactive(), this.search() || null).subscribe({
      next: (list) => {
        this.manufacturers.set(list);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('manufacturers.loadError'));
        this.loading.set(false);
      },
    });
  }

  protected openNew(): void {
    this.cancelEdit();
    this.dialogVisible.set(true);
  }

  protected startEdit(m: Manufacturer): void {
    this.editingId.set(m.id);
    this.form.patchValue({ code: m.code, name: m.name, arabicName: m.arabicName ?? '', country: m.country ?? '' });
    this.dialogVisible.set(true);
  }

  protected cancelEdit(): void {
    this.editingId.set(null);
    this.form.reset();
    this.saveError.set(null);
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }
    const value = this.form.getRawValue();
    const editingId = this.editingId();
    this.saving.set(true);
    this.saveError.set(null);

    const request$: Observable<unknown> = editingId
      ? this.manufacturerService.update(editingId, {
          id: editingId,
          name: value.name,
          arabicName: value.arabicName || null,
          country: value.country || null,
        })
      : this.manufacturerService.create(
          { code: value.code, name: value.name, arabicName: value.arabicName || null, country: value.country || null },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(editingId ? 'manufacturers.updatedToast' : 'manufacturers.createdToast'));
        this.form.reset();
        this.editingId.set(null);
        this.saving.set(false);
        this.dialogVisible.set(false);
        this.load();
      },
      error: () => {
        this.saveError.set(this.translate.instant(editingId ? 'manufacturers.updateError' : 'manufacturers.createError'));
        this.saving.set(false);
      },
    });
  }

  protected async toggleActive(m: Manufacturer): Promise<void> {
    if (m.isActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('suppliers.list.deactivateConfirmTitle'),
        message: `${this.translate.instant('suppliers.list.deactivateConfirmMessagePrefix')} "${m.name}"?`,
        confirmLabel: this.translate.instant('items.form.deactivate'),
        variant: 'danger',
      });
      if (!confirmed) {
        return;
      }
    }
    this.manufacturerService.setActive(m.id, !m.isActive).subscribe({
      next: () => {
        this.toastService.success(
          this.translate.instant(m.isActive ? 'manufacturers.deactivatedToast' : 'manufacturers.activatedToast'),
        );
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('manufacturers.statusUpdateError')),
    });
  }
}
