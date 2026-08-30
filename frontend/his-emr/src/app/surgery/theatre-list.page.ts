import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { ToastService } from '@greenland/his-shared';
import { WorklistColumn, WorklistPageComponent } from '../shared/worklist-page.component';
import { SurgeryService } from './surgery.service';
import { TheatreListItem } from './surgery.models';

/**
 * The theatre list (spec §29): every case booked or under way, in scheduled order. A case is only
 * safe to start once consent and the safety checklist are both recorded, so the list says which of
 * the two is outstanding rather than leaving it to be discovered in the anaesthetic room.
 */
@Component({
  selector: 'his-emr-theatre-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, WorklistPageComponent],
  template: `
    <his-emr-worklist
      [heading]="'emr.s.theatreList' | translate"
      hint="Cases booked, in theatre or in recovery, earliest first. A case cannot be started until both consent and the safety checklist are recorded."
      emptyMessage="No cases are booked."
      emptyHint="Book a case from the patient's chart, under Procedures → Surgery."
      [rows]="items()"
      [columns]="columns"
      [loading]="loading()"
      [rowTone]="rowTone"
      (rowOpen)="openChart($event)"
    />
  `,
})
export class TheatreListPage {
  private readonly surgeryService = inject(SurgeryService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly items = signal<TheatreListItem[]>([]);
  protected readonly loading = signal(true);

  protected readonly columns: WorklistColumn<TheatreListItem>[] = [
    { header: 'Scheduled', value: (row) => row.scheduledFor.slice(0, 16).replace('T', ' ') },
    { header: 'Patient', value: (row) => `${row.patientFirstName} ${row.patientLastName}`, kind: 'strong' },
    { header: 'MRN', value: (row) => row.mrn, kind: 'code' },
    { header: 'Procedure', value: (row) => row.plannedProcedureName },
    { header: 'Site', value: (row) => siteLabel(row) },
    { header: 'Theatre', value: (row) => row.theatreLocation ?? '—' },
    { header: 'Surgeon', value: (row) => row.primarySurgeonName ?? '—' },
    { header: 'Ready', value: (row) => readinessLabel(row), kind: 'muted' },
    { header: 'Status', value: (row) => row.status, kind: 'status' },
  ];

  /** A case still missing consent or the checklist cannot be started, so it is flagged before the day begins. */
  protected readonly rowTone = (row: TheatreListItem): 'critical' | 'warning' | null => {
    if (row.status !== 'Booked') {
      return null;
    }

    return row.consentRecorded && row.safetyChecklistCompleted ? null : 'warning';
  };

  constructor() {
    this.surgeryService.getTheatreList().subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load the theatre list.');
        this.loading.set(false);
      },
    });
  }

  protected openChart(item: TheatreListItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'surgery' } });
  }
}

function siteLabel(row: TheatreListItem): string {
  const laterality = row.laterality === 'NotApplicable' ? null : row.laterality;
  return [laterality, row.anatomicalSite].filter(Boolean).join(' ') || '—';
}

function readinessLabel(row: TheatreListItem): string {
  const missing: string[] = [];

  if (!row.consentRecorded) {
    missing.push('consent');
  }

  if (!row.safetyChecklistCompleted) {
    missing.push('checklist');
  }

  return missing.length === 0 ? 'Ready' : `Missing ${missing.join(' + ')}`;
}
