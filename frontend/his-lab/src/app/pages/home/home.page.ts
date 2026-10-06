import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { MessageModule } from 'primeng/message';
import { AppShellLayoutComponent, ModuleNavComponent, ModuleNavItem } from '@greenland/his-shared';

@Component({
  selector: 'his-lab-home-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ModuleNavComponent, MessageModule, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <gl-module-nav [items]="navItems()" />
      </div>
      <h1>{{ 'home.title' | translate }}</h1>
      <p-message severity="info" icon="pi pi-info-circle">{{ 'home.notBuilt' | translate }}</p-message>
    </gl-app-shell-layout>
  `,
})
export class HomePage {
  private readonly translate = inject(TranslateService);

  protected readonly navItems = computed<ModuleNavItem[]>(() => {
    // Reading currentLang() re-runs this on a language switch.
    this.translate.currentLang();
    return [{ label: this.translate.instant('nav.home'), icon: 'pi-home', routerLink: '/', exact: true }];
  });
}
