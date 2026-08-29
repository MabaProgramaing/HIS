import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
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
    DialogModule,
    InputNumberModule,
    InputTextModule,
    MessageModule,
    TableModule,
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

        <p-table [value]="profiles()" dataKey="id" [rowHover]="true" [loading]="loading()" styleClass="pharmacy-table">
          <ng-template #header>
            <tr>
              <th>{{ 'compounding.nutrition.component' | translate }}</th>
              <th>{{ 'compounding.nutrition.unit' | translate }}</th>
              <th>{{ 'compounding.profiles.kcal' | translate }}</th>
              <th>{{ 'compounding.profiles.mosm' | translate }}</th>
              <th>{{ 'compounding.profiles.ml' | translate }}</th>
              <th>{{ 'compounding.profiles.reference' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
              <th>{{ 'common.actions' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-profile>
            <tr>
              <td>{{ profile.componentName }}</td>
              <td>{{ profile.unitName }}</td>
              <td>{{ profile.kilocaloriesPerUnit ?? '—' }}</td>
              <td>{{ profile.milliosmolesPerUnit ?? '—' }}</td>
              <td>{{ profile.millilitresPerUnit ?? '—' }}</td>
              <td>{{ profile.reference || '—' }}</td>
              <td>
                <p-tag
                  [severity]="profile.isActive ? 'success' : 'secondary'"
                  [value]="(profile.isActive ? 'common.active' : 'common.inactive') | translate"
                />
              </td>
              <td>
                @if (canConfigure()) {
                  <p-button [text]="true" [label]="'compounding.edit' | translate" (onClick)="open(profile)" />
                  <p-button
                    [text]="true"
                    [severity]="profile.isActive ? 'danger' : 'secondary'"
                    [label]="(profile.isActive ? 'common.deactivate' : 'common.activate') | translate"
                    (onClick)="setActive(profile)"
                  />
                }
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="8" class="profiles__empty">{{ 'compounding.profiles.empty' | translate }}</td>
            </tr>
          </ng-template>
        </p-table>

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
