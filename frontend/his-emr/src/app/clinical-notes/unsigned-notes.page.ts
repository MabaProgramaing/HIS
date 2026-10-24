import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { ToastService } from '@greenland/his-shared';
import { WorklistColumn, WorklistPageComponent } from '../shared/worklist-page.component';
import { UnsignedNoteWorklistItem } from './clinical-note.models';
import { ClinicalNoteService } from './clinical-note.service';
import { localDateTime } from '../shared/local-time';

/** Screen 52 worklist -- documentation written but not yet signed, oldest first. */
@Component({
  selector: 'his-emr-unsigned-notes-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, WorklistPageComponent],
  template: `
    <his-emr-worklist
      [heading]="'emr.s.unsignedNotes' | translate"
      [hint]="'emr.s.unsignedNotesHint' | translate"
      [emptyMessage]="'emr.s.everyClinicalNoteIsSigned' | translate"
      [rows]="items()"
      [columns]="columns"
      [loading]="loading()"
      [rowTone]="rowTone"
      (rowOpen)="openChart($event)"
    />
  `,
})
export class UnsignedNotesPage {
  private readonly noteService = inject(ClinicalNoteService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly items = signal<UnsignedNoteWorklistItem[]>([]);
  protected readonly loading = signal(true);

  protected readonly columns: WorklistColumn<UnsignedNoteWorklistItem>[] = [
    { header: this.translate.instant('emr.s.patient'), value: (row) => `${row.patientFirstName} ${row.patientLastName}`, kind: 'strong' },
    { header: this.translate.instant('emr.s.mrn'), value: (row) => row.mrn, kind: 'code' },
    { header: this.translate.instant('emr.s.note'), value: (row) => row.title },
    { header: this.translate.instant('emr.s.type'), value: (row) => row.noteType },
    { header: this.translate.instant('emr.s.author'), value: (row) => row.authorName ?? '—' },
    { header: this.translate.instant('emr.s.authored'), value: (row) => localDateTime(row.authoredAt) },
    { header: this.translate.instant('emr.s.status'), value: (row) => row.status, kind: 'status' },
  ];

  /** A note left in draft for more than a day is the one that gets forgotten. */
  protected readonly rowTone = (row: UnsignedNoteWorklistItem): 'critical' | 'warning' | null =>
    Date.now() - new Date(row.authoredAt).getTime() > 86_400_000 ? 'warning' : null;

  constructor() {
    this.noteService.getUnsignedWorklist().subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadUnsignedNotesWorklist'));
        this.loading.set(false);
      },
    });
  }

  protected openChart(item: UnsignedNoteWorklistItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'clinicalNotes' } });
  }
}
