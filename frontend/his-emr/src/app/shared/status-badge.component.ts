import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { clinicalGlyph, clinicalTone, humanizeStatus, severityTone } from './clinical-status';

/**
 * The one way a clinical status or severity is rendered anywhere in the EMR (spec §71/§72).
 * Pass `kind="severity"` for allergy/alert severity words so they map onto the severity ladder
 * rather than the record-status vocabulary.
 */
@Component({
  selector: 'his-emr-status-badge',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="gl-status" [class]="'gl-status--' + tone()" [attr.title]="label()">
      <span class="gl-status__glyph" aria-hidden="true">{{ glyph() }}</span>
      <span class="gl-status__label">{{ label() }}</span>
    </span>
  `,
})
export class StatusBadgeComponent {
  readonly value = input<string | null | undefined>(null);
  readonly kind = input<'status' | 'severity'>('status');

  protected readonly tone = computed(() =>
    this.kind() === 'severity' ? severityTone(this.value()) : clinicalTone(this.value()),
  );

  protected readonly glyph = computed(() => clinicalGlyph(this.tone()));
  protected readonly label = computed(() => humanizeStatus(this.value()));
}
