import { ChangeDetectionStrategy, Component } from '@angular/core';
import { HospitalMapComponent } from '@greenland/his-shared';
import { InventoryPageComponent } from '../shared/inventory-page.component';

/**
 * The shared 3D hospital map inside the Inventory frame: the same building, floors and rooms the EMR
 * shows, so stores and departments can be found where they physically are. Inventory-specific
 * overlays (stock locations, department stores) are for the inventory team to add on top of it.
 */
@Component({
  selector: 'his-inventory-hospital-map-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InventoryPageComponent, HospitalMapComponent],
  template: `
    <his-inventory-page bare>
      <gl-hospital-map />
    </his-inventory-page>
  `,
})
export class HospitalMapPage {}
