import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { UpperCasePipe } from '@angular/common';
import { ButtonModule } from 'primeng/button';
import { TooltipModule } from 'primeng/tooltip';
import { AuthService } from '../auth/auth.service';
import { ApiConfigService } from '../config/api-config.service';
import { ToastContainerComponent } from '../ui/toast/toast-container.component';
import { ConfirmDialogComponent } from '../ui/confirm-dialog/confirm-dialog.component';
import { DirectionService } from '../services/direction/direction.service';

@Component({
  selector: 'gl-app-shell-layout',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [UpperCasePipe, ButtonModule, TooltipModule, ToastContainerComponent, ConfirmDialogComponent],
  template: `
    <div class="gl-shell">
      <header class="gl-shell__header">
        <a class="gl-shell__switcher" [href]="apiConfig.shellUrl" title="Back to app launcher">
          <i class="pi pi-home" aria-hidden="true"></i>
          GreenLand HIS
        </a>
        <span class="gl-shell__module">{{ apiConfig.moduleCode | uppercase }}</span>
        <div class="gl-shell__user">
          <p-button
            [label]="directionService.direction() === 'rtl' ? 'EN' : 'AR'"
            icon="pi pi-language"
            severity="secondary"
            [text]="true"
            size="small"
            [attr.aria-label]="'Switch language direction'"
            [pTooltip]="directionService.direction() === 'rtl' ? 'Switch to left-to-right' : 'Switch to right-to-left'"
            (onClick)="directionService.toggle()"
          />
          @if (authService.currentUser(); as user) {
            <span>{{ user.username }}</span>
            <p-button
              label="Log out"
              icon="pi pi-sign-out"
              severity="secondary"
              [outlined]="true"
              size="small"
              (onClick)="logout()"
            />
          }
        </div>
      </header>

      <div class="gl-shell__body">
        <nav class="gl-shell__sidebar">
          <ng-content select="[gl-sidebar-nav]" />
        </nav>

        <main class="gl-shell__main">
          <ng-content />
        </main>
      </div>
    </div>

    <gl-toast-container />
    <gl-confirm-dialog />
  `,
  styleUrl: './app-shell-layout.component.scss',
})
export class AppShellLayoutComponent {
  protected readonly authService = inject(AuthService);
  protected readonly apiConfig = inject(ApiConfigService);
  protected readonly directionService = inject(DirectionService);

  protected logout(): void {
    this.authService.logout().subscribe(() => this.authService.redirectToLogin());
  }
}
