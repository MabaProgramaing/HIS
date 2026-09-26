import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { ToastService } from '@greenland/his-shared';
import { WorklistColumn, WorklistPageComponent } from '../shared/worklist-page.component';
import { DueMedicationWorklistItem, MedicationAdministrationService } from './medication-administration.service';

/** Screen 52 worklist -- the nursing medication round: doses due within the hour, and any already late. */
@Component({
  selector: 'his-emr-due-medications-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, WorklistPageComponent],
  template: `
    <his-emr-worklist
      [heading]="'emr.s.medicationsDue' | translate"
      hint="Scheduled doses that are already late or fall due within the hour, most overdue first. Opening a row goes to that patient's MAR, where administration is recorded."
      emptyMessage="No doses are due in the next hour."
      emptyHint="Overdue doses would appear here too."
      [rows]="items()"
      [columns]="columns"
      [loading]="loading()"
      [rowTone]="rowTone"
      (rowOpen)="openChart($event)"
    />
  `,
})
export class DueMedicationsPage {
  private readonly administrationService = inject(MedicationAdministrationService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly items = signal<DueMedicationWorklistItem[]>([]);
  protected readonly loading = signal(true);

  protected readonly columns: WorklistColumn<DueMedicationWorklistItem>[] = [
    { header: 'Patient', value: (row) => `${row.patientFirstName} ${row.patientLastName}`, kind: 'strong' },
    { header: 'MRN', value: (row) => row.mrn, kind: 'code' },
    {
      header: 'Location',
      value: (row) => (row.wardName ? `${row.wardName} · ${row.roomCode} · ${row.bedCode}` : 'Outpatient'),
      kind: 'muted',
    },
    { header: 'Medication', value: (row) => row.medicationName },
    { header: 'Dose', value: (row) => row.dose ?? '—' },
    { header: 'Route', value: (row) => row.route ?? '—' },
    { header: 'Due', value: (row) => row.scheduledAt.slice(0, 16).replace('T', ' ') },
    { header: 'State', value: (row) => (row.isOverdue ? 'Late' : 'Due'), kind: 'status' },
  ];

  protected readonly rowTone = (row: DueMedicationWorklistItem): 'critical' | 'warning' | null =>
    row.isOverdue ? 'critical' : null;

  constructor() {
    this.administrationService.getDueWorklist().subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load the medications due worklist.');
        this.loading.set(false);
      },
    });
  }

  protected openChart(item: DueMedicationWorklistItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'mar' } });
  }
}
