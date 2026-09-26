import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import {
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
  imports: [ButtonModule, FormsModule, InputTextModule, MessageModule, TableModule, TagModule, TranslatePipe],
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

        <p-table [value]="report.exposure" dataKey="exposureKind" styleClass="pharmacy-table">
          <ng-template #header>
            <tr>
              <th>{{ 'recalls.balance.wentTo' | translate }}</th>
              <th>{{ 'recalls.balance.ward' | translate }}</th>
              <th>{{ 'recalls.balance.patients' | translate }}</th>
              <th>{{ 'recalls.distributed' | translate }}</th>
              <th>{{ 'recalls.balance.retrieved' | translate }}</th>
              <th>{{ 'recalls.balance.unaccounted' | translate }}</th>
            </tr>
          </ng-template>

          <ng-template #body let-group>
            <tr>
              <td>
                <p-tag
                  [severity]="toneOf(group)"
                  [value]="'recalls.exposure.' + group.exposureKind | translate"
                />
              </td>
              <td>{{ group.wardName ?? ('recalls.balance.noWard' | translate) }}</td>
              <td>{{ group.patients }}</td>
              <td>{{ group.distributed }}</td>
              <td>{{ group.retrieved }}</td>
              <td>{{ group.unaccounted }}</td>
            </tr>
          </ng-template>

          <ng-template #emptymessage>
            <tr>
              <td colspan="6">{{ 'recalls.noFollowUps' | translate }}</td>
            </tr>
          </ng-template>
        </p-table>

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
  readonly traceability = input<RecallTraceability | null>(null);
  readonly canManage = input(false);

  readonly quarantine = output<void>();
  readonly closeRequested = output<string | null>();

  protected readonly closureNote = signal('');

  protected readonly toneOf = exposureTone;

  protected readonly blockers = computed(() => {
    const report = this.traceability();
    return report ? closureBlockers(report.reconciliation) : [];
  });

  protected readonly shortfallNeedsExplaining = computed(() => {
    const report = this.traceability();
    return report ? needsShortfallExplanation(report.reconciliation) : false;
  });
}
