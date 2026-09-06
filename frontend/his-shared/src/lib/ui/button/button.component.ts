import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { ButtonModule } from 'primeng/button';

export type ButtonVariant = 'primary' | 'secondary' | 'danger' | 'ghost';

const VARIANT_SEVERITY: Record<ButtonVariant, 'primary' | 'secondary' | 'danger' | 'contrast'> = {
  primary: 'primary',
  secondary: 'secondary',
  danger: 'danger',
  ghost: 'secondary',
};

/** Thin wrapper over PrimeNG's p-button -- keeps the gl-button selector/API every page already uses, so nothing calling it had to change. */
@Component({
  selector: 'gl-button',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule],
  template: `
    <p-button
      type="button"
      [severity]="severity()"
      [text]="variant() === 'ghost'"
      [disabled]="disabled() || loading()"
      [loading]="loading()"
      [icon]="icon()"
      [iconPos]="iconPos()"
      (onClick)="pressed.emit()"
    >
      <ng-content />
    </p-button>
  `,
})
export class ButtonComponent {
  readonly variant = input<ButtonVariant>('primary');
  readonly disabled = input(false);
  readonly loading = input(false);
  readonly icon = input<string | undefined>(undefined);
  readonly iconPos = input<'left' | 'right' | 'top' | 'bottom'>('left');
  readonly pressed = output<void>();

  protected readonly severity = computed(() => VARIANT_SEVERITY[this.variant()]);
}
