import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { FormularyService } from '../formulary/formulary.service';
import { MedicationService } from '../medications/medication.service';
import { LocationService } from '../locations/location.service';
import { QueueService } from '../queue/queue.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { ProductService } from '../products/product.service';

interface CatalogCounts {
  medications: number;
  controlled: number;
  products: number;
  formularyRestricted: number;
  locations: number;
  awaitingVerification: number;
}

/**
 * The module landing page: what the pharmacy has governed, and the one operational number that
 * decides whether anyone can work today -- orders with no verification for their current version.
 * Turnaround and workload KPIs (spec §46.1) wait for the analytics phase; a tile that cannot be
 * acted on is furniture.
 */
@Component({
  selector: 'his-pharmacy-dashboard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, RouterLink, PharmacyNavComponent, ButtonModule, MessageModule, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="pharmacy-dashboard">
        <header class="pharmacy-dashboard__header">
          <div>
            <h1>{{ 'dashboard.title' | translate }}</h1>
            <p class="pharmacy-dashboard__subtitle">{{ 'dashboard.subtitle' | translate }}</p>
          </div>
        </header>

        <div class="pharmacy-kpi-grid">
          <article class="pharmacy-kpi-card pharmacy-kpi-card--warning">
            <div class="pharmacy-kpi-card__label">
              <span class="pharmacy-kpi-card__icon"><i class="pi pi-list-check" aria-hidden="true"></i></span>
              {{ 'dashboard.awaitingVerification' | translate }}
            </div>
            <div class="pharmacy-kpi-card__value">{{ counts().awaitingVerification }}</div>
          </article>

          <article class="pharmacy-kpi-card">
            <div class="pharmacy-kpi-card__label">
              <span class="pharmacy-kpi-card__icon"><i class="pi pi-book" aria-hidden="true"></i></span>
              {{ 'dashboard.medications' | translate }}
            </div>
            <div class="pharmacy-kpi-card__value">{{ counts().medications }}</div>
          </article>

          <article class="pharmacy-kpi-card pharmacy-kpi-card--danger">
            <div class="pharmacy-kpi-card__label">
              <span class="pharmacy-kpi-card__icon"><i class="pi pi-lock" aria-hidden="true"></i></span>
              {{ 'dashboard.controlled' | translate }}
            </div>
            <div class="pharmacy-kpi-card__value">{{ counts().controlled }}</div>
          </article>

          <article class="pharmacy-kpi-card">
            <div class="pharmacy-kpi-card__label">
              <span class="pharmacy-kpi-card__icon"><i class="pi pi-box" aria-hidden="true"></i></span>
              {{ 'dashboard.products' | translate }}
            </div>
            <div class="pharmacy-kpi-card__value">{{ counts().products }}</div>
          </article>

          <article class="pharmacy-kpi-card pharmacy-kpi-card--warning">
            <div class="pharmacy-kpi-card__label">
              <span class="pharmacy-kpi-card__icon"><i class="pi pi-verified" aria-hidden="true"></i></span>
              {{ 'dashboard.restricted' | translate }}
            </div>
            <div class="pharmacy-kpi-card__value">{{ counts().formularyRestricted }}</div>
          </article>

          <article class="pharmacy-kpi-card">
            <div class="pharmacy-kpi-card__label">
              <span class="pharmacy-kpi-card__icon"><i class="pi pi-building" aria-hidden="true"></i></span>
              {{ 'dashboard.locations' | translate }}
            </div>
            <div class="pharmacy-kpi-card__value">{{ counts().locations }}</div>
          </article>
        </div>

        <p-message severity="info" [closable]="false">{{ 'dashboard.phaseNotice' | translate }}</p-message>

        <section class="pharmacy-dashboard__links">
          <h2>{{ 'dashboard.quickLinks' | translate }}</h2>
          <div class="pharmacy-dashboard__link-row">
            <p-button [text]="true" icon="pi pi-list-check" [label]="'nav.queue' | translate" routerLink="/queue" />
            <p-button [text]="true" icon="pi pi-book" [label]="'nav.medications' | translate" routerLink="/medications" />
            <p-button [text]="true" icon="pi pi-box" [label]="'nav.products' | translate" routerLink="/products" />
            <p-button [text]="true" icon="pi pi-verified" [label]="'nav.formulary' | translate" routerLink="/formulary" />
            <p-button [text]="true" icon="pi pi-building" [label]="'nav.locations' | translate" routerLink="/locations" />
          </div>
        </section>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './pharmacy-dashboard.page.scss',
})
export class PharmacyDashboardPage {
  private readonly medicationService = inject(MedicationService);
  private readonly productService = inject(ProductService);
  private readonly formularyService = inject(FormularyService);
  private readonly locationService = inject(LocationService);
  private readonly queueService = inject(QueueService);

  protected readonly counts = signal<CatalogCounts>({
    medications: 0,
    controlled: 0,
    products: 0,
    formularyRestricted: 0,
    locations: 0,
    awaitingVerification: 0,
  });

  constructor() {
    // Counted from the existing list endpoints rather than a bespoke stats call: the catalog is
    // small enough that a capped read is cheaper than another endpoint to keep in step.
    forkJoin({
      medications: this.medicationService.search(null, { limit: 100 }),
      controlled: this.medicationService.search(null, { isControlled: true, limit: 100 }),
      products: this.productService.list({ isActive: true, limit: 200 }),
      restricted: this.formularyService.list({ status: 'Restricted' }),
      locations: this.locationService.list({ isActive: true }),
      awaitingVerification: this.queueService.queue({ awaitingVerificationOnly: true, limit: 500 }),
    }).subscribe({
      next: (result) =>
        this.counts.set({
          medications: result.medications.length,
          controlled: result.controlled.length,
          products: result.products.length,
          formularyRestricted: result.restricted.length,
          locations: result.locations.length,
          awaitingVerification: result.awaitingVerification.length,
        }),
      error: () => undefined,
    });
  }
}
