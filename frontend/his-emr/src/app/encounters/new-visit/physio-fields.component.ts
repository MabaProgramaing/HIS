import { ChangeDetectionStrategy, Component, input, model } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { DURATION_UNITS, DurationValue, MonthYear, Option } from './physio-assessment.models';

let nextId = 0;
const fieldId = (prefix: string): string => `pa-${prefix}-${++nextId}`;

/** One choice from the form's options; choosing the selected option again clears it. */
@Component({
  selector: 'his-emr-pa-choice',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  template: `
    <div class="pa-field">
      <span class="pa-field__label" [id]="id">{{ label() | translate }}</span>
      <div class="pa-choice" role="radiogroup" [attr.aria-labelledby]="id">
        @for (option of options(); track option.value) {
          <button
            type="button"
            role="radio"
            class="pa-choice__option"
            [class.pa-choice__option--on]="value() === option.value"
            [attr.aria-checked]="value() === option.value"
            (click)="value.set(value() === option.value ? null : option.value)"
          >
            {{ option.labelKey | translate }}
          </button>
        }
      </div>
    </div>
  `,
  styleUrl: './physio-fields.component.scss',
})
export class PaChoiceComponent<T> {
  readonly label = input.required<string>();
  readonly options = input.required<readonly Option<T>[]>();
  readonly value = model<T | null>(null);
  protected readonly id = fieldId('choice');
}

/** A checklist: any of the form's options. */
@Component({
  selector: 'his-emr-pa-checks',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  template: `
    <fieldset class="pa-field pa-checks">
      <legend class="pa-field__label">{{ label() | translate }}</legend>
      <div class="pa-checks__list">
        @for (option of options(); track option.value) {
          <label class="pa-checks__item">
            <input type="checkbox" [checked]="value().includes(option.value)" (change)="toggle(option.value)" />
            {{ option.labelKey | translate }}
          </label>
        }
      </div>
    </fieldset>
  `,
  styleUrl: './physio-fields.component.scss',
})
export class PaChecksComponent<T> {
  readonly label = input.required<string>();
  readonly options = input.required<readonly Option<T>[]>();
  readonly value = model<T[]>([]);

  protected toggle(option: T): void {
    const current = this.value();
    // Kept in the form's order, whatever order they were ticked in.
    const next = current.includes(option) ? current.filter((v) => v !== option) : [...current, option];
    this.value.set(this.options().map((o) => o.value).filter((v) => next.includes(v)));
  }
}

/** A free entry area, for the form's narrative fields and its headings with no further detail. */
@Component({
  selector: 'his-emr-pa-text',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, TranslatePipe],
  template: `
    <label class="pa-field" [class.pa-field--wide]="wide()" [for]="id">
      <span class="pa-field__label">{{ label() | translate }}</span>
      @if (hint()) {
        <span class="pa-field__hint">{{ hint()! | translate }}</span>
      }
      <span class="pa-text">
        <textarea [id]="id" [rows]="rows()" [attr.maxlength]="max" [ngModel]="value() ?? ''" (ngModelChange)="value.set($event || null)"></textarea>
        <span class="pa-text__counter">{{ (value() ?? '').length }}/{{ max }}</span>
      </span>
    </label>
  `,
  styleUrl: './physio-fields.component.scss',
})
export class PaTextComponent {
  readonly label = input.required<string>();
  readonly hint = input<string | null>(null);
  readonly rows = input(2);
  readonly wide = input(false);
  readonly value = model<string | null>(null);
  protected readonly max = 2000;
  protected readonly id = fieldId('text');
}

/** A numeric entry. */
@Component({
  selector: 'his-emr-pa-number',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, TranslatePipe],
  template: `
    <label class="pa-field" [for]="id">
      <span class="pa-field__label">{{ label() | translate }}</span>
      <input class="pa-input" type="number" inputmode="decimal" [id]="id" [min]="min()" [max]="max()" [step]="step()"
        [ngModel]="value()" (ngModelChange)="set($event)" />
    </label>
  `,
  styleUrl: './physio-fields.component.scss',
})
export class PaNumberComponent {
  readonly label = input.required<string>();
  readonly min = input<number | null>(0);
  readonly max = input<number | null>(null);
  readonly step = input(1);
  readonly value = model<number | null>(null);
  protected readonly id = fieldId('number');

  protected set(raw: number | string | null): void {
    this.value.set(raw === null || raw === '' ? null : Number(raw));
  }
}

/** A number of days, months or years. */
@Component({
  selector: 'his-emr-pa-duration',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, TranslatePipe],
  template: `
    <div class="pa-field">
      <span class="pa-field__label" [id]="id">{{ label() | translate }}</span>
      <div class="pa-inline" role="group" [attr.aria-labelledby]="id">
        <input class="pa-input pa-input--short" type="number" min="0" [attr.aria-label]="label() | translate"
          [ngModel]="value().value" (ngModelChange)="setValue($event)" />
        <div class="pa-choice">
          @for (unit of units; track unit.value) {
            <button type="button" class="pa-choice__option" [class.pa-choice__option--on]="value().unit === unit.value"
              [attr.aria-pressed]="value().unit === unit.value"
              (click)="value.set({ value: value().value, unit: value().unit === unit.value ? null : unit.value })">
              {{ unit.labelKey | translate }}
            </button>
          }
        </div>
      </div>
    </div>
  `,
  styleUrl: './physio-fields.component.scss',
})
export class PaDurationComponent {
  readonly label = input.required<string>();
  readonly value = model<DurationValue>({ value: null, unit: null });
  protected readonly units = DURATION_UNITS;
  protected readonly id = fieldId('duration');

  protected setValue(raw: number | string | null): void {
    this.value.set({ value: raw === null || raw === '' ? null : Number(raw), unit: this.value().unit });
  }
}

/** "Since": a month and a year. */
@Component({
  selector: 'his-emr-pa-month-year',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, TranslatePipe],
  template: `
    <div class="pa-field">
      <span class="pa-field__label" [id]="id">{{ label() | translate }}</span>
      <div class="pa-inline" role="group" [attr.aria-labelledby]="id">
        <select class="pa-input" [attr.aria-label]="'emr.pa.month' | translate" [ngModel]="value().month" (ngModelChange)="value.set({ month: $event, year: value().year })">
          <option [ngValue]="null">{{ 'emr.pa.month' | translate }}</option>
          @for (month of months; track month) {
            <option [ngValue]="month">{{ month }}</option>
          }
        </select>
        <input class="pa-input pa-input--short" type="number" min="1900" [max]="thisYear" [attr.aria-label]="'emr.pa.year' | translate"
          [placeholder]="'emr.pa.year' | translate" [ngModel]="value().year"
          (ngModelChange)="value.set({ month: value().month, year: $event === null || $event === '' ? null : +$event })" />
      </div>
    </div>
  `,
  styleUrl: './physio-fields.component.scss',
})
export class PaMonthYearComponent {
  readonly label = input.required<string>();
  readonly value = model<MonthYear>({ month: null, year: null });
  protected readonly months = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12];
  protected readonly thisYear = new Date().getFullYear();
  protected readonly id = fieldId('since');
}

/** A Yes / No answer that asks for an explanation behind a Yes. */
@Component({
  selector: 'his-emr-pa-yes-no-explain',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [PaChoiceComponent, PaTextComponent],
  template: `
    <div class="pa-pair">
      <his-emr-pa-choice [label]="label()" [options]="yesNo" [value]="value().answer" (valueChange)="value.set({ answer: $event, explanation: value().explanation })" />
      @if (value().answer === true) {
        <his-emr-pa-text label="emr.pa.explain" [value]="value().explanation" (valueChange)="value.set({ answer: value().answer, explanation: $event })" />
      }
    </div>
  `,
  styleUrl: './physio-fields.component.scss',
})
export class PaYesNoExplainComponent {
  readonly label = input.required<string>();
  readonly value = model<{ answer: boolean | null; explanation: string | null }>({ answer: null, explanation: null });
  protected readonly yesNo = [
    { value: true, labelKey: 'emr.s.yes' },
    { value: false, labelKey: 'emr.s.no' },
  ];
}
