import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { ToastService } from '@greenland/his-shared';
import { WorklistColumn, WorklistPageComponent } from '../shared/worklist-page.component';
import { PendingConsultationWorklistItem } from './consultation.models';
import { ConsultationService } from './consultation.service';
import { localDateTime } from '../shared/local-time';

/** Screen 52 worklist -- consultation requests awaiting a consultant's answer. */
@Component({
  selector: 'his-emr-pending-consultations-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, WorklistPageComponent],
  template: `
    <his-emr-worklist
      [heading]="'emr.s.pendingConsultations' | translate"
      [hint]="'emr.s.pendingConsultationsHint' | translate"
      [emptyMessage]="'emr.s.noConsultationIsWaitingForAnAnswer' | translate"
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
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);

  protected readonly items = signal<PendingConsultationWorklistItem[]>([]);
  protected readonly loading = signal(true);

  protected readonly columns: WorklistColumn<PendingConsultationWorklistItem>[] = [
    { header: this.translate.instant('emr.s.patient'), value: (row) => `${row.patientFirstName} ${row.patientLastName}`, kind: 'strong' },
    { header: this.translate.instant('emr.s.mrn'), value: (row) => row.mrn, kind: 'code' },
    { header: this.translate.instant('emr.s.specialty'), value: (row) => row.requestedSpecialty },
    { header: this.translate.instant('emr.s.clinicalQuestion2'), value: (row) => row.clinicalQuestion },
    { header: this.translate.instant('emr.s.requestedBy'), value: (row) => row.requestingProviderName ?? '—' },
    { header: this.translate.instant('emr.s.requested'), value: (row) => localDateTime(row.requestedAt) },
    { header: this.translate.instant('emr.s.urgency'), value: (row) => row.priority, kind: 'severity' },
    { header: this.translate.instant('emr.s.status'), value: (row) => row.status, kind: 'status' },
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
        this.toastService.error(this.translate.instant('emr.s.failedToLoadPendingConsultationsWorklist'));
        this.loading.set(false);
      },
    });
  }

  protected openChart(item: PendingConsultationWorklistItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'consultations' } });
  }
}
