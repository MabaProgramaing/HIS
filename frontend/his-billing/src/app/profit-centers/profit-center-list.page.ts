import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ConfirmDialogService, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { TagModule } from 'primeng/tag';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { ProfitCenter } from './profit-center.models';
import { ProfitCenterService } from './profit-center.service';

@Component({
  selector: 'his-billing-profit-center-list-page',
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

      <div class="pc-page">
        <p-dialog [header]="'profitCenters.new' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form class="pc-page__form" (ngSubmit)="save()">
            <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
            <div class="pc-page__form-actions">
              <p-button type="submit" [loading]="creating()" [disabled]="!formState.valid()" [label]="'profitCenters.add' | translate" />
            </div>
          </form>
        </p-dialog>

        <gl-data-table
          [items]="profitCenters()"
          [columns]="columns()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'profitCenters.title' | translate"
          [description]="'profitCenters.subtitle' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="showInactive.set(false); loadProfitCenters()"
          [rowActions]="rowActions()"
        >
          <p-button toolbar-actions [label]="'profitCenters.new' | translate" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
          <ng-template glFilters>
            <label class="pc-page__toggle" for="pc-show-inactive">
              <p-checkbox inputId="pc-show-inactive" [ngModel]="showInactive()" (ngModelChange)="showInactive.set($event); loadProfitCenters()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
              {{ 'common.showInactive' | translate }}
            </label>
          </ng-template>
          <ng-template glCell="status" let-profitCenter>
            <p-tag [severity]="profitCenter.isActive ? 'success' : 'secondary'" [value]="(profitCenter.isActive ? 'common.active' : 'common.inactive') | translate" />
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './profit-center-list.page.scss',
})
export class ProfitCenterListPage {
  private readonly profitCenterService = inject(ProfitCenterService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);

  protected readonly saveDialogOpen = signal(false);
  protected readonly profitCenters = signal<ProfitCenter[]>([]);
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
  ];

  protected readonly form = buildFormGroup({ id: 'profit-center', fields: ProfitCenterListPage.FIELDS });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'profit-center',
      fields: [
        { ...ProfitCenterListPage.FIELDS[0], label: this.translate.instant('common.code') },
        { ...ProfitCenterListPage.FIELDS[1], label: this.translate.instant('common.name') },
      ],
    };
  });

  protected readonly activeFilterSummary = computed(() => (this.showInactive() ? [this.translate.instant('common.showInactive')] : []));

  protected readonly columns = computed<DataTableColumn<ProfitCenter>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-sync',
        label: this.translate.instant('common.activate'),
        visible: (row: ProfitCenter) => !row.isActive,
        onClick: (row: ProfitCenter) => this.toggleActive(row),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('common.deactivate'),
        severity: 'danger' as const,
        visible: (row: ProfitCenter) => row.isActive,
        onClick: (row: ProfitCenter) => this.toggleActive(row),
      },
    ];
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.loadProfitCenters();
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.profitCenterService.create(value, crypto.randomUUID()).subscribe({
      next: () => {
        this.saveDialogOpen.set(false);
        this.toastService.success(this.translate.instant('profitCenters.toast.created'));
        this.form.reset();
        this.creating.set(false);
        this.loadProfitCenters();
      },
      error: () => {
        this.toastService.error(this.translate.instant('profitCenters.toast.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected async toggleActive(profitCenter: ProfitCenter): Promise<void> {
    const nextActive = !profitCenter.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('profitCenters.confirmDeactivate.title'),
        message: this.translate.instant('profitCenters.confirmDeactivate.message', { name: profitCenter.name }),
        confirmLabel: this.translate.instant('common.deactivate'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.profitCenterService.setActive(profitCenter.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'profitCenters.toast.activated' : 'profitCenters.toast.deactivated'));
        this.loadProfitCenters();
      },
      error: () => this.toastService.error(this.translate.instant('profitCenters.toast.statusFailed')),
    });
  }

  protected loadProfitCenters(): void {
    this.profitCenterService.list(this.showInactive()).subscribe((profitCenters) => this.profitCenters.set(profitCenters));
  }
}
