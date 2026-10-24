import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { ToastService } from '@greenland/his-shared';
import { WorklistColumn, WorklistPageComponent } from '../shared/worklist-page.component';
import { DueMedicationWorklistItem, MedicationAdministrationService } from './medication-administration.service';
import { enumLabel } from '../shared/enum-label';
import { localDateTime } from '../shared/local-time';

/** Screen 52 worklist -- the nursing medication round: doses due within the hour, and any already late. */
@Component({
  selector: 'his-emr-due-medications-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, WorklistPageComponent],
  template: `
    <his-emr-worklist
      [heading]="'emr.s.medicationsDue' | translate"
      [hint]="'emr.s.dueMedicationsHint' | translate"
      [emptyMessage]="'emr.s.noDosesDueNextHour' | translate"
      [emptyHint]="'emr.s.overdueDosesAppearHere' | translate"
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
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);

  protected readonly items = signal<DueMedicationWorklistItem[]>([]);
  protected readonly loading = signal(true);

  protected readonly columns: WorklistColumn<DueMedicationWorklistItem>[] = [
    { header: this.translate.instant('emr.s.patient'), value: (row) => `${row.patientFirstName} ${row.patientLastName}`, kind: 'strong' },
    { header: this.translate.instant('emr.s.mrn'), value: (row) => row.mrn, kind: 'code' },
    {
      header: this.translate.instant('emr.s.location'),
      value: (row) => (row.wardName ? `${row.wardName} · ${row.roomCode} · ${row.bedCode}` : this.translate.instant('emr.s.outpatient')),
      kind: 'muted',
    },
    { header: this.translate.instant('emr.s.medication'), value: (row) => row.medicationName },
    { header: this.translate.instant('emr.s.dose'), value: (row) => row.dose ?? '—' },
    { header: this.translate.instant('emr.s.route'), value: (row) => enumLabel(this.translate, row.route, (raw) => raw) },
    { header: this.translate.instant('emr.s.due'), value: (row) => localDateTime(row.scheduledAt) },
    { header: this.translate.instant('emr.s.doseState'), value: (row) => (row.isOverdue ? 'Late' : 'Due'), kind: 'status' },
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
        this.toastService.error(this.translate.instant('emr.s.failedToLoadDueMedicationsWorklist'));
        this.loading.set(false);
      },
    });
  }

  protected openChart(item: DueMedicationWorklistItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'mar' } });
  }
}
