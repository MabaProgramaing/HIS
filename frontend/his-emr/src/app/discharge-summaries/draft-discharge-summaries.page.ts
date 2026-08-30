import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { ToastService } from '@greenland/his-shared';
import { WorklistColumn, WorklistPageComponent } from '../shared/worklist-page.component';
import { DischargeSummaryService, DraftDischargeSummaryWorklistItem } from './discharge-summary.service';

/** Screen 52 worklist -- discharge summaries started but never finalised. */
@Component({
  selector: 'his-emr-draft-discharge-summaries-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, WorklistPageComponent],
  template: `
    <his-emr-worklist
      [heading]="'emr.s.pendingDischargeSummaries' | translate"
      hint="Summaries left in draft, oldest first. A patient who has gone home without a finalised summary has no handover document for their next clinician."
      emptyMessage="Every discharge summary is finalised."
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

  protected readonly items = signal<DraftDischargeSummaryWorklistItem[]>([]);
  protected readonly loading = signal(true);

  protected readonly columns: WorklistColumn<DraftDischargeSummaryWorklistItem>[] = [
    { header: 'Patient', value: (row) => `${row.patientFirstName} ${row.patientLastName}`, kind: 'strong' },
    { header: 'MRN', value: (row) => row.mrn, kind: 'code' },
    { header: 'Final diagnosis', value: (row) => row.finalDiagnosis ?? 'Not recorded' },
    { header: 'Prepared by', value: (row) => row.preparedByName ?? '—' },
    { header: 'Started', value: (row) => row.preparedAt.slice(0, 16).replace('T', ' ') },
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
        this.toastService.error('Failed to load the discharge summary worklist.');
        this.loading.set(false);
      },
    });
  }

  protected openChart(item: DraftDischargeSummaryWorklistItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'discharge' } });
  }
}
