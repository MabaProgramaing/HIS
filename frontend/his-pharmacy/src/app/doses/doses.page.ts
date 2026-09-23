import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  DISPOSITION_ACTIONS,
  DoseDisposition,
  DoseDispositionAction,
  hoursOverdue,
  overdueTone,
} from './doses.models';
import { DosesService } from './doses.service';

/**
 * Doses the ward did not give (spec §25, §27; HIS-094).
 *
 * The medicine for each of these rows left the pharmacy and did not go into a patient. Until
 * somebody says where it went, the dispensed quantity and the ward drawer disagree — and a
 * controlled drug in that state is a legal problem, not a bookkeeping one.
 *
 * The window is the reason this list is worth opening: a dose is not chased the minute its time
 * passes, because wards give medicines in a round.
 */
@Component({
  selector: 'his-pharmacy-doses-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    DatePipe,
    FormsModule,
    InputNumberModule,
    MessageModule,
    PharmacyNavComponent,
    RouterLink,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="doses">
        <header class="doses__header">
          <div>
            <h1>{{ 'doses.title' | translate }}</h1>
            <p class="doses__subtitle">{{ 'doses.subtitle' | translate }}</p>
          </div>

          <div class="doses__controls">
            <label for="window">{{ 'doses.window' | translate }}</label>
            <p-inputnumber
              inputId="window"
              [ngModel]="windowMinutes()"
              (ngModelChange)="setWindow($event)"
              [min]="0"
              [max]="1440"
              [showButtons]="true"
              [step]="15"
            />
            <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          </div>
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <p-message severity="info" [closable]="false">{{ 'doses.notice' | translate }}</p-message>

        <p-table [value]="rows()" dataKey="id" [loading]="loading()" styleClass="pharmacy-table">
          <ng-template #header>
            <tr>
              <th>{{ 'doses.patient' | translate }}</th>
              <th>{{ 'doses.ward' | translate }}</th>
              <th>{{ 'doses.medication' | translate }}</th>
              <th>{{ 'doses.scheduled' | translate }}</th>
              <th>{{ 'doses.wardSaid' | translate }}</th>
              <th>{{ 'doses.action' | translate }}</th>
            </tr>
          </ng-template>

          <ng-template #body let-row>
            <tr>
              <td>
                <a [routerLink]="['/queue', row.pharmacyOrderId]">{{ row.patientName }}</a>
                @if (row.mrn) {
                  <span class="doses__meta">{{ row.mrn }}</span>
                }
              </td>
              <td>{{ row.wardName ?? ('doses.noWard' | translate) }}</td>
              <td>{{ row.medicationDisplay }}</td>
              <td>
                {{ row.scheduledAt | date: 'short' }}
                <p-tag
                  [severity]="toneOf(hoursOf(row))"
                  [value]="'doses.overdueHours' | translate: { hours: hoursOf(row) }"
                />
              </td>
              <td>
                <p-tag severity="warn" [value]="'doses.statuses.' + row.administrationStatus | translate" />
              </td>
              <td>
                @if (canReconcile()) {
                  <div class="doses__decide">
                    <p-select
                      [options]="actions"
                      [ngModel]="pending[row.id] ?? null"
                      (ngModelChange)="pending[row.id] = $event"
                      [placeholder]="'doses.choose' | translate"
                      optionLabel="label"
                      optionValue="value"
                      [appendTo]="'body'"
                    />
                    <p-button
                      [label]="'doses.record' | translate"
                      [disabled]="!pending[row.id]"
                      size="small"
                      (onClick)="record(row)"
                    />
                  </div>
                } @else {
                  <span class="doses__meta">{{ 'doses.readOnly' | translate }}</span>
                }
              </td>
            </tr>
          </ng-template>

          <ng-template #emptymessage>
            <tr>
              <td colspan="6">{{ 'doses.empty' | translate }}</td>
            </tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './doses.page.scss',
})
export class DosesPage {
  private readonly doses = inject(DosesService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly rows = signal<DoseDisposition[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly windowMinutes = signal(60);

  /** The chosen action per row, so one open select does not apply to every dose on the list. */
  protected pending: Record<string, DoseDispositionAction | null> = {};

  protected readonly canReconcile = computed(() => this.permissions.hasPermission('pharmacy:doses:reconcile'));

  protected readonly actions = DISPOSITION_ACTIONS.map((value) => ({
    label: this.translate.instant('doses.actions.' + value),
    value,
  }));

  protected readonly hoursOf = (row: DoseDisposition) => hoursOverdue(row.scheduledAt);
  protected readonly toneOf = overdueTone;

  constructor() {
    this.load();
  }

  protected setWindow(minutes: number | null): void {
    this.windowMinutes.set(minutes ?? 0);
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.doses.toReconcile(null, this.windowMinutes()).subscribe({
      next: (rows) => {
        this.rows.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.error.set(this.translate.instant('doses.loadFailed'));
        this.loading.set(false);
      },
    });
  }

  protected record(row: DoseDisposition): void {
    const action = this.pending[row.id];
    if (!action) {
      return;
    }

    // A returned dose is recorded on the return itself, which moves the stock; saying "returned"
    // here without that return would clear the row and leave the medicine unaccounted for.
    if (action === 'Returned') {
      this.toastService.warning(this.translate.instant('doses.returnedElsewhere'));
      return;
    }

    this.doses.recordDisposition(row.id, { action }).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('doses.recorded'));
        this.pending[row.id] = null;
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('doses.recordFailed')),
    });
  }
}
