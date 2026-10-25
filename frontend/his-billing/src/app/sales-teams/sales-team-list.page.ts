import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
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
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { SalesTeam, TeamPerformance } from './sales-team.models';
import { SalesTeamService } from './sales-team.service';

@Component({
  selector: 'his-billing-sales-team-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DecimalPipe,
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

      <div class="st-page">
        <header class="st-page__header">
          <div>
            <h1>{{ 'salesTeams.title' | translate }}</h1>
            <p class="st-page__subtitle">{{ 'salesTeams.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'salesTeams.new' | translate" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <div class="st-page__grid">
          <p-dialog [header]="'salesTeams.new' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="save()" class="st-page__form">
              <label class="st-page__field">
                {{ 'common.code' | translate }} <span class="st-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" placeholder="ALPHA" />
              </label>
              <label class="st-page__field">
                {{ 'common.name' | translate }} <span class="st-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <div class="st-page__form-actions">
                <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" [label]="'salesTeams.add' | translate" />
              </div>
            </form>
          </p-dialog>

          <p-card>
            <ng-template #header>
              <div class="st-page__card-header">
                <span class="st-page__card-title">{{ 'salesTeams.title' | translate }}</span>
                <label class="st-page__toggle" for="st-show-inactive">
                  <p-checkbox inputId="st-show-inactive" [ngModel]="showInactive()" (ngModelChange)="toggleShowInactive()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>
            </ng-template>

            @if (teams().length === 0) {
              <div class="st-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-users" aria-hidden="true"></i></span>
                <p class="billing-empty__title">{{ 'salesTeams.emptyTitle' | translate }}</p>
                <p class="billing-empty__subtitle">{{ 'salesTeams.emptyHint' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="teams()" dataKey="id" styleClass="billing-table" selectionMode="single" [(selection)]="selectedTeam" (onRowSelect)="onSelectTeam($event.data)">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="st-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-team>
                  <tr [pSelectableRow]="team">
                    <td class="st-page__code">{{ team.code }}</td>
                    <td>{{ team.name }}</td>
                    <td><p-tag [severity]="team.isActive ? 'success' : 'secondary'" [value]="(team.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="st-page__actions-col">
                      <p-button severity="secondary" [text]="true" [label]="(team.isActive ? 'common.deactivate' : 'common.activate') | translate" (onClick)="toggleActive(team)" />
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
        </div>

        @if (selectedTeam() !== null) {
          <p-card [header]="'salesTeams.performanceFor' | translate: { code: selectedTeam()!.code }">
            <div class="st-page__row">
              <label class="st-page__field">
                {{ 'salesTeams.fiscalPeriod' | translate }} <span class="st-page__required" aria-hidden="true">*</span>
                <p-select [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'salesTeams.selectPeriod' | translate" [ngModel]="selectedFiscalPeriodId()" (ngModelChange)="onFiscalPeriodChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
            </div>

            @if (performance() !== null) {
              <div class="st-page__performance">
                <div class="st-page__stat">
                  <span class="st-page__stat-label">{{ 'salesTeams.salespeople' | translate }}</span>
                  <span class="st-page__stat-value">{{ performance()!.salespersonCount }}</span>
                </div>
                <div class="st-page__stat">
                  <span class="st-page__stat-label">{{ 'salesTeams.invoices' | translate }}</span>
                  <span class="st-page__stat-value">{{ performance()!.invoiceCount }}</span>
                </div>
                <div class="st-page__stat">
                  <span class="st-page__stat-label">{{ 'salesTeams.revenue' | translate }}</span>
                  <span class="st-page__stat-value">{{ performance()!.revenue | number: '1.2-2' }}</span>
                </div>
              </div>
            }
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './sales-team-list.page.scss',
})
export class SalesTeamListPage {
  private readonly salesTeamService = inject(SalesTeamService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly saveDialogOpen = signal(false);
  protected readonly teams = signal<SalesTeam[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedTeam = signal<SalesTeam | null>(null);
  protected readonly selectedFiscalPeriodId = signal<string | null>(null);
  protected readonly performance = signal<TeamPerformance | null>(null);
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
  });

  constructor() {
    this.loadTeams();
    this.fiscalYearService.list().subscribe((years) => {
      this.fiscalYears.set(years);
      if (years.length > 0) {
        this.fiscalYearService.listPeriods(years[0].id).subscribe((periods) => this.fiscalPeriods.set(periods));
      }
    });
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
    this.loadTeams();
  }

  protected onSelectTeam(team: SalesTeam | SalesTeam[] | undefined): void {
    if (!team || Array.isArray(team)) {
      return;
    }

    this.selectedTeam.set(team);
    this.performance.set(null);

    const fiscalPeriodId = this.selectedFiscalPeriodId();
    if (fiscalPeriodId !== null) {
      this.loadPerformance(team.id, fiscalPeriodId);
    }
  }

  protected onFiscalPeriodChange(fiscalPeriodId: string | null): void {
    this.selectedFiscalPeriodId.set(fiscalPeriodId);
    this.performance.set(null);

    const team = this.selectedTeam();
    if (team !== null && fiscalPeriodId !== null) {
      this.loadPerformance(team.id, fiscalPeriodId);
    }
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.salesTeamService.create(value, crypto.randomUUID()).subscribe({
      next: () => {
        this.saveDialogOpen.set(false);
        this.toastService.success(this.translate.instant('salesTeams.toast.created'));
        this.form.reset();
        this.creating.set(false);
        this.loadTeams();
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? this.translate.instant('salesTeams.toast.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected async toggleActive(team: SalesTeam): Promise<void> {
    const nextActive = !team.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('salesTeams.confirmDeactivate.title'),
        message: this.translate.instant('salesTeams.confirmDeactivate.message', { name: team.name }),
        confirmLabel: this.translate.instant('common.deactivate'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.salesTeamService.setActive(team.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'salesTeams.toast.activated' : 'salesTeams.toast.deactivated'));
        this.loadTeams();
      },
      error: () => this.toastService.error(this.translate.instant('salesTeams.toast.statusFailed')),
    });
  }

  private loadPerformance(teamId: string, fiscalPeriodId: string): void {
    this.salesTeamService.getPerformance(teamId, fiscalPeriodId).subscribe({
      next: (performance) => this.performance.set(performance),
      error: () => this.toastService.error(this.translate.instant('salesTeams.toast.performanceFailed')),
    });
  }

  private loadTeams(): void {
    this.salesTeamService.list(this.showInactive()).subscribe((teams) => this.teams.set(teams));
  }
}
