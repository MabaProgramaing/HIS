import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { ToastService } from '@greenland/his-shared';
import { WorklistColumn, WorklistPageComponent } from '../shared/worklist-page.component';
import { PendingConsultationWorklistItem } from './consultation.models';
import { ConsultationService } from './consultation.service';

/** Screen 52 worklist -- consultation requests awaiting a consultant's answer. */
@Component({
  selector: 'his-emr-pending-consultations-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, WorklistPageComponent],
  template: `
    <his-emr-worklist
      [heading]="'emr.s.pendingConsultations' | translate"
      hint="Clinical questions raised but not yet answered, longest-waiting first. Opening a row goes to that patient's Consultations tab."
      emptyMessage="No consultation is waiting for an answer."
      [rows]="items()"
      [columns]="columns"
      [loading]="loading()"
      [rowTone]="rowTone"
      (rowOpen)="openChart($event)"
    />
  `,
})
export class PendingConsultationsPage {
  private readonly consultationService = inject(ConsultationService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly items = signal<PendingConsultationWorklistItem[]>([]);
  protected readonly loading = signal(true);

  protected readonly columns: WorklistColumn<PendingConsultationWorklistItem>[] = [
    { header: 'Patient', value: (row) => `${row.patientFirstName} ${row.patientLastName}`, kind: 'strong' },
    { header: 'MRN', value: (row) => row.mrn, kind: 'code' },
    { header: 'Specialty', value: (row) => row.requestedSpecialty },
    { header: 'Clinical question', value: (row) => row.clinicalQuestion },
    { header: 'Requested by', value: (row) => row.requestingProviderName ?? '—' },
    { header: 'Requested', value: (row) => row.requestedAt.slice(0, 16).replace('T', ' ') },
    { header: 'Urgency', value: (row) => row.priority, kind: 'severity' },
    { header: 'Status', value: (row) => row.status, kind: 'status' },
  ];

  protected readonly rowTone = (row: PendingConsultationWorklistItem): 'critical' | 'warning' | null => {
    if (row.priority === 'Stat') {
      return 'critical';
    }

    return row.priority === 'Urgent' ? 'warning' : null;
  };

  constructor() {
    this.consultationService.getPendingWorklist().subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load the pending consultations worklist.');
        this.loading.set(false);
      },
    });
  }

  protected openChart(item: PendingConsultationWorklistItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'consultations' } });
  }
}
