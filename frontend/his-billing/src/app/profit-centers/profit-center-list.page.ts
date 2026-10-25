import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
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
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    InputTextModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="pc-page">
        <header class="pc-page__header">
          <div>
            <h1>{{ 'profitCenters.title' | translate }}</h1>
            <p class="pc-page__subtitle">{{ 'profitCenters.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'profitCenters.new' | translate" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <div class="pc-page__grid">
          <p-dialog [header]="'profitCenters.new' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="save()" class="pc-page__form">
              <label class="pc-page__field">
                {{ 'common.code' | translate }} <span class="pc-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
              <label class="pc-page__field">
                {{ 'common.name' | translate }} <span class="pc-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <div class="pc-page__form-actions">
                <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" [label]="'profitCenters.add' | translate" />
              </div>
            </form>
          </p-dialog>

          <p-card>
            <ng-template #header>
              <div class="pc-page__card-header">
                <span class="pc-page__card-title">{{ 'profitCenters.title' | translate }}</span>
                <label class="pc-page__toggle" for="pc-show-inactive">
                  <p-checkbox inputId="pc-show-inactive" [ngModel]="showInactive()" (ngModelChange)="toggleShowInactive()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>
            </ng-template>

            @if (profitCenters().length === 0) {
              <div class="pc-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-chart-line" aria-hidden="true"></i></span>
                <p class="billing-empty__title">{{ 'profitCenters.emptyTitle' | translate }}</p>
                <p class="billing-empty__subtitle">{{ 'profitCenters.emptyHint' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="profitCenters()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="pc-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-profitCenter>
                  <tr>
                    <td class="pc-page__code">{{ profitCenter.code }}</td>
                    <td>{{ profitCenter.name }}</td>
                    <td><p-tag [severity]="profitCenter.isActive ? 'success' : 'secondary'" [value]="(profitCenter.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="pc-page__actions-col">
                      <p-button severity="secondary" [text]="true" [label]="(profitCenter.isActive ? 'common.deactivate' : 'common.activate') | translate" (onClick)="toggleActive(profitCenter)" />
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
  styleUrl: './profit-center-list.page.scss',
})
export class ProfitCenterListPage {
  private readonly profitCenterService = inject(ProfitCenterService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly saveDialogOpen = signal(false);
  protected readonly profitCenters = signal<ProfitCenter[]>([]);
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
  });

  constructor() {
    this.loadProfitCenters();
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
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

  private loadProfitCenters(): void {
    this.profitCenterService.list(this.showInactive()).subscribe((profitCenters) => this.profitCenters.set(profitCenters));
  }
}
