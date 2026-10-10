import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import {
  ModuleNavComponent,
  ModuleNavItem,
  PageTab,
  PermissionService,
  SCAN_TERMINATORS,
  isScanTerminator,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { PharmacyScannerModeService } from '../handheld/scanner-mode.service';
import { PHARMACY_NAV_ROWS, PharmacyNavEntry, PharmacyNavRow, isFamily } from './pharmacy-nav.data';

/**
 * The Pharmacy sidebar. The rows and the families they group live in `pharmacy-nav.data.ts`.
 *
 * This now filters by permission, which it never did: the sidebar showed all 56 of its links to
 * everyone, and the comment explaining why said the fix needed every route's permission named and
 * that guessing one wrong would hide a page from someone who needs it. The codes were therefore
 * derived from the server rather than guessed -- see the doc comment on `PharmacyNavEntry` -- and
 * the routes carry the same codes, so the nav hides what the route would refuse rather than the
 * two disagreeing.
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
  private readonly permissionService = inject(PermissionService);
  protected readonly scannerMode = inject(PharmacyScannerModeService);
  protected readonly terminators = SCAN_TERMINATORS;

  protected readonly items = computed<ModuleNavItem[]>(() => {
    // Read inside the computed so switching language re-resolves every label.
    this.translate.currentLang();

    return PHARMACY_NAV_ROWS.map((row) => this.toItem(row)).filter(
      (item): item is ModuleNavItem => item !== undefined,
    );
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

  private toItem(row: PharmacyNavRow): ModuleNavItem | undefined {
    if (!isFamily(row)) {
      return this.granted(row) ? this.toTab(row) : undefined;
    }

    // A family drops the pages this caller may not open, and the row itself once none are left.
    const visible = row.tabs.filter((tab) => this.granted(tab));

    if (visible.length === 0) {
      return undefined;
    }

    return {
      label: this.translate.instant(row.key),
      icon: row.icon,
      // The first tab that survived filtering, so the row can never open a page the route refuses.
      routerLink: visible[0].routerLink,
      tabs: visible.map((tab) => this.toTab(tab)),
    };
  }

  private granted(entry: PharmacyNavEntry): boolean {
    return entry.permission === null || this.permissionService.hasPermission(entry.permission);
  }

  private toTab(entry: PharmacyNavEntry): PageTab {
    return {
      label: this.translate.instant(entry.key),
      icon: entry.icon,
      routerLink: entry.routerLink,
    };
  }
}
