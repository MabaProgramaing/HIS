import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { DischargeLine, DischargePlan, hoursWaiting, progressLabel, statusTone } from './discharge.models';
import { DischargeService } from './discharge.service';

/**
 * The discharge board (spec §30; HIS-095): who is waiting on pharmacy to go home.
 *
 * The status on each row is computed from the lines, never typed, and a plan with medicines still
 * to bag reads "3 / 4 · Partially ready" rather than a green tick. Discharge planning reads the same
 * fact through `Pharmacy.DischargeMedicationStatus`, so the ward and the pharmacy cannot disagree
 * about whether the patient can leave.
 */
@Component({
  selector: 'his-pharmacy-discharge-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DatePipe,
    FormsModule,
    InputNumberModule,
    InputTextModule,
    MessageModule,
    PharmacyNavComponent,
    RouterLink,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="discharge">
        <header class="discharge__header">
          <div>
            <h1>{{ 'discharge.title' | translate }}</h1>
            <p class="discharge__subtitle">{{ 'discharge.subtitle' | translate }}</p>
          </div>

          <div class="discharge__controls">
            <p-checkbox
              inputId="unready-only"
              [binary]="true"
              [ngModel]="unreadyOnly()"
              (ngModelChange)="setUnreadyOnly($event)"
            />
            <label for="unready-only">{{ 'discharge.unreadyOnly' | translate }}</label>
            <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          </div>
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        @if (!plans().length && !loading()) {
          <p-message severity="info" [closable]="false">{{ 'discharge.empty' | translate }}</p-message>
        }

        @for (plan of plans(); track plan.id) {
          <section class="discharge__plan">
            <header class="discharge__plan-head">
              <div>
                <h2>{{ plan.patientName }}</h2>
                <span class="discharge__meta">
                  {{ plan.mrn }} · {{ plan.wardName ?? ('discharge.noWard' | translate) }} ·
                  {{ 'discharge.waiting' | translate: { hours: hoursOf(plan) } }}
                </span>
              </div>

              <div class="discharge__status">
                <p-tag [severity]="toneOf(plan.status)" [value]="'discharge.statuses.' + plan.status | translate" />
                <p-tag severity="secondary" [value]="progressOf(plan)" />
              </div>
            </header>

            @if (plan.status === 'NotStarted') {
              <p-message severity="warn" [closable]="false">{{ 'discharge.notStartedHint' | translate }}</p-message>
            }

            <p-table [value]="plan.lines" dataKey="id" styleClass="pharmacy-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'discharge.medication' | translate }}</th>
                  <th>{{ 'discharge.quantity' | translate }}</th>
                  <th>{{ 'discharge.daysSupply' | translate }}</th>
                  <th>{{ 'discharge.handover' | translate }}</th>
                </tr>
              </ng-template>

              <ng-template #body let-line>
                <tr>
                  <td>
                    {{ line.medicationDisplay }}
                    @if (line.pharmacyOrderId) {
                      <p-button
                        size="small"
                        [text]="true"
                        icon="pi pi-external-link"
                        [routerLink]="['/queue', line.pharmacyOrderId]"
                        [label]="'profile.pending.openInQueue' | translate"
                      />
                    }
                  </td>
                  <td>{{ line.quantityToSupply }}</td>
                  <td>{{ line.daysSupply ?? '—' }}</td>
                  <td>
                    @if (line.isSupplied) {
                      <p-tag severity="success" [value]="'discharge.supplied' | translate" />
                      <span class="discharge__meta">{{ line.suppliedAt | date: 'short' }}</span>
                      @if (line.labelPrintedAt) {
                        <p-tag severity="secondary" [value]="'discharge.labelled' | translate" />
                      }
                    } @else if (canRecord()) {
                      <p-button
                        size="small"
                        [label]="'discharge.markSupplied' | translate"
                        (onClick)="supply(line)"
                      />
                      <p-button
                        size="small"
                        severity="danger"
                        [text]="true"
                        icon="pi pi-trash"
                        [label]="'common.remove' | translate"
                        (onClick)="removeLine(line)"
                      />
                    } @else {
                      <span class="discharge__meta">{{ 'discharge.notSupplied' | translate }}</span>
                    }
                  </td>
                </tr>
              </ng-template>

              <ng-template #emptymessage>
                <tr>
                  <td colspan="4">{{ 'discharge.noLines' | translate }}</td>
                </tr>
              </ng-template>
            </p-table>

            @if (canRecord()) {
              <div class="discharge__add">
                <input
                  pInputText
                  [id]="'medication-' + plan.id"
                  [ngModel]="draftMedication[plan.id] ?? ''"
                  (ngModelChange)="draftMedication[plan.id] = $event"
                  [placeholder]="'discharge.medication' | translate"
                />
                <p-inputnumber
                  [inputId]="'quantity-' + plan.id"
                  [ngModel]="draftQuantity[plan.id] ?? null"
                  (ngModelChange)="draftQuantity[plan.id] = $event"
                  [min]="0"
                  [placeholder]="'discharge.quantity' | translate"
                />
                <p-inputnumber
                  [inputId]="'days-' + plan.id"
                  [ngModel]="draftDays[plan.id] ?? null"
                  (ngModelChange)="draftDays[plan.id] = $event"
                  [min]="0"
                  [placeholder]="'discharge.daysSupply' | translate"
                />
                <p-button
                  [label]="'discharge.addLine' | translate"
                  [disabled]="!canAdd(plan)"
                  (onClick)="addLine(plan)"
                />
              </div>
            }
          </section>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './discharge.page.scss',
})
export class DischargePage {
  private readonly discharge = inject(DischargeService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly plans = signal<DischargePlan[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly unreadyOnly = signal(true);

  protected draftMedication: Partial<Record<string, string>> = {};
  protected draftQuantity: Record<string, number | null> = {};
  protected draftDays: Record<string, number | null> = {};

  protected readonly canRecord = computed(() => this.permissions.hasPermission('pharmacy:discharge:record'));

  protected readonly toneOf = statusTone;
  protected readonly progressOf = progressLabel;
  protected readonly hoursOf = (plan: DischargePlan) => hoursWaiting(plan.startedAt);

  constructor() {
    this.load();
  }

  protected setUnreadyOnly(value: boolean): void {
    this.unreadyOnly.set(value);
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.discharge.board(null, this.unreadyOnly()).subscribe({
      next: (rows) => {
        this.plans.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.error.set(this.translate.instant('discharge.loadFailed'));
        this.loading.set(false);
      },
    });
  }

  protected canAdd(plan: DischargePlan): boolean {
    return !!this.draftMedication[plan.id]?.trim() && (this.draftQuantity[plan.id] ?? 0) > 0;
  }

  protected addLine(plan: DischargePlan): void {
    const medicationDisplay = this.draftMedication[plan.id]?.trim();
    const quantityToSupply = this.draftQuantity[plan.id] ?? 0;

    if (!medicationDisplay || quantityToSupply <= 0) {
      return;
    }

    this.discharge
      .addLine(plan.id, {
        medicationDisplay,
        quantityToSupply,
        daysSupply: this.draftDays[plan.id] ?? null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('discharge.lineAdded'));
          delete this.draftMedication[plan.id];
          delete this.draftQuantity[plan.id];
          delete this.draftDays[plan.id];
          this.load();
        },
        error: (err: { message?: string }) =>
          this.toastService.error(err?.message || this.translate.instant('discharge.saveFailed')),
      });
  }

  protected removeLine(line: DischargeLine): void {
    this.discharge.removeLine(line.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('discharge.lineRemoved'));
        this.load();
      },
      error: (err: { message?: string }) =>
        this.toastService.error(err?.message || this.translate.instant('discharge.saveFailed')),
    });
  }

  protected supply(line: DischargeLine): void {
    // The label is printed as the bag is made up, so recording the hand-over records the label too.
    this.discharge.supply(line.id, { labelPrinted: true }).subscribe({
      next: (status) => {
        this.toastService.success(this.translate.instant('discharge.statuses.' + status));
        this.load();
      },
      error: (err: { message?: string }) =>
        this.toastService.error(err?.message || this.translate.instant('discharge.saveFailed')),
    });
  }
}
