import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { ToastService } from '@greenland/his-shared';
import { WorklistColumn, WorklistPageComponent } from '../shared/worklist-page.component';
import { DischargeSummaryService, DraftDischargeSummaryWorklistItem } from './discharge-summary.service';
import { localDateTime } from '../shared/local-time';

/** Screen 52 worklist -- discharge summaries started but never finalised. */
@Component({
  selector: 'his-emr-draft-discharge-summaries-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, WorklistPageComponent],
  template: `
    <his-emr-worklist
      [heading]="'emr.s.pendingDischargeSummaries' | translate"
      [hint]="'emr.s.draftDischargeSummariesHint' | translate"
      [emptyMessage]="'emr.s.everyDischargeSummaryIsFinalised' | translate"
      [rows]="items()"
      [columns]="columns"
      [loading]="loading()"
      [rowTone]="rowTone"
      (rowOpen)="openChart($event)"
    />
  `,
})
export class DraftDischargeSummariesPage {
  private readonly dischargeSummaryService = inject(DischargeSummaryService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly items = signal<DraftDischargeSummaryWorklistItem[]>([]);
  protected readonly loading = signal(true);

  protected readonly columns: WorklistColumn<DraftDischargeSummaryWorklistItem>[] = [
    { header: this.translate.instant('emr.s.patient'), value: (row) => `${row.patientFirstName} ${row.patientLastName}`, kind: 'strong' },
    { header: this.translate.instant('emr.s.mrn'), value: (row) => row.mrn, kind: 'code' },
    { header: this.translate.instant('emr.s.finalDiagnosis'), value: (row) => row.finalDiagnosis ?? this.translate.instant('emr.s.notRecorded') },
    { header: this.translate.instant('emr.s.preparedBy'), value: (row) => row.preparedByName ?? '—' },
    { header: this.translate.instant('emr.s.started'), value: (row) => localDateTime(row.preparedAt) },
  ];

  /** More than two days in draft means the patient has very likely already left. */
  protected readonly rowTone = (row: DraftDischargeSummaryWorklistItem): 'critical' | 'warning' | null =>
    Date.now() - new Date(row.preparedAt).getTime() > 2 * 86_400_000 ? 'warning' : null;

  constructor() {
    this.dischargeSummaryService.getDraftWorklist().subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadDischargeSummaryWorklist'));
        this.loading.set(false);
      },
    });
  }

  protected openChart(item: DraftDischargeSummaryWorklistItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'discharge' } });
  }
}
