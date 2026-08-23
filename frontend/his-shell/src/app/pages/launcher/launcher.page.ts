import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { UpperCasePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { AuthService, ButtonComponent } from '@greenland/his-shared';
import { environment } from '../../../environments/environment';

const MODULE_LABELS: Record<string, string> = {
  emr: 'Electronic Medical Records',
  billing: 'Billing',
  pharmacy: 'Pharmacy',
  lab: 'Laboratory',
  inventory: 'Inventory',
  hr: 'Human Resources',
};

@Component({
  selector: 'his-shell-launcher-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [UpperCasePipe, RouterLink, ButtonComponent],
  templateUrl: './launcher.page.html',
  styleUrl: './launcher.page.scss',
})
export class LauncherPage {
  protected readonly authService = inject(AuthService);

  protected readonly tiles = computed(() => {
    const user = this.authService.currentUser();

    return (user?.moduleAccess ?? [])
      .filter((code) => code !== 'shell' && code in environment.moduleUrls)
      .map((code) => ({
        code,
        label: MODULE_LABELS[code] ?? code,
        url: environment.moduleUrls[code],
      }));
  });

  protected readonly showAdminLink = computed(() =>
    (this.authService.currentUser()?.permissions ?? []).some((code) => code.startsWith('admin:')),
  );

  protected logout(): void {
    this.authService.logout().subscribe(() => this.authService.redirectToLogin());
  }
}
