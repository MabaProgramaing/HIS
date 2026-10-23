import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { OutcomeInstrument, bilingual } from './outcome-measure.models';

/** Toggle chips for choosing outcome instruments (the measures a follow-up asks for). */
@Component({
  selector: 'his-emr-instrument-picker',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="ip" role="group" [attr.aria-label]="label()">
      @for (instrument of instruments(); track instrument.code) {
        <button
          type="button"
          class="ip__chip"
          [class.ip__chip--on]="selected().includes(instrument.code)"
          [attr.aria-pressed]="selected().includes(instrument.code)"
          [attr.data-instrument]="instrument.code"
          [title]="name(instrument)"
          (click)="toggle(instrument.code)"
        >
          {{ instrument.shortName }}
        </button>
      }
    </div>
  `,
  styles: `
    .ip { display: flex; flex-wrap: wrap; gap: 6px; }
    .ip__chip { padding: 5px 12px; border: 1px solid var(--gl-color-border); border-radius: 999px; background: var(--gl-color-bg); color: inherit; font: inherit; font-size: 13px; font-weight: 600; cursor: pointer; }
    .ip__chip--on { border-color: var(--gl-color-primary); background: var(--gl-color-primary); color: #fff; }
  `,
})
export class InstrumentPickerComponent {
  private readonly translate = inject(TranslateService);

  readonly instruments = input<readonly OutcomeInstrument[]>([]);
  readonly selected = input<readonly string[]>([]);
  readonly label = input('');
  readonly selectedChange = output<string[]>();

  private readonly arabic = computed(() => this.translate.currentLang() === 'ar');

  protected name(instrument: OutcomeInstrument): string {
    return bilingual(this.arabic(), instrument.nameEn, instrument.nameAr);
  }

  protected toggle(code: string): void {
    const current = this.selected();
    this.selectedChange.emit(current.includes(code) ? current.filter((c) => c !== code) : [...current, code]);
  }
}
