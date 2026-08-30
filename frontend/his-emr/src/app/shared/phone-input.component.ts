import { ChangeDetectionStrategy, Component, Input, computed, forwardRef, inject, signal } from '@angular/core';
import { FormsModule, NG_VALUE_ACCESSOR, ControlValueAccessor } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { LanguageService } from '@greenland/his-shared';
import { COUNTRIES } from './countries';

/**
 * A phone number as two structured parts: a searchable country-code autocomplete over every
 * country, and the local number beside it. The control's outward value stays one string in the
 * international form the record already stores ("+962791234567"), parsed back into its parts by
 * the longest matching dialling prefix when an existing number loads.
 */
@Component({
  selector: 'his-emr-phone-input',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, SelectModule, InputTextModule],
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => PhoneInputComponent), multi: true }],
  template: `
    <div class="phone-input">
      <span class="phone-input__label">{{ label }}</span>
      <div class="phone-input__row" dir="ltr">
        <p-select
          class="phone-input__dial"
          [options]="options()"
          optionLabel="label"
          optionValue="iso"
          [filter]="true"
          filterBy="label,dial,en,ar"
          [ngModel]="iso()"
          [ngModelOptions]="{ standalone: true }"
          (ngModelChange)="onIsoChange($event)"
          [disabled]="disabled()"
          appendTo="body"
        />
        <input
          pInputText
          class="phone-input__number"
          type="tel"
          inputmode="tel"
          [ngModel]="number()"
          [ngModelOptions]="{ standalone: true }"
          (ngModelChange)="onNumberChange($event)"
          [disabled]="disabled()"
          placeholder="79 000 0000"
        />
      </div>
    </div>
  `,
})
export class PhoneInputComponent implements ControlValueAccessor {
  @Input() label = '';

  private readonly languageService = inject(LanguageService);

  protected readonly iso = signal('JO');
  protected readonly number = signal('');
  protected readonly disabled = signal(false);

  protected readonly options = computed(() => {
    const arabic = this.languageService.language() === 'ar';

    return COUNTRIES.map((country) => ({
      ...country,
      label: `${country.dial} ${arabic ? country.ar : country.en}`,
    }));
  });

  private onChange: (value: string | null) => void = () => undefined;
  private onTouched: () => void = () => undefined;

  writeValue(value: string | null): void {
    const raw = (value ?? '').trim();

    if (!raw) {
      this.number.set('');
      return;
    }

    if (raw.startsWith('+')) {
      // Longest dialling prefix wins, so +1868 (Trinidad) beats +1 (US/Canada).
      const match = [...COUNTRIES]
        .sort((a, b) => b.dial.length - a.dial.length)
        .find((country) => raw.startsWith(country.dial));

      if (match) {
        this.iso.set(match.iso);
        this.number.set(raw.slice(match.dial.length).trim());
        return;
      }
    }

    // A legacy local number: keep it as typed under the default country.
    this.number.set(raw);
  }

  registerOnChange(fn: (value: string | null) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabled.set(isDisabled);
  }

  protected onIsoChange(iso: string): void {
    this.iso.set(iso);
    this.emit();
  }

  protected onNumberChange(value: string): void {
    this.number.set(value.replace(/[^\d\s-]/g, ''));
    this.emit();
  }

  private emit(): void {
    this.onTouched();
    const digits = this.number().replace(/\D/g, '');

    if (!digits) {
      this.onChange(null);
      return;
    }

    const dial = COUNTRIES.find((country) => country.iso === this.iso())?.dial ?? '';
    this.onChange(`${dial}${digits.replace(/^0+/, '')}`);
  }
}
