import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ModuleNavComponent, ModuleNavItem } from '@greenland/his-shared';

@Component({
  selector: 'his-billing-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModuleNavComponent],
  template: `<gl-module-nav [items]="items" />`,
})
export class BillingNavComponent {
  protected readonly items: ModuleNavItem[] = [
    { label: 'Chart of Accounts', icon: 'pi-sitemap', routerLink: '/accounts' },
  ];
}
