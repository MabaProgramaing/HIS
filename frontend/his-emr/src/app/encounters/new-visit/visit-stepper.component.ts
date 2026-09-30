import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';

export interface VisitStep {
  index: number;
  labelKey: string;
}

/** The wizard's progress row: steps before `current` are done, `current` is active. */
@Component({
  selector: 'his-emr-visit-stepper',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  template: `
    <ol class="stepper">
      @for (step of steps(); track step.index) {
        <li
          class="stepper__step"
          [class.stepper__step--done]="step.index < current()"
          [class.stepper__step--active]="step.index === current()"
          [attr.aria-current]="step.index === current() ? 'step' : null"
        >
          <span class="stepper__step-number">
            @if (step.index < current()) {
              <i class="pi pi-check" aria-hidden="true"></i>
            } @else {
              {{ step.index }}
            }
          </span>
          <span class="stepper__step-label">{{ step.labelKey | translate }}</span>
        </li>
      }
    </ol>
  `,
  styleUrl: './visit-stepper.component.scss',
})
export class VisitStepperComponent {
  readonly steps = input.required<readonly VisitStep[]>();
  readonly current = input.required<number>();
}
