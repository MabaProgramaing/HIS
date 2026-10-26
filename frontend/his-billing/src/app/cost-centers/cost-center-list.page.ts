import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ConfirmDialogService, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { CostCenter } from './cost-center.models';
import { CostCenterService } from './cost-center.service';

@Component({
  selector: 'his-billing-cost-center-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DialogModule,
    DynamicFormComponent,
    FormsModule,
    BillingNavComponent,
    ButtonModule,
    CheckboxModule,
    InputTextModule,
    SelectModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="cc-page">
        <p-dialog [header]="'costCenters.new' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form class="cc-page__form" (ngSubmit)="save()">
            <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
            <div class="cc-page__form-actions">
              <p-button type="submit" [loading]="creating()" [disabled]="!formState.valid()" [label]="'costCenters.add' | translate" />
            </div>
          </form>
        </p-dialog>

        <gl-data-table
          [items]="costCenters()"
          [columns]="columns()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'costCenters.title' | translate"
          [description]="'costCenters.subtitle' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="showInactive.set(false); loadCostCenters()"
          [rowActions]="rowActions()"
        >
          <p-button toolbar-actions [label]="'costCenters.new' | translate" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
          <ng-template glFilters>
            <label class="cc-page__toggle" for="cc-show-inactive">
              <p-checkbox inputId="cc-show-inactive" [ngModel]="showInactive()" (ngModelChange)="showInactive.set($event); loadCostCenters()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
              {{ 'common.showInactive' | translate }}
            </label>
          </ng-template>
          <ng-template glCell="status" let-costCenter>
            <p-tag [severity]="costCenter.isActive ? 'success' : 'secondary'" [value]="(costCenter.isActive ? 'common.active' : 'common.inactive') | translate" />
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './cost-center-list.page.scss',
})
export class CostCenterListPage {
  private readonly costCenterService = inject(CostCenterService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);

  protected readonly saveDialogOpen = signal(false);
  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);

  protected readonly parentOptions = computed<readonly FieldOption[]>(() => this.costCenters().map((c) => ({ id: c.id, label: `${c.code} -- ${c.name}` })));

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'parentCostCenterId', fieldType: 'select' },
  ];

  protected readonly form = buildFormGroup({ id: 'cost-center', fields: CostCenterListPage.FIELDS });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'cost-center',
      fields: [
        { ...CostCenterListPage.FIELDS[0], label: this.translate.instant('common.code') },
        { ...CostCenterListPage.FIELDS[1], label: this.translate.instant('common.name') },
        {
          ...CostCenterListPage.FIELDS[2],
          label: this.translate.instant('costCenters.parentCostCenter'),
          props: { options: this.parentOptions(), showClear: true, placeholder: this.translate.instant('costCenters.noneTopLevel') },
        },
      ],
    };
  });

  protected readonly activeFilterSummary = computed(() => (this.showInactive() ? [this.translate.instant('common.showInactive')] : []));

  protected readonly columns = computed<DataTableColumn<CostCenter>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'parent', header: this.translate.instant('costCenters.parent'), cell: (row) => this.parentLabel(row.parentCostCenterId) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-sync',
        label: this.translate.instant('common.activate'),
        visible: (row: CostCenter) => !row.isActive,
        onClick: (row: CostCenter) => this.toggleActive(row),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('common.deactivate'),
        severity: 'danger' as const,
        visible: (row: CostCenter) => row.isActive,
        onClick: (row: CostCenter) => this.toggleActive(row),
      },
    ];
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.loadCostCenters();
  }

  protected parentLabel(parentId: string | null): string {
    if (!parentId) {
      return '--';
    }

    const parent = this.costCenters().find((c) => c.id === parentId);
    return parent ? `${parent.code} -- ${parent.name}` : '--';
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.costCenterService.create(value, crypto.randomUUID()).subscribe({
      next: () => {
        this.saveDialogOpen.set(false);
        this.toastService.success(this.translate.instant('costCenters.toast.created'));
        this.form.reset({ parentCostCenterId: null });
        this.creating.set(false);
        this.loadCostCenters();
      },
      error: () => {
        this.toastService.error(this.translate.instant('costCenters.toast.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected async toggleActive(costCenter: CostCenter): Promise<void> {
    const nextActive = !costCenter.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('costCenters.confirmDeactivate.title'),
        message: this.translate.instant('costCenters.confirmDeactivate.message', { name: costCenter.name }),
        confirmLabel: this.translate.instant('common.deactivate'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.costCenterService.setActive(costCenter.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'costCenters.toast.activated' : 'costCenters.toast.deactivated'));
        this.loadCostCenters();
      },
      error: () => this.toastService.error(this.translate.instant('costCenters.toast.statusFailed')),
    });
  }

  protected loadCostCenters(): void {
    this.costCenterService.list(this.showInactive()).subscribe((costCenters) => this.costCenters.set(costCenters));
  }
}
