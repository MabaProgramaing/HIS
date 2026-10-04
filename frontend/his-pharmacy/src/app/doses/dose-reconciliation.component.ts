import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { DoseReconciliationSummary } from './doses.models';
import { DosesService } from './doses.service';

/**
 * The dose-level picture for one order (spec §25, §27; HIS-094).
 *
 * The quantity reconciliation next to it answers "how much left the pharmacy"; this answers "how
 * many doses went into the patient", which is the number a pharmacist chasing a discrepancy works
 * from. Three refusals on one order is the point at which the question stops being the ward's and
 * starts being the prescription's.
 */
@Component({
  selector: 'his-pharmacy-dose-reconciliation',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MessageModule, TagModule, TranslatePipe],
  template: `
    @if (summary(); as data) {
      @if (data.totalDoses > 0) {
        <section class="dose-recon">
          <h2>{{ 'doses.reconciliationTitle' | translate }}</h2>

          @if (data.shouldReview) {
            <p-message severity="warn" [closable]="false">
              {{ 'doses.reviewTrigger' | translate: { count: data.refusedOrMissedCount, threshold: data.reviewThreshold } }}
            </p-message>
          }

          <dl class="dose-recon__figures">
            <div>
              <dt>{{ 'doses.figures.total' | translate }}</dt>
              <dd>{{ data.totalDoses }}</dd>
            </div>
            <div>
              <dt>{{ 'doses.figures.given' | translate }}</dt>
              <dd>{{ data.givenCount }}</dd>
            </div>
            <div>
              <dt>{{ 'doses.figures.refusedOrMissed' | translate }}</dt>
              <dd>{{ data.refusedOrMissedCount }}</dd>
            </div>
            <div>
              <dt>{{ 'doses.figures.outstanding' | translate }}</dt>
              <dd>
                {{ data.outstandingCount }}
                @if (data.outstandingCount > 0) {
                  <p-tag severity="danger" [value]="'doses.unaccounted' | translate" />
                }
              </dd>
            </div>
            <div>
              <dt>{{ 'doses.figures.returned' | translate }}</dt>
              <dd>{{ data.returnedCount }}</dd>
            </div>
            <div>
              <dt>{{ 'doses.figures.wasted' | translate }}</dt>
              <dd>{{ data.wastedCount }}</dd>
            </div>
            <div>
              <dt>{{ 'doses.figures.reversed' | translate }}</dt>
              <dd>{{ data.reversedCount }}</dd>
            </div>
          </dl>
        </section>
      }
    }
  `,
  styleUrl: './dose-reconciliation.component.scss',
})
export class DoseReconciliationComponent {
  private readonly doses = inject(DosesService);

  readonly pharmacyOrderId = input.required<string>();

  private readonly loaded = signal<DoseReconciliationSummary | null>(null);

  protected readonly summary = computed(() => this.loaded());

  constructor() {
    effect(() => {
      const orderId = this.pharmacyOrderId();
      if (!orderId) {
        return;
      }

      // A dose count nobody is entitled to see is not an error worth shouting about on an order
      // screen: the panel simply does not appear.
      this.doses.summary(orderId).subscribe({
        next: (summary) => this.loaded.set(summary),
        error: () => this.loaded.set(null),
      });
    });
  }
}
