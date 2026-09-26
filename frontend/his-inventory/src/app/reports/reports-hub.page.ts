import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ReportsHubComponent } from '@greenland/his-shared';
import { TranslatePipe } from '@ngx-translate/core';
import { InventoryPageComponent } from '../shared/inventory-page.component';

/** The reports hub (HIS-069): every inventory report the caller may open, with saved filters, CSV and print. */
@Component({
  selector: 'his-inventory-reports-hub-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InventoryPageComponent, ReportsHubComponent, TranslatePipe],
  template: `
    <his-inventory-page [title]="'reports.title' | translate" [subtitle]="'reports.subtitle' | translate">
      <gl-reports-hub module="inventory" />
    </his-inventory-page>
  `,
})
export class ReportsHubPage {}
