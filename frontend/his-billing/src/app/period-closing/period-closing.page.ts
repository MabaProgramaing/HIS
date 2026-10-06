import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { PeriodClosingChecklist, PeriodClosingTaskType, TASK_INFO } from './period-closing.models';
import { PeriodClosingService } from './period-closing.service';

@Component({
  selector: 'his-billing-period-closing-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    RouterLink,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    InputTextModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="closing-page">
        <header class="closing-page__header">
          <div>
            <h1>{{ 'periodClosing.title' | translate }}</h1>
            <p class="closing-page__subtitle">
              {{ 'periodClosing.subtitle' | translate }}
            </p>
          </div>
        </header>

        <p-card>
          <label class="closing-page__period-field">
            {{ 'periodClosing.fiscalPeriod' | translate }}
            <p-select
              [options]="fiscalPeriods()"
              optionLabel="name"
              optionValue="id"
              [placeholder]="'periodClosing.selectPeriod' | translate"
              [ngModel]="selectedPeriodId()"
              (ngModelChange)="onPeriodChange($event)"
            />
          </label>
        </p-card>

        @if (selectedPeriodId() !== null) {
          @if (checklist() === null && !loading()) {
            <p-card>
              <div class="closing-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-list-check" aria-hidden="true"></i></span>
                <p class="billing-empty__title">{{ 'periodClosing.emptyTitle' | translate }}</p>
                <p class="billing-empty__subtitle">{{ 'periodClosing.emptySubtitle' | translate }}</p>
                <p-button [loading]="creating()" (onClick)="createChecklist()" [label]="'periodClosing.createChecklist' | translate" />
              </div>
            </p-card>
          } @else if (checklist(); as list) {
            <p-card [header]="(list.isFullyComplete ? 'periodClosing.checklistComplete' : 'periodClosing.checklist') | translate">
              <ul class="closing-page__list">
                @for (item of list.items; track item.id) {
                  <li class="closing-page__item" [class.closing-page__item--done]="item.isCompleted">
                    <div class="closing-page__item-main">
                      <p-checkbox
                        [binary]="true"
                        [ngModel]="item.isCompleted"
                        [disabled]="item.isCompleted || completingTask() === item.taskType"
                        (onChange)="complete(list, item)"
                      />
                      <span class="closing-page__item-label">
                        {{ ('periodClosing.task.' + item.taskType) | translate }}
                        @if (taskLink(item.taskType); as link) {
                          <a [routerLink]="link" class="closing-page__item-link">{{ 'periodClosing.open' | translate }} <i class="pi pi-external-link" aria-hidden="true"></i></a>
                        }
                      </span>
                      @if (item.isCompleted) {
                        <p-tag severity="success" [value]="'periodClosing.doneBy' | translate: { name: item.completedBy ?? ('periodClosing.unknownUser' | translate) }" />
                        <p-button severity="secondary" [text]="true" [label]="'periodClosing.reopen' | translate" (onClick)="reopen(list, item)" />
                      } @else if (completingTask() === item.taskType) {
                        <input
                          pInputText
                          class="closing-page__notes-input"
                          [placeholder]="'periodClosing.notesOptional' | translate"
                          [(ngModel)]="pendingNotes"
                          (keydown.enter)="confirmComplete(list, item)"
                        />
                        <p-button [loading]="saving()" [label]="'common.confirm' | translate" (onClick)="confirmComplete(list, item)" />
                        <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="cancelComplete()" />
                      }
                    </div>
                    @if (item.isCompleted && item.notes) {
                      <p class="closing-page__item-notes">{{ item.notes }}</p>
                    }
                  </li>
                }
              </ul>
            </p-card>
          }
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './period-closing.page.scss',
})
export class PeriodClosingPage {
  private readonly periodClosingService = inject(PeriodClosingService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedPeriodId = signal<string | null>(null);
  protected readonly checklist = signal<PeriodClosingChecklist | null>(null);
  protected readonly loading = signal(false);
  protected readonly creating = signal(false);
  protected readonly saving = signal(false);
  protected readonly completingTask = signal<PeriodClosingTaskType | null>(null);
  protected pendingNotes = '';

  constructor() {
    this.fiscalYearService.list().subscribe((years) => {
      this.fiscalYears.set(years);
      if (years.length > 0) {
        this.fiscalYearService.listPeriods(years[0].id).subscribe((periods) => {
          this.fiscalPeriods.set(periods);
          if (periods.length > 0) {
            this.onPeriodChange(periods[0].id);
          }
        });
      }
    });
  }

  protected taskLabel(taskType: PeriodClosingTaskType): string {
    return this.translate.instant(`periodClosing.task.${taskType}`);
  }

  protected taskLink(taskType: PeriodClosingTaskType): string | null {
    return TASK_INFO[taskType].routerLink;
  }

  protected onPeriodChange(fiscalPeriodId: string | null): void {
    this.selectedPeriodId.set(fiscalPeriodId);
    this.checklist.set(null);
    this.cancelComplete();

    if (fiscalPeriodId === null) {
      return;
    }

    this.loadChecklist(fiscalPeriodId);
  }

  protected createChecklist(): void {
    const fiscalPeriodId = this.selectedPeriodId();

    if (fiscalPeriodId === null) {
      return;
    }

    this.creating.set(true);

    this.periodClosingService.create(fiscalPeriodId, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('periodClosing.created'));
        this.creating.set(false);
        this.loadChecklist(fiscalPeriodId);
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? this.translate.instant('periodClosing.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected complete(list: PeriodClosingChecklist, item: { taskType: PeriodClosingTaskType }): void {
    this.pendingNotes = '';
    this.completingTask.set(item.taskType);
  }

  protected cancelComplete(): void {
    this.completingTask.set(null);
    this.pendingNotes = '';
  }

  protected confirmComplete(list: PeriodClosingChecklist, item: { taskType: PeriodClosingTaskType }): void {
    this.saving.set(true);

    this.periodClosingService.completeItem(list.id, item.taskType, this.pendingNotes.trim() || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('periodClosing.checkedOff', { task: this.taskLabel(item.taskType) }));
        this.saving.set(false);
        this.cancelComplete();
        this.loadChecklist(list.fiscalPeriodId);
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? this.translate.instant('periodClosing.checkOffFailed'));
        this.saving.set(false);
      },
    });
  }

  protected reopen(list: PeriodClosingChecklist, item: { taskType: PeriodClosingTaskType }): void {
    this.periodClosingService.reopenItem(list.id, item.taskType).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('periodClosing.reopened', { task: this.taskLabel(item.taskType) }));
        this.loadChecklist(list.fiscalPeriodId);
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('periodClosing.reopenFailed')),
    });
  }

  private loadChecklist(fiscalPeriodId: string): void {
    this.loading.set(true);

    this.periodClosingService.get(fiscalPeriodId).subscribe({
      next: (checklist) => {
        this.checklist.set(checklist);
        this.loading.set(false);
      },
      error: () => {
        this.checklist.set(null);
        this.loading.set(false);
      },
    });
  }
}
