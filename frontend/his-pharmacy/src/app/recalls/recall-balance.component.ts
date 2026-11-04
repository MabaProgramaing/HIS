import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { DataTableCellDirective, DataTableComponent, type DataTableColumn } from '@greenland/his-shared';
import {
  RecallExposureGroup,
  RecallTraceability,
  closureBlockers,
  exposureTone,
  needsShortfallExplanation,
} from './recall.models';

/**
 * The recall balance and where the lot went (spec §39; HIS-096).
 *
 * Two numbers matter and neither was on the screen before. What pharmacy actually found on the shelf
 * against what the recall said to block — a shortfall usually means the batch was issued before the
 * notice arrived, and the closure note has to say so. And what left the pharmacy and nobody has
 * accounted for, which is what refuses closure: a closed recall says "this is finished", and saying
 * that while a ward still holds four of the six ampoules it was sent is the failure §39 is about.
 *
 * Its own component with its own stylesheet, so the recalls page keeps its style budget.
 */
@Component({
  selector: 'his-pharmacy-recall-balance',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule, DataTableCellDirective, DataTableComponent, FormsModule, InputTextModule, MessageModule, TagModule, TranslatePipe],
  template: `
    @if (traceability(); as report) {
      <section class="recall-balance">
        <h3>{{ 'recalls.balance.title' | translate }}</h3>

        <dl class="recall-balance__figures">
          <div>
            <dt>{{ 'recalls.balance.blocked' | translate }}</dt>
            <dd>{{ report.reconciliation.quantityBlocked }}</dd>
          </div>
          <div>
            <dt>{{ 'recalls.balance.quarantined' | translate }}</dt>
            <dd>
              {{ report.reconciliation.quantityQuarantined }}
              @if (report.reconciliation.quarantineShortfall > 0) {
                <p-tag
                  severity="warn"
                  [value]="'recalls.balance.shortfall' | translate: { count: report.reconciliation.quarantineShortfall }"
                />
              }
            </dd>
          </div>
          <div>
            <dt>{{ 'recalls.balance.unaccounted' | translate }}</dt>
            <dd>
              {{ report.reconciliation.quantityUnaccounted }}
              @if (report.reconciliation.quantityUnaccounted > 0) {
                <p-tag severity="danger" [value]="'recalls.balance.stillOut' | translate" />
              }
            </dd>
          </div>
        </dl>

        @for (blocker of blockers(); track blocker) {
          <p-message severity="warn" [closable]="false">
            {{ 'recalls.balance.blockers.' + blocker | translate }}
          </p-message>
        }

        @if (report.reconciliation.canClose) {
          <p-message severity="success" [closable]="false">{{ 'recalls.balance.readyToClose' | translate }}</p-message>
        }

        <gl-data-table [items]="report.exposure" [columns]="columns()" [lazy]="false" [rowKey]="'exposureKind'">
          <ng-template glCell="wentTo" let-group>
            <p-tag [severity]="toneOf(group)" [value]="'recalls.exposure.' + group.exposureKind | translate" />
          </ng-template>
        </gl-data-table>

        @if (canManage() && report.status === 'Active') {
          <div class="recall-balance__actions">
            <p-button
              severity="secondary"
              [label]="'recalls.balance.quarantine' | translate"
              (onClick)="quarantine.emit()"
            />

            @if (shortfallNeedsExplaining()) {
              <input
                pInputText
                id="closure-note"
                [ngModel]="closureNote()"
                (ngModelChange)="closureNote.set($event)"
                [placeholder]="'recalls.balance.notePlaceholder' | translate"
              />
            }

            <p-button
              [label]="'recalls.balance.close' | translate"
              [disabled]="!report.reconciliation.canClose || (shortfallNeedsExplaining() && !closureNote().trim())"
              (onClick)="closeRequested.emit(closureNote().trim() || null)"
            />
          </div>
        }
      </section>
    }
  `,
  styleUrl: './recall-balance.component.scss',
})
export class RecallBalanceComponent {
  private readonly translate = inject(TranslateService);

  readonly traceability = input<RecallTraceability | null>(null);
  readonly canManage = input(false);

  readonly quarantine = output<void>();
  readonly closeRequested = output<string | null>();

  protected readonly closureNote = signal('');

  protected readonly toneOf = exposureTone;

  protected readonly columns = computed<DataTableColumn<RecallExposureGroup>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'wentTo', header: this.translate.instant('recalls.balance.wentTo'), alwaysVisible: true, exportable: false },
      { key: 'ward', header: this.translate.instant('recalls.balance.ward'), cell: (row) => row.wardName ?? this.translate.instant('recalls.balance.noWard') },
      { key: 'patients', header: this.translate.instant('recalls.balance.patients'), cell: (row) => String(row.patients) },
      { key: 'distributed', header: this.translate.instant('recalls.distributed'), cell: (row) => String(row.distributed) },
      { key: 'retrieved', header: this.translate.instant('recalls.balance.retrieved'), cell: (row) => String(row.retrieved) },
      { key: 'unaccounted', header: this.translate.instant('recalls.balance.unaccounted'), cell: (row) => String(row.unaccounted) },
    ];
  });

  protected readonly blockers = computed(() => {
    const report = this.traceability();
    return report ? closureBlockers(report.reconciliation) : [];
  });

  protected readonly shortfallNeedsExplaining = computed(() => {
    const report = this.traceability();
    return report ? needsShortfallExplanation(report.reconciliation) : false;
  });
}
