import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { ToastService } from '@greenland/his-shared';
import { WorklistColumn, WorklistPageComponent } from '../shared/worklist-page.component';
import { SurgeryService } from './surgery.service';
import { TheatreListItem } from './surgery.models';
import { localDateTime } from '../shared/local-time';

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
      [hint]="'emr.s.theatreListHint' | translate"
      [emptyMessage]="'emr.s.noCasesAreBooked' | translate"
      [emptyHint]="'emr.s.theatreListEmptyHint' | translate"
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
  private readonly translate = inject(TranslateService);

  protected readonly items = signal<TheatreListItem[]>([]);
  protected readonly loading = signal(true);

  protected readonly columns: WorklistColumn<TheatreListItem>[] = [
    { header: this.translate.instant('emr.s.scheduled'), value: (row) => localDateTime(row.scheduledFor) },
    { header: this.translate.instant('emr.s.patient'), value: (row) => `${row.patientFirstName} ${row.patientLastName}`, kind: 'strong' },
    { header: this.translate.instant('emr.s.mrn'), value: (row) => row.mrn, kind: 'code' },
    { header: this.translate.instant('emr.s.procedure'), value: (row) => row.plannedProcedureName },
    { header: this.translate.instant('emr.s.site'), value: (row) => siteLabel(row) },
    { header: this.translate.instant('emr.s.theatre'), value: (row) => row.theatreLocation ?? '—' },
    { header: this.translate.instant('emr.s.surgeon'), value: (row) => row.primarySurgeonName ?? '—' },
    { header: this.translate.instant('emr.s.ready'), value: (row) => readinessLabel(row, this.translate), kind: 'muted' },
    { header: this.translate.instant('emr.s.status'), value: (row) => row.status, kind: 'status' },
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
        this.toastService.error(this.translate.instant('emr.s.failedToLoadTheatreList'));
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

function readinessLabel(row: TheatreListItem, translate: TranslateService): string {
  if (!row.consentRecorded && !row.safetyChecklistCompleted) {
    return translate.instant('emr.s.missingConsentAndChecklist');
  }

  if (!row.consentRecorded) {
    return translate.instant('emr.s.missingConsent');
  }

  if (!row.safetyChecklistCompleted) {
    return translate.instant('emr.s.missingChecklist');
  }

  return translate.instant('emr.s.ready');
}
