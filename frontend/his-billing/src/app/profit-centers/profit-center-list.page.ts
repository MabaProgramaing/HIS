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
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="pc-page">
        <header class="pc-page__header">
          <div>
            <h1>Profit Centers</h1>
            <p class="pc-page__subtitle">A GL accounting dimension for revenue/margin analysis. A Journal Entry line may optionally reference one.</p>
          </div>
          <p-button label="New Profit Center" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <div class="pc-page__grid">
          <p-dialog header="New Profit Center" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="save()" class="pc-page__form">
              <label class="pc-page__field">
                Code <span class="pc-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
              <label class="pc-page__field">
                Name <span class="pc-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <div class="pc-page__form-actions">
                <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" label="Add Profit Center" />
              </div>
            </form>
          </p-dialog>

          <p-card>
            <ng-template #header>
              <div class="pc-page__card-header">
                <span class="pc-page__card-title">Profit Centers</span>
                <label class="pc-page__toggle" for="pc-show-inactive">
                  <p-checkbox inputId="pc-show-inactive" [ngModel]="showInactive()" (ngModelChange)="toggleShowInactive()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
                  Show inactive
                </label>
              </div>
            </ng-template>

            @if (profitCenters().length === 0) {
              <div class="pc-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-chart-line" aria-hidden="true"></i></span>
                <p class="billing-empty__title">No profit centers yet</p>
                <p class="billing-empty__subtitle">Add one using the button above.</p>
              </div>
            } @else {
              <p-table [value]="profitCenters()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Status</th>
                    <th class="pc-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-profitCenter>
                  <tr>
                    <td class="pc-page__code">{{ profitCenter.code }}</td>
                    <td>{{ profitCenter.name }}</td>
                    <td><p-tag [severity]="profitCenter.isActive ? 'success' : 'secondary'" [value]="profitCenter.isActive ? 'Active' : 'Inactive'" /></td>
                    <td class="pc-page__actions-col">
                      <p-button severity="secondary" [text]="true" [label]="profitCenter.isActive ? 'Deactivate' : 'Activate'" (onClick)="toggleActive(profitCenter)" />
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
        this.toastService.success('Profit center created.');
        this.form.reset();
        this.creating.set(false);
        this.loadProfitCenters();
      },
      error: () => {
        this.toastService.error('Failed to create profit center.');
        this.creating.set(false);
      },
    });
  }

  protected async toggleActive(profitCenter: ProfitCenter): Promise<void> {
    const nextActive = !profitCenter.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: 'Deactivate profit center',
        message: `Deactivate "${profitCenter.name}"? It will no longer appear in pickers.`,
        confirmLabel: 'Deactivate',
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.profitCenterService.setActive(profitCenter.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Profit center activated.' : 'Profit center deactivated.');
        this.loadProfitCenters();
      },
      error: () => this.toastService.error('Failed to update profit center status.'),
    });
  }

  private loadProfitCenters(): void {
    this.profitCenterService.list(this.showInactive()).subscribe((profitCenters) => this.profitCenters.set(profitCenters));
  }
}
