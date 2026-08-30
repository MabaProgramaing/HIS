import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { ToastService } from '@greenland/his-shared';
import { WorklistColumn, WorklistPageComponent } from '../shared/worklist-page.component';
import { UnsignedNoteWorklistItem } from './clinical-note.models';
import { ClinicalNoteService } from './clinical-note.service';

/** Screen 52 worklist -- documentation written but not yet signed, oldest first. */
@Component({
  selector: 'his-emr-unsigned-notes-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, WorklistPageComponent],
  template: `
    <his-emr-worklist
      [heading]="'emr.s.unsignedNotes' | translate"
      hint="Notes written but not yet signed, oldest first. Opening a row goes to that patient's Clinical Notes tab, where completing and signing happen."
      emptyMessage="Every clinical note is signed."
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

  protected readonly items = signal<UnsignedNoteWorklistItem[]>([]);
  protected readonly loading = signal(true);

  protected readonly columns: WorklistColumn<UnsignedNoteWorklistItem>[] = [
    { header: 'Patient', value: (row) => `${row.patientFirstName} ${row.patientLastName}`, kind: 'strong' },
    { header: 'MRN', value: (row) => row.mrn, kind: 'code' },
    { header: 'Note', value: (row) => row.title },
    { header: 'Type', value: (row) => row.noteType },
    { header: 'Author', value: (row) => row.authorName ?? '—' },
    { header: 'Authored', value: (row) => row.authoredAt.slice(0, 16).replace('T', ' ') },
    { header: 'Status', value: (row) => row.status, kind: 'status' },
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
        this.toastService.error('Failed to load the unsigned notes worklist.');
        this.loading.set(false);
      },
    });
  }

  protected openChart(item: UnsignedNoteWorklistItem): void {
    this.router.navigate(['/patients', item.patientId], { queryParams: { tab: 'clinicalNotes' } });
  }
}
