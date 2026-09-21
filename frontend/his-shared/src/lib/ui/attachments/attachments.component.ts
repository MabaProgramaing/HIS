import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';

/**
 * One document on a record, as the panel needs to draw it (spec §44; HIS-092).
 *
 * Deliberately not the pharmacy DTO: this component is in his-shared and Inventory will reuse it,
 * so it knows about files and versions and nothing about pharmacy classifications beyond a label
 * the host supplies.
 */
export interface GlAttachment {
  id: string;
  fileName: string;
  contentType: string;
  fileSizeBytes: number;
  version: number;
  isCurrent: boolean;
  /** What kind of document this is, already translated by the host. */
  classificationLabel: string;
  uploadedAt: string;
  uploadedByName: string;
  effectiveDate?: string | null;
  description?: string | null;
  /** 'NotScanned' is the honest default where no scanner exists; it is shown, not hidden. */
  scanStatus?: 'NotScanned' | 'Clean' | 'Infected';
}

export interface GlAttachmentUpload {
  file: File;
  /** Set when this replaces a version rather than adding a new document. */
  replacesAttachmentId: string | null;
}

/**
 * A document panel a record can carry (spec §44; HIS-092).
 *
 * Presentational on purpose: the host owns the HTTP, the permissions and the classification
 * vocabulary, and hands this component a list and four outputs. That is what lets Inventory reuse it
 * without pharmacy leaking into `his-shared`, and it is the same shape `gl-availability-panel` uses.
 *
 * Superseded versions are shown greyed rather than hidden when the host asks for history: the
 * question a reader has is "what did we have at the time", and a panel that only shows what is
 * current cannot answer it.
 */
@Component({
  selector: 'gl-attachments',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule, DatePipe, DecimalPipe, MessageModule, TableModule, TagModule],
  template: `
    <section class="gl-attachments">
      <header class="gl-attachments__header">
        <h3>{{ heading() }}</h3>

        @if (canUpload()) {
          <label class="gl-attachments__upload">
            <input
              type="file"
              [accept]="accept()"
              (change)="onFileChosen($event, null)"
              [attr.aria-label]="uploadLabel()"
            />
            <span>{{ uploadLabel() }}</span>
          </label>
        }
      </header>

      @if (error(); as message) {
        <p-message severity="error" [closable]="false">{{ message }}</p-message>
      }

      @if (attachments().length === 0) {
        <p class="gl-attachments__empty">{{ emptyLabel() }}</p>
      } @else {
        <p-table [value]="attachments()" dataKey="id" styleClass="gl-attachments__table">
          <ng-template #header>
            <tr>
              <th>{{ fileLabel() }}</th>
              <th>{{ kindLabel() }}</th>
              <th>{{ versionLabel() }}</th>
              <th>{{ uploadedLabel() }}</th>
              <th></th>
            </tr>
          </ng-template>
          <ng-template #body let-row>
            <tr [class.gl-attachments__row--superseded]="!row.isCurrent">
              <td>
                {{ row.fileName }}
                <span class="gl-attachments__meta">{{ row.fileSizeBytes / 1024 | number: '1.0-0' }} KB</span>
                @if (row.description) {
                  <span class="gl-attachments__meta">{{ row.description }}</span>
                }
              </td>
              <td>
                {{ row.classificationLabel }}
                @if (row.scanStatus === 'Infected') {
                  <p-tag severity="danger" [value]="infectedLabel()" />
                } @else if (row.scanStatus === 'NotScanned') {
                  <p-tag severity="secondary" [value]="notScannedLabel()" />
                }
              </td>
              <td>
                v{{ row.version }}
                @if (!row.isCurrent) {
                  <p-tag severity="secondary" [value]="supersededLabel()" />
                }
              </td>
              <td>
                {{ row.uploadedAt | date: 'yyyy-MM-dd HH:mm' }}
                <span class="gl-attachments__meta">{{ row.uploadedByName }}</span>
                @if (row.effectiveDate) {
                  <span class="gl-attachments__meta">{{ row.effectiveDate | date: 'yyyy-MM-dd' }}</span>
                }
              </td>
              <td class="gl-attachments__actions">
                <p-button
                  icon="pi pi-download"
                  [text]="true"
                  [label]="downloadLabel()"
                  [disabled]="row.scanStatus === 'Infected'"
                  (onClick)="download.emit(row)"
                />

                @if (canUpload() && row.isCurrent) {
                  <label class="gl-attachments__upload gl-attachments__upload--inline">
                    <input
                      type="file"
                      [accept]="accept()"
                      (change)="onFileChosen($event, row.id)"
                      [attr.aria-label]="replaceLabel() + ' ' + row.fileName"
                    />
                    <span>{{ replaceLabel() }}</span>
                  </label>
                }
              </td>
            </tr>
          </ng-template>
        </p-table>
      }
    </section>
  `,
  styleUrl: './attachments.component.scss',
})
export class AttachmentsComponent {
  readonly attachments = input.required<GlAttachment[]>();

  readonly canUpload = input(false);

  readonly error = input<string | null>(null);

  /** Every label is the host's, because only the host knows the app's language catalogue. */
  readonly heading = input('Attachments');
  readonly uploadLabel = input('Attach a document');
  readonly replaceLabel = input('Replace');
  readonly downloadLabel = input('Download');
  readonly emptyLabel = input('Nothing is attached to this record.');
  readonly fileLabel = input('File');
  readonly kindLabel = input('Kind');
  readonly versionLabel = input('Version');
  readonly uploadedLabel = input('Uploaded');
  readonly supersededLabel = input('Superseded');
  readonly notScannedLabel = input('Not scanned');
  readonly infectedLabel = input('Infected');

  /** What the file picker offers. The server decides what it will actually accept. */
  readonly acceptedTypes = input<string[]>([
    'application/pdf',
    'image/jpeg',
    'image/png',
    'image/tiff',
    'text/plain',
  ]);

  readonly upload = output<GlAttachmentUpload>();

  readonly download = output<GlAttachment>();

  protected readonly accept = computed(() => this.acceptedTypes().join(','));

  protected onFileChosen(event: Event, replacesAttachmentId: string | null): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];

    if (!file) {
      return;
    }

    this.upload.emit({ file, replacesAttachmentId });

    // Cleared so choosing the same file twice in a row still raises an event — otherwise a failed
    // upload cannot be retried without picking a different file first.
    input.value = '';
  }
}
