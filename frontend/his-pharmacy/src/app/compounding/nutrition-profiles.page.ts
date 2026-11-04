import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { PharmacyLookupComponent } from '../shared/pharmacy-lookup.component';
import { PharmacyLookupItem } from '../shared/pharmacy-reference.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { NutritionComponentProfile } from './compounding.models';
import { CompoundingService } from './compounding.service';

/**
 * The governed configuration a TPN calculation is allowed to use (spec §36).
 *
 * These numbers decide what a nutrition bag is calculated to contain, so the page is gated by the
 * same permission that publishes a formula version rather than by day-to-day preparation rights. A
 * component with no profile is not guessed at: the order simply reports that it cannot be calculated.
 */
@Component({
  selector: 'his-pharmacy-nutrition-profiles-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    PharmacyNavComponent,
    PharmacyLookupComponent,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    DialogModule,
    InputNumberModule,
    InputTextModule,
    MessageModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="profiles">
        <header class="profiles__header">
          <div>
            <h1>{{ 'compounding.profiles.title' | translate }}</h1>
            <p class="profiles__subtitle">{{ 'compounding.profiles.subtitle' | translate }}</p>
          </div>
          @if (canConfigure()) {
            <p-button icon="pi pi-plus" [label]="'compounding.profiles.new' | translate" (onClick)="open(null)" />
          }
        </header>

        <gl-data-table [items]="profiles()" [columns]="columns()" [loading]="loading()" [lazy]="false" [rowKey]="'id'" [rowActions]="rowActions()">
          <ng-template glCell="status" let-profile>
            <p-tag
              [severity]="profile.isActive ? 'success' : 'secondary'"
              [value]="(profile.isActive ? 'common.active' : 'common.inactive') | translate"
            />
          </ng-template>
        </gl-data-table>

        <p-dialog
          [(visible)]="dialogVisible"
          [modal]="true"
          [style]="{ width: '38rem' }"
          [header]="'compounding.profiles.formTitle' | translate"
        >
          <div class="profiles__form">
            <his-pharmacy-lookup
              catalog="nutrition-component-type"
              [label]="'compounding.nutrition.component' | translate"
              [required]="true"
              [disabled]="editingId() !== null"
              [(selected)]="component"
            />
            <his-pharmacy-lookup
              catalog="dose-unit"
              [label]="'compounding.nutrition.unit' | translate"
              [required]="true"
              [disabled]="editingId() !== null"
              [(selected)]="unit"
            />

            <div class="profiles__grid">
              <label class="profiles__field" for="profile-kcal">
                {{ 'compounding.profiles.kcal' | translate }}
                <p-inputnumber inputId="profile-kcal" [(ngModel)]="kcal" [min]="0" [maxFractionDigits]="6" />
              </label>
              <label class="profiles__field" for="profile-mosm">
                {{ 'compounding.profiles.mosm' | translate }}
                <p-inputnumber inputId="profile-mosm" [(ngModel)]="mosm" [min]="0" [maxFractionDigits]="6" />
              </label>
              <label class="profiles__field" for="profile-ml">
                {{ 'compounding.profiles.ml' | translate }}
                <p-inputnumber inputId="profile-ml" [(ngModel)]="ml" [min]="0" [maxFractionDigits]="6" />
              </label>
            </div>

            <label class="profiles__field" for="profile-reference">
              {{ 'compounding.profiles.reference' | translate }}
              <input id="profile-reference" pInputText [(ngModel)]="reference" />
            </label>
            <p class="profiles__hint">{{ 'compounding.profiles.referenceHint' | translate }}</p>

            @if (errorMessage(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="profiles__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="dialogVisible.set(false)" />
              <p-button [disabled]="!canSave()" [label]="'common.save' | translate" (onClick)="save()" />
            </div>
          </div>
        </p-dialog>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './nutrition-profiles.page.scss',
})
export class NutritionProfilesPage {
  private readonly compoundingService = inject(CompoundingService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly profiles = signal<NutritionComponentProfile[]>([]);
  protected readonly loading = signal(false);

  protected readonly dialogVisible = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly editingId = signal<string | null>(null);
  protected readonly component = signal<PharmacyLookupItem | null>(null);
  protected readonly unit = signal<PharmacyLookupItem | null>(null);
  protected readonly kcal = signal<number | null>(null);
  protected readonly mosm = signal<number | null>(null);
  protected readonly ml = signal<number | null>(null);
  protected readonly reference = signal('');

  protected readonly canConfigure = computed(() => this.permissionService.hasPermission('pharmacy:compounding:publish'));

  protected readonly columns = computed<DataTableColumn<NutritionComponentProfile>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'component', header: this.translate.instant('compounding.nutrition.component'), alwaysVisible: true, cell: (row) => row.componentName },
      { key: 'unit', header: this.translate.instant('compounding.nutrition.unit'), cell: (row) => row.unitName },
      { key: 'kcal', header: this.translate.instant('compounding.profiles.kcal'), cell: (row) => row.kilocaloriesPerUnit?.toString() ?? '—' },
      { key: 'mosm', header: this.translate.instant('compounding.profiles.mosm'), cell: (row) => row.milliosmolesPerUnit?.toString() ?? '—' },
      { key: 'ml', header: this.translate.instant('compounding.profiles.ml'), cell: (row) => row.millilitresPerUnit?.toString() ?? '—' },
      { key: 'reference', header: this.translate.instant('compounding.profiles.reference'), cell: (row) => row.reference || '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<NutritionComponentProfile>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-pencil',
        label: this.translate.instant('compounding.edit'),
        visible: () => this.canConfigure(),
        onClick: (row) => this.open(row),
      },
      {
        icon: 'pi pi-power-off',
        label: this.translate.instant('common.deactivate'),
        severity: 'danger',
        visible: (row) => row.isActive && this.canConfigure(),
        onClick: (row) => this.setActive(row),
      },
      {
        icon: 'pi pi-check-circle',
        label: this.translate.instant('common.activate'),
        visible: (row) => !row.isActive && this.canConfigure(),
        onClick: (row) => this.setActive(row),
      },
    ];
  });

  constructor() {
    this.load();
  }

  protected open(profile: NutritionComponentProfile | null): void {
    this.errorMessage.set(null);
    this.editingId.set(profile?.id ?? null);
    this.component.set(
      profile ? { id: profile.nutritionComponentItemId, code: '', nameEn: profile.componentName, nameAr: null } : null,
    );
    this.unit.set(profile ? { id: profile.unitItemId, code: '', nameEn: profile.unitName, nameAr: null } : null);
    this.kcal.set(profile?.kilocaloriesPerUnit ?? null);
    this.mosm.set(profile?.milliosmolesPerUnit ?? null);
    this.ml.set(profile?.millilitresPerUnit ?? null);
    this.reference.set(profile?.reference ?? '');
    this.dialogVisible.set(true);
  }

  protected canSave(): boolean {
    // Mirrors the server rule: a profile that supplies no factor configures nothing.
    return (
      this.component() !== null &&
      this.unit() !== null &&
      (this.kcal() !== null || this.mosm() !== null || this.ml() !== null)
    );
  }

  protected save(): void {
    const component = this.component();
    const unit = this.unit();

    if (!component || !unit || !this.canSave()) {
      return;
    }

    this.compoundingService
      .saveNutritionProfile(
        {
          id: this.editingId(),
          nutritionComponentItemId: component.id,
          unitItemId: unit.id,
          kilocaloriesPerUnit: this.kcal(),
          milliosmolesPerUnit: this.mosm(),
          millilitresPerUnit: this.ml(),
          reference: this.reference().trim() || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('compounding.profiles.savedToast'));
          this.dialogVisible.set(false);
          this.load();
        },
        error: (error: { message?: string }) =>
          this.errorMessage.set(error?.message || this.translate.instant('compounding.saveError')),
      });
  }

  protected setActive(profile: NutritionComponentProfile): void {
    this.compoundingService.setNutritionProfileActive(profile.id, !profile.isActive).subscribe({
      next: () => this.load(),
      error: (error: { message?: string }) =>
        this.toastService.error(error?.message || this.translate.instant('compounding.saveError')),
    });
  }

  protected load(): void {
    this.loading.set(true);

    this.compoundingService.nutritionProfiles().subscribe({
      next: (rows) => {
        this.profiles.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('compounding.profiles.loadError'));
        this.loading.set(false);
      },
    });
  }
}
