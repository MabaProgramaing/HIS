import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable, Subject, debounceTime } from 'rxjs';
import { AppShellLayoutComponent, ConfirmDialogService, LocalizedNamePipe, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Manufacturer } from './manufacturer.models';
import { ManufacturerService } from './manufacturer.service';

/** P47: manufacturer / brand master data (spec §7.1). */
@Component({
  selector: 'his-inventory-manufacturer-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    InventoryNavComponent,
    ButtonModule,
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

      <div class="manufacturer-list">
        <header class="manufacturer-list__header">
          <div>
            <h1>{{ 'manufacturers.title' | translate }}</h1>
            <p class="manufacturer-list__subtitle">{{ 'manufacturers.subtitle' | translate }}</p>
          </div>
          @if (permissionService.hasPermission('inventory:manufacturers:write')) {
            <p-button icon="pi pi-plus" [label]="'manufacturers.newButton' | translate" (onClick)="openNew()" />
          }
        </header>

        <p-dialog
          [(visible)]="dialogVisible"
          (onHide)="cancelEdit()"
          [modal]="true"
          [style]="{ width: '28rem' }"
          [header]="(editingId() ? 'manufacturers.editManufacturer' : 'manufacturers.newButton') | translate"
        >
          <form [formGroup]="form" (ngSubmit)="save()" class="manufacturer-list__form">
            @if (!editingId()) {
              <label class="manufacturer-list__field">
                {{ 'common.code' | translate }} <span aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
            }
            <label class="manufacturer-list__field">
              {{ 'common.name' | translate }} <span aria-hidden="true">*</span>
              <input pInputText formControlName="name" />
            </label>
            <label class="manufacturer-list__field">
              {{ 'common.arabicName' | translate }}
              <input pInputText formControlName="arabicName" class="gl-rtl-field" />
            </label>
            <label class="manufacturer-list__field">
              {{ 'manufacturers.country' | translate }}
              <input pInputText formControlName="country" />
            </label>
            <div class="manufacturer-list__form-actions">
              @if (editingId()) {
                <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="dialogVisible.set(false)" />
              }
              <p-button
                type="submit"
                [loading]="saving()"
                [disabled]="form.invalid"
                [label]="(editingId() ? 'suppliers.list.saveChanges' : 'manufacturers.addManufacturer') | translate"
              />
            </div>
          </form>
        </p-dialog>

        <p-iconfield class="manufacturer-list__search">
          <p-inputicon styleClass="pi pi-search" />
          <input
            pInputText
            [placeholder]="'manufacturers.searchPlaceholder' | translate"
            [ngModel]="search()"
            (ngModelChange)="onSearchChange($event)"
          />
        </p-iconfield>

        <label class="manufacturer-list__toggle" for="mfr-show-inactive">
          <p-checkbox inputId="mfr-show-inactive" [ngModel]="showInactive()" (ngModelChange)="toggleShowInactive()" [binary]="true" />
          {{ 'suppliers.list.showInactive' | translate }}
        </label>

        <p-table [value]="manufacturers()" dataKey="id" [rowHover]="true" styleClass="inventory-table">
          <ng-template #header>
            <tr>
              <th>{{ 'common.code' | translate }}</th>
              <th>{{ 'common.name' | translate }}</th>
              <th>{{ 'manufacturers.country' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
              <th>{{ 'common.actions' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-m>
            <tr>
              <td>{{ m.code }}</td>
              <td>{{ m.name | localizedName: m.arabicName }}</td>
              <td>{{ m.country || '—' }}</td>
              <td>
                <p-tag
                  [severity]="m.isActive ? 'success' : 'secondary'"
                  [value]="m.isActive ? ('common.active' | translate) : ('common.inactive' | translate)"
                />
              </td>
              <td>
                @if (permissionService.hasPermission('inventory:manufacturers:write')) {
                  <p-button icon="pi pi-pencil" [text]="true" (onClick)="startEdit(m)" />
                  <p-button
                    [text]="true"
                    [label]="(m.isActive ? 'items.form.deactivate' : 'items.form.activate') | translate"
                    (onClick)="toggleActive(m)"
                  />
                }
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="5">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-building" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'manufacturers.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'manufacturers.emptySubtitle' | translate }}</p>
                  </div>
                </td>
            </tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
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

  private readonly searchChanged = new Subject<string>();

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
    country: [''],
  });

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

  private load(): void {
    this.manufacturerService.list(this.showInactive(), this.search() || null).subscribe({
      next: (list) => this.manufacturers.set(list),
      error: () => this.toastService.error(this.translate.instant('manufacturers.loadError')),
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
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }
    const value = this.form.getRawValue();
    const editingId = this.editingId();
    this.saving.set(true);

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
        this.toastService.error(this.translate.instant(editingId ? 'manufacturers.updateError' : 'manufacturers.createError'));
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
