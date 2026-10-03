import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { ModuleNavComponent, ModuleNavItem, SCAN_TERMINATORS, isScanTerminator } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { PharmacyScannerModeService } from '../handheld/scanner-mode.service';

interface PharmacyNavEntry {
  key: string;
  icon: string;
  routerLink: string;
  /** Translation key of the section heading this item opens; only the first item of a section carries it. */
  groupKey?: string;
}

/**
 * The Pharmacy sidebar. The sections and their order are documented on `staticItems` below.
 *
 * Labels resolve through TranslateService.instant() inside a computed, matching
 * InventoryNavComponent: ModuleNavItem takes a plain string, so the language switch has to be
 * observed here.
 */
@Component({
  selector: 'his-pharmacy-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModuleNavComponent, TranslatePipe],
  styleUrl: './pharmacy-nav.component.scss',
  template: `
    <!-- Above the nav, once per module (HIS-067, the HIS-038 toggle for pharmacy): whether this device
         is a handheld, and while it is, how its wedge ends a code (HIS-050). -->
    <button
      type="button"
      class="pharmacy-scanner-toggle"
      [class.pharmacy-scanner-toggle--on]="scannerMode.enabled()"
      [attr.aria-pressed]="scannerMode.enabled()"
      (click)="scannerMode.toggle()"
    >
      <i class="pi pi-barcode" aria-hidden="true"></i>
      <span>{{ 'handheld.modeToggle' | translate }}</span>
      <span class="pharmacy-scanner-toggle__state">{{ (scannerMode.enabled() ? 'handheld.modeOn' : 'handheld.modeOff') | translate }}</span>
    </button>
    @if (scannerMode.enabled()) {
      <label class="pharmacy-scanner-terminator">
        <span>{{ 'handheld.terminator.label' | translate }}</span>
        <select class="pharmacy-scanner-terminator__select" [value]="scannerMode.terminator()" (change)="onTerminatorChange($event)">
          @for (option of terminators; track option) {
            <option [value]="option" [selected]="option === scannerMode.terminator()">{{ 'handheld.terminator.' + option | translate }}</option>
          }
        </select>
      </label>
    }
    <gl-module-nav
      [items]="items()"
      [searchPlaceholder]="searchText().placeholder"
      [noResultsLabel]="searchText().noResults"
      [clearLabel]="searchText().clear"
    />
  `,
})
export class PharmacyNavComponent {
  private readonly translate = inject(TranslateService);
  protected readonly scannerMode = inject(PharmacyScannerModeService);
  protected readonly terminators = SCAN_TERMINATORS;

  /**
   * The sidebar, ordered by the errand someone came to run.
   *
   * It was three sections with 34 of the 56 entries under one heading called Overview, which is to
   * say it was a flat list of 34 with a label on top: a pharmacist looking for the controlled
   * custody chain scanned past cold chain, kits and waste reports to find it. Four task sections
   * now -- hand it over, keep it safe, keep it in stock, set it up -- and the three whole-module
   * views sit above them, outside any section, because they are where you look rather than what
   * you do.
   *
   * Nothing is filtered by permission here, unlike the inventory sidebar. That is pre-existing and
   * worth fixing, but it is a separate change: every one of these 56 routes would need its
   * permission naming, and guessing one wrong hides a page from someone who needs it.
   */
  private readonly staticItems: PharmacyNavEntry[] = [
    // Above the sections and never collapsed: the module's own landing page and the two views of
    // the whole of it.
    { key: 'nav.dashboard', icon: 'pi-home', routerLink: '/dashboard' },
    { key: 'nav.analytics', icon: 'pi-chart-bar', routerLink: '/analytics' },
    { key: 'nav.reportsHub', icon: 'pi-folder-open', routerLink: '/reports' },

    // Preparing a medication and handing it over, in the order it happens.
    { key: 'nav.queue', icon: 'pi-list-check', routerLink: '/queue', groupKey: 'navGroup.dispensing' },
    { key: 'nav.cycleFill', icon: 'pi-sync', routerLink: '/cycle-fill' },
    { key: 'nav.compounding', icon: 'pi-percentage', routerLink: '/compounding' },
    { key: 'nav.doses', icon: 'pi-inbox', routerLink: '/doses' },
    { key: 'nav.acceptance', icon: 'pi-check-square', routerLink: '/acceptance' },
    { key: 'nav.outpatient', icon: 'pi-id-card', routerLink: '/outpatient' },
    { key: 'nav.authorizations', icon: 'pi-verified', routerLink: '/authorizations' },
    { key: 'nav.pickup', icon: 'pi-ticket', routerLink: '/pickup' },
    { key: 'nav.discharge', icon: 'pi-sign-out', routerLink: '/discharge' },
    { key: 'nav.handheld', icon: 'pi-mobile', routerLink: '/handheld' },

    // What a pharmacist is accountable for: the patient's own list, the checks on it, and the
    // chains of custody that have to be producible on request.
    { key: 'nav.patientMedications', icon: 'pi-user', routerLink: '/patient-medications', groupKey: 'navGroup.clinical' },
    { key: 'nav.reconciliation', icon: 'pi-sync', routerLink: '/reconciliation' },
    { key: 'nav.interventions', icon: 'pi-comments', routerLink: '/interventions' },
    { key: 'nav.stewardship', icon: 'pi-shield', routerLink: '/stewardship' },
    { key: 'nav.alertFatigue', icon: 'pi-bell-slash', routerLink: '/cds/alert-fatigue' },
    { key: 'nav.recalls', icon: 'pi-undo', routerLink: '/recalls' },
    { key: 'nav.controlled', icon: 'pi-lock', routerLink: '/controlled' },
    { key: 'nav.custody', icon: 'pi-lock', routerLink: '/controlled/custody' },
    // The legally required period statement (HIS-116), beside the custody chain it reports on.
    { key: 'nav.controlledStatement', icon: 'pi-file-check', routerLink: '/controlled/statement' },
    // Ordinary waste, not the controlled chain above it (HIS-167): a controlled medication is
    // refused by these endpoints on purpose, and the two are reported to different people.
    { key: 'nav.destruction', icon: 'pi-trash', routerLink: '/destruction' },
    { key: 'nav.wasteReport', icon: 'pi-chart-bar', routerLink: '/destruction/waste-report' },

    // Having the medication at all: what is short, what is about to be, and where it is held.
    { key: 'nav.shortages', icon: 'pi-exclamation-triangle', routerLink: '/shortages', groupKey: 'navGroup.supply' },
    { key: 'nav.stockOut', icon: 'pi-ban', routerLink: '/worklists/stock-out' },
    { key: 'nav.lowStock', icon: 'pi-arrow-down', routerLink: '/worklists/low-stock' },
    { key: 'nav.nearExpiry', icon: 'pi-clock', routerLink: '/worklists/near-expiry' },
    { key: 'nav.replenishment', icon: 'pi-shopping-cart', routerLink: '/replenishment' },
    { key: 'nav.floorStock', icon: 'pi-th-large', routerLink: '/floor-stock' },
    // The lists behind the ward worklist (HIS-108). Named for what it holds, not 'replenishment':
    // HIS-076's replenishment page is the pharmacy restocking ITSELF, a different movement entirely.
    { key: 'nav.floorStockLists', icon: 'pi-list-check', routerLink: '/floor-stock/lists' },
    { key: 'nav.kits', icon: 'pi-briefcase', routerLink: '/kits' },
    { key: 'nav.coldChain', icon: 'pi-sun', routerLink: '/cold-chain' },
    // The room rather than the fridge (HIS-112): clean-room readings and the excursions they raise
    // over the batches compounded in them.
    { key: 'nav.cleanRoom', icon: 'pi-cloud', routerLink: '/clean-room' },

    // Set up once, consulted rarely: what we may dispense, and the rules the day above runs under.
    { key: 'nav.medications', icon: 'pi-book', routerLink: '/medications', groupKey: 'navGroup.catalogAndSetup' },
    { key: 'nav.products', icon: 'pi-box', routerLink: '/products' },
    { key: 'nav.formulary', icon: 'pi-verified', routerLink: '/formulary' },
    // The governance half (HIS-117): the committee that decides what the formulary above says.
    { key: 'nav.formularyCommittee', icon: 'pi-users', routerLink: '/formulary/committee' },
    { key: 'nav.alternatives', icon: 'pi-arrow-right-arrow-left', routerLink: '/alternatives' },
    { key: 'nav.substitutionRules', icon: 'pi-sliders-v', routerLink: '/settings/substitution' },
    { key: 'nav.formulas', icon: 'pi-file-edit', routerLink: '/formulas' },
    // Beside the master formulas because it is the same kind of thing (HIS-113): an approved,
    // versioned document a preparation is made against.
    { key: 'nav.protocols', icon: 'pi-sitemap', routerLink: '/protocols' },
    { key: 'nav.nutritionProfiles', icon: 'pi-calculator', routerLink: '/nutrition-profiles' },
    { key: 'nav.locations', icon: 'pi-building', routerLink: '/locations' },
    // One way in to everything below it (HIS-107); the individual pages keep their own entries so a
    // pharmacist who knows where they are going does not have to go via the hub.
    { key: 'nav.pharmacySettings', icon: 'pi-cog', routerLink: '/settings' },
    { key: 'nav.dispensingPolicies', icon: 'pi-sliders-h', routerLink: '/settings/dispensing' },
    { key: 'nav.receivingPolicies', icon: 'pi-inbox', routerLink: '/settings/receiving' },
    { key: 'nav.counterPolicies', icon: 'pi-comments', routerLink: '/settings/counter' },
    // The documents the counter hands over (HIS-119), beside the policy that says when it must.
    { key: 'nav.patientLeaflets', icon: 'pi-file', routerLink: '/pickup/leaflets' },
    { key: 'nav.labelTemplates', icon: 'pi-tag', routerLink: '/settings/label-templates' },
    { key: 'nav.highAlert', icon: 'pi-exclamation-triangle', routerLink: '/settings/high-alert' },
    { key: 'nav.decisionSupport', icon: 'pi-shield', routerLink: '/settings/decision-support' },
    { key: 'nav.parameterPolicies', icon: 'pi-calculator', routerLink: '/settings/parameter-policies' },
    { key: 'nav.routing', icon: 'pi-directions', routerLink: '/settings/routing' },
    { key: 'nav.credentials', icon: 'pi-id-card', routerLink: '/settings/credentials' },
    { key: 'nav.governance', icon: 'pi-shield', routerLink: '/settings/governance' },
  ];

  protected readonly items = computed<ModuleNavItem[]>(() => {
    // Read inside the computed so switching language re-resolves every label.
    this.translate.currentLang();

    return this.staticItems.map((entry) => ({
      label: this.translate.instant(entry.key),
      icon: entry.icon,
      routerLink: entry.routerLink,
      group: entry.groupKey ? this.translate.instant(entry.groupKey) : undefined,
    }));
  });

  protected onTerminatorChange(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    if (isScanTerminator(value)) {
      this.scannerMode.setTerminator(value);
    }
  }

  protected readonly searchText = computed(() => {
    this.translate.currentLang();

    return {
      placeholder: this.translate.instant('nav.searchPlaceholder'),
      noResults: this.translate.instant('nav.searchNoResults'),
      clear: this.translate.instant('common.clearFilters'),
    };
  });
}
