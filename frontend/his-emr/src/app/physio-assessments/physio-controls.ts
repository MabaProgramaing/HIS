import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';

/**
 * The assessment form's three small controls. Every coded answer on the form is one of these, so a value is
 * always picked from its options and never typed: a single choice, a set of catalog items, or a number on a
 * fixed scale (NPRS, Oxford grade, reflex grade).
 */

export interface ChoiceOption<T> {
  value: T;
  label: string;
}

/** One answer from a few options; pressing the chosen one again clears it. */
@Component({
  selector: 'his-emr-pa-choice',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pa-choice" role="group" [attr.aria-label]="label()">
      @for (option of options(); track option.value) {
        <button
          type="button"
          class="pa-seg"
          [class.pa-seg--on]="option.value === value()"
          [attr.aria-pressed]="option.value === value()"
          [attr.data-value]="option.value"
          (click)="valueChange.emit(option.value === value() ? null : option.value)"
        >
          {{ option.label }}
        </button>
      }
    </div>
  `,
})
export class PhysioChoiceComponent<T> {
  readonly options = input.required<ChoiceOption<T>[]>();
  readonly value = input<T | null | undefined>(null);
  readonly label = input('');
  readonly valueChange = output<T | null>();
}

/** Any number of a catalog's items. */
@Component({
  selector: 'his-emr-pa-chips',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pa-chips" role="group" [attr.aria-label]="label()">
      @for (option of options(); track option.id) {
        <button
          type="button"
          class="pa-chip"
          [class.pa-chip--on]="chosen().has(option.id)"
          [attr.aria-pressed]="chosen().has(option.id)"
          [attr.data-code]="option.code"
          (click)="toggle(option.id)"
        >
          {{ option.label }}
        </button>
      }
    </div>
  `,
})
export class PhysioChipsComponent {
  readonly options = input.required<{ id: string; code: string; label: string }[]>();
  readonly selected = input<string[] | null | undefined>([]);
  readonly label = input('');
  readonly selectedChange = output<string[]>();

  protected readonly chosen = computed(() => new Set(this.selected() ?? []));

  protected toggle(id: string): void {
    const current = this.selected() ?? [];
    this.selectedChange.emit(current.includes(id) ? current.filter((x) => x !== id) : [...current, id]);
  }
}

/** A number on a fixed scale, one button per step; the earlier value, when there is one, is marked. */
@Component({
  selector: 'his-emr-pa-scale',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pa-scale" role="group" [attr.aria-label]="label()">
      @for (step of steps(); track step.value) {
        <button
          type="button"
          class="pa-n"
          [class.pa-n--on]="step.value === value()"
          [class.pa-n--before]="step.value === before() && step.value !== value()"
          [attr.aria-pressed]="step.value === value()"
          [attr.aria-label]="label() + ' ' + step.label"
          [attr.data-value]="step.value"
          (click)="valueChange.emit(step.value === value() ? null : step.value)"
        >
          {{ step.label }}
        </button>
      }
    </div>
  `,
})
export class PhysioScaleComponent {
  readonly from = input(0);
  readonly to = input(10);
  /** Labels per value where a number is not how the grade is written (reflexes: "+2"). */
  readonly labels = input<Record<number, string> | null>(null);
  readonly value = input<number | null | undefined>(null);
  readonly before = input<number | null | undefined>(null);
  readonly label = input('');
  readonly valueChange = output<number | null>();

  protected readonly steps = computed(() =>
    Array.from({ length: this.to() - this.from() + 1 }, (_, i) => {
      const value = this.from() + i;
      return { value, label: this.labels()?.[value] ?? String(value) };
    }),
  );
}
