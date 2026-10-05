import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
      [hint]="'emr.s.edBoardHint' | translate"
      [emptyMessage]="'emr.s.theDepartmentIsEmpty' | translate"
      [emptyHint]="'emr.s.edBoardEmptyHint' | translate"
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
  private readonly translate = inject(TranslateService);

  protected readonly items = signal<EdBoardItem[]>([]);
  protected readonly loading = signal(true);

  protected readonly columns: WorklistColumn<EdBoardItem>[] = [
    {
      header: this.translate.instant('emr.s.acuity'),
      value: (row) => (row.acuityLevel === null ? this.translate.instant('emr.s.notTriaged') : `${row.acuityLevel}`),
      kind: 'strong',
    },
    { header: this.translate.instant('emr.s.waitingTime'), value: (row) => formatWait(this.translate, row.waitingMinutes), kind: 'strong' },
    { header: this.translate.instant('emr.s.patient'), value: (row) => `${row.patientFirstName} ${row.patientLastName}`, kind: 'strong' },
    { header: this.translate.instant('emr.s.mrn'), value: (row) => row.mrn, kind: 'code' },
    { header: this.translate.instant('emr.s.complaint'), value: (row) => row.presentingComplaint ?? '—' },
    { header: this.translate.instant('emr.s.location'), value: (row) => row.location ?? this.translate.instant('emr.s.notAssigned') },
    { header: this.translate.instant('emr.s.flags'), value: (row) => flags(this.translate, row), kind: 'muted' },
    {
      header: this.translate.instant('emr.s.disposition'),
      value: (row) => row.disposition ?? this.translate.instant('emr.s.undecided'),
      kind: 'muted',
    },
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
        this.toastService.error(this.translate.instant('emr.s.failedToLoadTheEmergencyDepartmentBoard'));
        this.loading.set(false);
      },
    });
  }

  protected openChart(item: EdBoardItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'triage' } });
  }
}

function formatWait(translate: TranslateService, minutes: number): string {
  if (minutes < 60) {
    return translate.instant('emr.s.waitMinutes', { minutes });
  }

  return translate.instant('emr.s.waitHoursMinutes', { hours: Math.floor(minutes / 60), minutes: minutes % 60 });
}

function flags(translate: TranslateService, row: EdBoardItem): string {
  const parts: string[] = [];

  if (row.isolationRequired) {
    parts.push(
      row.isolationReason
        ? translate.instant('emr.s.isolationWithReason', { reason: row.isolationReason })
        : translate.instant('emr.s.isolation'),
    );
  }

  if (row.unacknowledgedCriticalResultCount > 0) {
    const count = row.unacknowledgedCriticalResultCount;
    parts.push(translate.instant(count === 1 ? 'emr.s.criticalResultCountOne' : 'emr.s.criticalResultCountMany', { count }));
  }

  if (row.activeAlertCount > 0) {
    const count = row.activeAlertCount;
    parts.push(translate.instant(count === 1 ? 'emr.s.alertCountOne' : 'emr.s.alertCountMany', { count }));
  }

  if (row.activeAllergyCount > 0) {
    parts.push(translate.instant('emr.s.allergyCount', { count: row.activeAllergyCount }));
  }

  if (row.openOrderCount > 0) {
    const count = row.openOrderCount;
    parts.push(translate.instant(count === 1 ? 'emr.s.openOrderCountOne' : 'emr.s.openOrderCountMany', { count }));
  }

  return parts.length === 0 ? '—' : parts.join(' · ');
}
