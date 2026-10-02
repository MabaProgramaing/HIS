import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { LocalizedNamePipe } from '@greenland/his-shared';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { ItemMovementAnalysis } from '../ledger/ledger.models';
import { ItemMovementAnalysisComponent } from './item-movement-analysis.component';

/**
 * The analysis for one item on its own route. The figures live in
 * `his-inventory-item-movement-analysis`, which the item workspace History tab shows too; this page
 * is the chrome around it for the links that still point here.
 */
@Component({
  selector: 'his-inventory-item-movement-analysis-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    InventoryPageComponent,
    ItemMovementAnalysisComponent,
    ButtonModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page bare>
      <div class="item-movement-analysis">
        <p-button
          severity="secondary"
          [text]="true"
          icon="pi pi-arrow-left"
          [label]="'items.form.backToItems' | translate"
          routerLink="/items"
        />

        @if (itemId(); as itemId) {
          @if (analysis(); as analysis) {
            <header class="item-movement-analysis__header">
              <div>
                <h1>{{ analysis.itemCode }} — {{ analysis.itemName | localizedName: analysis.itemArabicName }}</h1>
              </div>
              <a class="item-movement-analysis__link" [routerLink]="['/items', itemId]">
                {{ 'itemMovementAnalysis.openWorkspace' | translate }}
              </a>
            </header>
          }

          <his-inventory-item-movement-analysis [itemId]="itemId" (loaded)="analysis.set($event)" />
        }
      </div>
    </his-inventory-page>
  `,
  styleUrl: './item-movement-analysis.page.scss',
})
export class ItemMovementAnalysisPage {
  private readonly route = inject(ActivatedRoute);

  protected readonly itemId = signal(this.route.snapshot.paramMap.get('itemId'));
  protected readonly analysis = signal<ItemMovementAnalysis | null>(null);
}
