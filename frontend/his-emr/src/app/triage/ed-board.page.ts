import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { ApiClient, ToastService } from '@greenland/his-shared';
import { WorklistColumn, WorklistPageComponent } from '../shared/worklist-page.component';

/** One patient in the department. Waiting time is measured from arrival, not from triage. */
export interface EdBoardItem {
  encounterId: string;
  patientId: string;
  patientFirstName: string;
  patientLastName: string;
  mrn: string;
  dateOfBirth: string;
  biologicalSex: string;
  arrivedAt: string;
  waitingMinutes: number;
  acuityLevel: number | null;
  presentingComplaint: string | null;
  painScore: number | null;
  isolationRequired: boolean;
  isolationReason: string | null;
  triagedAt: string | null;
  location: string | null;
  disposition: string | null;
  activeAlertCount: number;
  activeAllergyCount: number;
  unacknowledgedCriticalResultCount: number;
  openOrderCount: number;
}

/**
 * The emergency department board (spec §44). Triage has always recorded acuity and isolation but
 * nobody could see the department as a whole. Rows are ordered sickest first, then longest waiting,
 * and a patient who has not been triaged at all is shown as such rather than sorted out of sight.
 */
@Component({
  selector: 'his-emr-ed-board-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, WorklistPageComponent],
  template: `
    <his-emr-worklist
      [heading]="'emr.s.emergencyDepartment' | translate"
      hint="Everyone currently in the department, sickest first then longest waiting. An untriaged patient sits mid-board until they are seen."
      emptyMessage="The department is empty."
      emptyHint="Patients appear here as soon as an emergency encounter is opened, triaged or not."
      [rows]="items()"
      [columns]="columns"
      [loading]="loading()"
      [rowTone]="rowTone"
      (rowOpen)="openChart($event)"
    />
  `,
})
export class EdBoardPage {
  private readonly apiClient = inject(ApiClient);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly items = signal<EdBoardItem[]>([]);
  protected readonly loading = signal(true);

  protected readonly columns: WorklistColumn<EdBoardItem>[] = [
    { header: 'Acuity', value: (row) => (row.acuityLevel === null ? 'Not triaged' : `${row.acuityLevel}`), kind: 'strong' },
    { header: 'Waiting', value: (row) => formatWait(row.waitingMinutes), kind: 'strong' },
    { header: 'Patient', value: (row) => `${row.patientFirstName} ${row.patientLastName}`, kind: 'strong' },
    { header: 'MRN', value: (row) => row.mrn, kind: 'code' },
    { header: 'Complaint', value: (row) => row.presentingComplaint ?? '—' },
    { header: 'Location', value: (row) => row.location ?? 'Not assigned' },
    { header: 'Flags', value: (row) => flags(row), kind: 'muted' },
    { header: 'Disposition', value: (row) => row.disposition ?? 'Undecided', kind: 'muted' },
  ];

  /**
   * Acuity 1 and 2 are time-critical by definition. Beyond that, a long wait is itself a clinical
   * risk, so a patient waiting over four hours is flagged whatever they were triaged as — including
   * one who has never been triaged.
   */
  protected readonly rowTone = (row: EdBoardItem): 'critical' | 'warning' | null => {
    if ((row.acuityLevel ?? 9) <= 2 || row.unacknowledgedCriticalResultCount > 0) {
      return 'critical';
    }

    if (row.acuityLevel === null || row.waitingMinutes >= 240) {
      return 'warning';
    }

    return null;
  };

  constructor() {
    this.apiClient.get<EdBoardItem[]>('/emr/triage/ed-board').subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load the emergency department board.');
        this.loading.set(false);
      },
    });
  }

  protected openChart(item: EdBoardItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'triage' } });
  }
}

function formatWait(minutes: number): string {
  if (minutes < 60) {
    return `${minutes} min`;
  }

  return `${Math.floor(minutes / 60)}h ${minutes % 60}m`;
}

function flags(row: EdBoardItem): string {
  const parts: string[] = [];

  if (row.isolationRequired) {
    parts.push(row.isolationReason ? `Isolation: ${row.isolationReason}` : 'Isolation');
  }

  if (row.unacknowledgedCriticalResultCount > 0) {
    parts.push(`${row.unacknowledgedCriticalResultCount} critical result${row.unacknowledgedCriticalResultCount === 1 ? '' : 's'}`);
  }

  if (row.activeAlertCount > 0) {
    parts.push(`${row.activeAlertCount} alert${row.activeAlertCount === 1 ? '' : 's'}`);
  }

  if (row.activeAllergyCount > 0) {
    parts.push(`${row.activeAllergyCount} allergy`);
  }

  if (row.openOrderCount > 0) {
    parts.push(`${row.openOrderCount} open order${row.openOrderCount === 1 ? '' : 's'}`);
  }

  return parts.length === 0 ? '—' : parts.join(' · ');
}
