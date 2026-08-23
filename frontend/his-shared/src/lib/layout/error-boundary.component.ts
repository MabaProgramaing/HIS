import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ButtonComponent } from '../ui/button/button.component';
import { ErrorLoggerService } from '../logging/error-logger.service';

/**
 * Wraps <router-outlet> in each app's root component. On an uncaught render error
 * (GlobalErrorHandler flips ErrorLoggerService.hasFatalError), swaps the broken subtree for a
 * recoverable fallback instead of leaving a blank white screen.
 */
@Component({
  selector: 'gl-error-boundary',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonComponent],
  template: `
    @if (errorLogger.hasFatalError()) {
      <div class="gl-error-boundary">
        <h1>Something went wrong</h1>
        <p>This page hit an unexpected error. Reloading usually fixes it.</p>
        <gl-button (pressed)="reload()">Reload page</gl-button>
      </div>
    } @else {
      <ng-content />
    }
  `,
  styleUrl: './error-boundary.component.scss',
})
export class ErrorBoundaryComponent {
  protected readonly errorLogger = inject(ErrorLoggerService);

  protected reload(): void {
    window.location.reload();
  }
}
