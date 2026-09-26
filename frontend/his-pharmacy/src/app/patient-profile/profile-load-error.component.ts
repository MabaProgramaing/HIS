import { ChangeDetectionStrategy, Component, output } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';

/**
 * The profile could not be read (extracted by HIS-172).
 *
 * <p>
 * A component for four lines of markup, for one honest reason: the shared <code>empty-state</code> mixin
 * it uses expands to about forty declarations, and it was the single heaviest thing in the page's
 * stylesheet while being the only place in the whole app that uses it. Moving the state moves its weight.
 * </p>
 *
 * <p>
 * It offers <b>retry</b> rather than only reporting: a profile that failed to load is usually a request
 * that failed, and the useful next action is to ask again.
 * </p>
 */
@Component({
  selector: 'his-pharmacy-profile-load-error',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule, TranslatePipe],
  template: `
    <div class="pharmacy-empty">
      <span class="pharmacy-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
      <p class="pharmacy-empty__title">{{ 'profile.loadError' | translate }}</p>
      <p-button severity="secondary" [outlined]="true" [label]="'common.retry' | translate" (onClick)="retried.emit()" />
    </div>
  `,
  styleUrl: './profile-load-error.component.scss',
})
export class ProfileLoadErrorComponent {
  readonly retried = output<void>();
}
