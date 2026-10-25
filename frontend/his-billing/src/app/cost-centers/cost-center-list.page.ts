import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="cc-page">
        <header class="cc-page__header">
          <div>
            <h1>{{ 'costCenters.title' | translate }}</h1>
            <p class="cc-page__subtitle">{{ 'costCenters.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'costCenters.new' | translate" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <div class="cc-page__grid">
          <p-dialog [header]="'costCenters.new' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="save()" class="cc-page__form">
              <label class="cc-page__field">
                {{ 'common.code' | translate }} <span class="cc-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
              <label class="cc-page__field">
                {{ 'common.name' | translate }} <span class="cc-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <label class="cc-page__field">
                {{ 'costCenters.parentCostCenter' | translate }}
                <p-select formControlName="parentCostCenterId" [options]="parentOptions()" optionLabel="label" optionValue="id" [showClear]="true" [placeholder]="'costCenters.noneTopLevel' | translate" />
              </label>
              <div class="cc-page__form-actions">
                <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" [label]="'costCenters.add' | translate" />
              </div>
            </form>
          </p-dialog>

          <p-card>
            <ng-template #header>
              <div class="cc-page__card-header">
                <span class="cc-page__card-title">{{ 'costCenters.title' | translate }}</span>
                <label class="cc-page__toggle" for="cc-show-inactive">
                  <p-checkbox inputId="cc-show-inactive" [ngModel]="showInactive()" (ngModelChange)="toggleShowInactive()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>
            </ng-template>

            @if (costCenters().length === 0) {
              <div class="cc-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-sitemap" aria-hidden="true"></i></span>
                <p class="billing-empty__title">{{ 'costCenters.emptyTitle' | translate }}</p>
                <p class="billing-empty__subtitle">{{ 'costCenters.emptyHint' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="costCenters()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'costCenters.parent' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="cc-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-costCenter>
                  <tr>
                    <td class="cc-page__code">{{ costCenter.code }}</td>
                    <td>{{ costCenter.name }}</td>
                    <td>{{ parentLabel(costCenter.parentCostCenterId) }}</td>
                    <td><p-tag [severity]="costCenter.isActive ? 'success' : 'secondary'" [value]="(costCenter.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="cc-page__actions-col">
                      <p-button severity="secondary" [text]="true" [label]="(costCenter.isActive ? 'common.deactivate' : 'common.activate') | translate" (onClick)="toggleActive(costCenter)" />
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
  styleUrl: './cost-center-list.page.scss',
})
export class CostCenterListPage {
  private readonly costCenterService = inject(CostCenterService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly saveDialogOpen = signal(false);
  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);

  protected readonly parentOptions = computed(() =>
    this.costCenters().map((c) => ({ id: c.id, label: `${c.code} -- ${c.name}` })),
  );

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    parentCostCenterId: [null as string | null],
  });

  constructor() {
    this.loadCostCenters();
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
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

  private loadCostCenters(): void {
    this.costCenterService.list(this.showInactive()).subscribe((costCenters) => this.costCenters.set(costCenters));
  }
}
