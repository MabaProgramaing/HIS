import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { CheckboxModule } from 'primeng/checkbox';
import { TableModule } from 'primeng/table';
import { ToastService } from '@greenland/his-shared';
import { PatientAccessLogEntry, RecordCorrectionService } from '../../record-corrections/record-correction.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';

/**
 * Who has opened this chart (spec §86).
 *
 * The system has always written this trail; nobody inside the EMR could read it, which makes the
 * deterrent value of auditing close to zero. Break-glass and sensitive-record access are separated
 * out at the top, because those are the entries anyone reading an access log is actually looking
 * for. Reading this is itself an audited chart access.
 */
@Component({
  selector: 'his-emr-access-log-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, DatePipe, FormsModule, CheckboxModule, TableModule, SectionCardComponent, EmptyStateComponent],
  template: `
    <div class="access-log-tab">
      <his-emr-section
        [heading]="'emr.s.breakGlassAndSensitiveAccess' | translate"
        [count]="loading() ? null : sensitiveEntries().length"
        subtitle="access that bypassed or reached beyond ordinary permissions"
      >
        @if (loading()) {
          <p class="access-log-tab__meta">{{ 'emr.s.loadingTheAccessTrail' | translate }}</p>
        } @else if (sensitiveEntries().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noBreakGlassOrSensitiveAccessRecorded' | translate"
            [hint]="'emr.s.ordinaryChartViewsAreListedBelow' | translate"
          />
        } @else {
          <p-table [value]="sensitiveEntries()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.when' | translate }}</th>
                <th>{{ 'emr.s.who' | translate }}</th>
                <th>{{ 'emr.s.what' | translate }}</th>
                <th>{{ 'emr.s.result' | translate }}</th>
                <th>{{ 'emr.s.reasonDetail' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-entry>
              <tr class="gl-row--critical">
                <td>{{ entry.occurredAt | date: 'short' }}</td>
                <td class="access-log-tab__name">{{ entry.actorName ?? entry.actorUsername ?? 'Unknown' }}</td>
                <td>{{ label(entry.eventType) }}</td>
                <td>{{ entry.result }}</td>
                <td>{{ entry.metadata ?? '—' }}</td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      <his-emr-section [heading]="'emr.s.accessHistory' | translate" [count]="loading() ? null : filteredEntries().length">
        <label section-actions class="access-log-tab__field access-log-tab__field--inline" for="access-log-failures">
          <p-checkbox
            inputId="access-log-failures"
            [binary]="true"
            [ngModel]="failuresOnly()"
            [ngModelOptions]="{ standalone: true }"
            (ngModelChange)="failuresOnly.set($event)"
          />
          {{ 'emr.s.refusedAttemptsOnly' | translate }}
        </label>

        @if (loading()) {
          <p class="access-log-tab__meta">{{ 'emr.s.loading' | translate }}</p>
        } @else if (filteredEntries().length === 0) {
          <his-emr-empty
            [message]="failuresOnly() ? 'No refused access attempts on this chart.' : 'No recorded access to this chart.'"
            hint="Chart views, sensitive-record access and break-glass are all written to this trail as they happen."
          />
        } @else {
          <p-table [value]="filteredEntries()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.when' | translate }}</th>
                <th>{{ 'emr.s.who' | translate }}</th>
                <th>{{ 'emr.s.what' | translate }}</th>
                <th>{{ 'emr.s.result' | translate }}</th>
                <th>{{ 'emr.s.from' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-entry>
              <tr [class.gl-row--warning]="entry.result !== 'Success'">
                <td>{{ entry.occurredAt | date: 'short' }}</td>
                <td class="access-log-tab__name">{{ entry.actorName ?? entry.actorUsername ?? 'Unknown' }}</td>
                <td>{{ label(entry.eventType) }}</td>
                <td>{{ entry.result }}</td>
                <td class="access-log-tab__code">{{ entry.ipAddress ?? '—' }}</td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>
    </div>
  `,
})
export class AccessLogTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly correctionService = inject(RecordCorrectionService);
  private readonly toastService = inject(ToastService);

  protected readonly entries = signal<PatientAccessLogEntry[]>([]);
  protected readonly loading = signal(false);
  protected readonly failuresOnly = signal(false);

  protected readonly sensitiveEntries = computed(() => this.entries().filter((entry) => entry.isSensitive));

  protected readonly filteredEntries = computed(() =>
    this.failuresOnly() ? this.entries().filter((entry) => entry.result !== 'Success') : this.entries(),
  );

  ngOnInit(): void {
    this.loading.set(true);

    this.correctionService.getAccessLog(this.patientId).subscribe({
      next: (entries) => {
        this.entries.set(entries);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load the access log.');
        this.loading.set(false);
      },
    });
  }

  protected label(eventType: string): string {
    return EVENT_LABELS[eventType] ?? eventType;
  }
}

const EVENT_LABELS: Record<string, string> = {
  'emr.patient.chart_viewed': 'Chart opened',
  'emr.patient.sensitive_chart_accessed': 'Sensitive record accessed',
  'emr.patient.break_glass_access_requested': 'Break-glass access',
};
