import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, LocalizedNamePipe, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import { ProcedureTemplateSummary } from './procedure.models';
import { ProcedureTemplateService } from './procedure.service';

@Component({
  selector: 'his-inventory-procedure-template-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    InventoryNavComponent,
    DecimalPipe,
    ButtonModule,
    CheckboxModule,
    DialogModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    SelectModule,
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

      <div class="procedure-template">
        <header class="procedure-template__header">
          <div>
            <h1>{{ 'nav.procedureTemplates' | translate }}</h1>
            <p class="procedure-template__subtitle">{{ 'procedures.subtitle' | translate }}</p>
          </div>

          @if (permissionService.hasPermission('inventory:procedure-templates:write')) {
            <p-button [label]="'procedures.create' | translate" (onClick)="openCreate()" />
          }
        </header>

        <div class="procedure-template__filters">
          <p-iconfield class="procedure-template__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'procedures.searchPlaceholder' | translate"
              [ngModel]="search()"
              (ngModelChange)="onSearchChange($event)"
            />
          </p-iconfield>

          <label class="procedure-template__toggle" for="template-include-inactive">
            <p-checkbox
              inputId="template-include-inactive"
              [binary]="true"
              [ngModel]="includeInactive()"
              (ngModelChange)="onIncludeInactiveChange($event)"
            />
            {{ 'procedures.includeInactive' | translate }}
          </label>
        </div>

        <div class="procedure-template__card">
          <p-table [value]="templates()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'procedures.procedureCode' | translate }}</th>
                <th>{{ 'common.name' | translate }}</th>
                <th>{{ 'procedures.department' | translate }}</th>
                <th>{{ 'procedures.currentVersion' | translate }}</th>
                <th>{{ 'procedures.versions' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr (click)="open(row)" class="procedure-template__row">
                <td>{{ row.procedureCode }}</td>
                <td>{{ row.name | localizedName: row.arabicName }}</td>
                <td>{{ row.departmentWarehouseName || '—' }}</td>
                <td>
                  @if (row.currentVersionNumber !== null) {
                    <p-tag severity="success" [value]="'v' + row.currentVersionNumber" />
                  } @else {
                    <p-tag severity="secondary" [value]="'procedures.noPublishedVersion' | translate" />
                  }
                </td>
                <td>{{ row.versionCount }}</td>
                <td>
                  <p-tag
                    [severity]="row.isActive ? 'success' : 'secondary'"
                    [value]="(row.isActive ? 'common.active' : 'common.inactive') | translate"
                  />
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="6">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-list-check" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'procedures.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'procedures.emptySubtitle' | translate }}</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </div>
      </div>

      <p-dialog
        [visible]="creating()"
        (visibleChange)="onCreateDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '32rem' }"
        [header]="'procedures.createDialogTitle' | translate"
      >
        <form [formGroup]="createForm" (ngSubmit)="submitCreate()" class="procedure-template__form">
          <label class="procedure-template__field" for="template-code">
            {{ 'procedures.procedureCode' | translate }}
            <input id="template-code" pInputText formControlName="procedureCode" />
          </label>

          <label class="procedure-template__field" for="template-name">
            {{ 'common.name' | translate }}
            <input id="template-name" pInputText formControlName="name" />
          </label>

          <label class="procedure-template__field" for="template-arabic-name">
            {{ 'common.arabicName' | translate }}
            <input id="template-arabic-name" pInputText formControlName="arabicName" />
          </label>

          <label class="procedure-template__field" for="template-department">
            {{ 'procedures.department' | translate }}
            <p-select
              inputId="template-department"
              formControlName="departmentWarehouseId"
              [options]="warehouseOptions()"
              optionLabel="label"
              optionValue="value"
              [showClear]="true"
              [placeholder]="'procedures.hospitalWide' | translate"
            />
          </label>

          <div class="procedure-template__dialog-actions">
            <p-button
              type="button"
              severity="secondary"
              [text]="true"
              [label]="'common.cancel' | translate"
              (onClick)="closeCreateDialog()"
            />
            <p-button
              type="submit"
              [loading]="submitting()"
              [disabled]="createForm.invalid"
              [label]="'procedures.create' | translate"
            />
          </div>
        </form>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './procedure-template.page.scss',
})
export class ProcedureTemplatePage {
  private readonly templateService = inject(ProcedureTemplateService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly templates = signal<ProcedureTemplateSummary[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly search = signal('');
  protected readonly includeInactive = signal(false);
  protected readonly loading = signal(false);
  protected readonly submitting = signal(false);
  protected readonly creating = signal(false);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    procedureCode: ['', [Validators.required, Validators.maxLength(64)]],
    name: ['', [Validators.required, Validators.maxLength(256)]],
    arabicName: [''],
    departmentWarehouseId: [null as string | null],
  });

  protected readonly warehouseOptions = computed(() =>
    this.warehouses().map((warehouse) => ({ value: warehouse.id, label: warehouse.name })),
  );

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.load();
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set([...warehouses]));
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(), 300);
  }

  protected onIncludeInactiveChange(value: boolean): void {
    this.includeInactive.set(value);
    this.load();
  }

  protected open(row: ProcedureTemplateSummary): void {
    this.router.navigate(['/procedure-templates', row.id]);
  }

  protected openCreate(): void {
    this.createForm.reset({ procedureCode: '', name: '', arabicName: '', departmentWarehouseId: null });
    this.creating.set(true);
  }

  protected closeCreateDialog(): void {
    this.creating.set(false);
  }

  protected onCreateDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeCreateDialog();
    }
  }

  protected submitCreate(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();
    this.submitting.set(true);

    this.templateService
      .create(
        {
          procedureCode: value.procedureCode,
          name: value.name,
          arabicName: value.arabicName || null,
          departmentWarehouseId: value.departmentWarehouseId,
          facilityId: null,
          notes: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (created) => {
          this.toastService.success(this.translate.instant('procedures.createdToast'));
          this.submitting.set(false);
          this.closeCreateDialog();
          this.router.navigate(['/procedure-templates', created.id]);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('procedures.createError'));
          this.submitting.set(false);
        },
      });
  }

  private load(): void {
    this.loading.set(true);

    this.templateService.list(this.search() || null, this.includeInactive()).subscribe({
      next: (templates) => {
        this.templates.set(templates);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('procedures.loadError'));
        this.loading.set(false);
      },
    });
  }
}
