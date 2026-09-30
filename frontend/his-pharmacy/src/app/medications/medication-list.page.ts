import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Subject, debounceTime } from 'rxjs';
import {
  AppShellLayoutComponent,
  ConfirmDialogService,
  LocalizedNamePipe,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { MedicationConceptLookup } from './medication.models';
import { MedicationService } from './medication.service';

/**
 * The medication concept master (spec §5.1). The list leads with the safety classifications --
 * controlled, high-alert, hazardous, LASA -- because those are what change how a row may be handled,
 * and the spec asks for non-colour-only indicators (§52.4), so each is a labelled tag rather than a
 * tinted row.
 */
@Component({
  selector: 'his-pharmacy-medication-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    RouterLink,
    PharmacyNavComponent,
    ButtonModule,
    CheckboxModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    TableModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="medication-list">
        <header class="medication-list__header">
          <div>
            <h1>{{ 'medications.title' | translate }}</h1>
            <p class="medication-list__subtitle">{{ 'medications.subtitle' | translate }}</p>
          </div>
          @if (permissionService.hasPermission('pharmacy:medications:write')) {
            <p-button icon="pi pi-plus" [label]="'medications.newButton' | translate" routerLink="/medications/new" />
          }
        </header>

        <div class="medication-list__filters">
          <p-iconfield class="medication-list__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'medications.searchPlaceholder' | translate"
              [ngModel]="search()"
              (ngModelChange)="onSearchChange($event)"
            />
          </p-iconfield>

          <label class="medication-list__toggle" for="med-controlled-only">
            <p-checkbox inputId="med-controlled-only" [ngModel]="controlledOnly()" (ngModelChange)="toggleControlledOnly()" [binary]="true" />
            {{ 'medications.controlledOnly' | translate }}
          </label>

          <label class="medication-list__toggle" for="med-show-inactive">
            <p-checkbox inputId="med-show-inactive" [ngModel]="showInactive()" (ngModelChange)="toggleShowInactive()" [binary]="true" />
            {{ 'common.showInactive' | translate }}
          </label>
        </div>

        <p-table [value]="medications()" dataKey="id" [rowHover]="true" [loading]="loading()" styleClass="pharmacy-table">
          <ng-template #header>
            <tr>
              <th>{{ 'common.code' | translate }}</th>
              <th>{{ 'medications.genericName' | translate }}</th>
              <th>{{ 'medications.strength' | translate }}</th>
              <th>{{ 'medications.doseForm' | translate }}</th>
              <th>{{ 'medications.safetyFlags' | translate }}</th>
              <th>{{ 'formulary.status' | translate }}</th>
              <th>{{ 'common.actions' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-medication>
            <tr>
              <td>{{ medication.code }}</td>
              <td>{{ medication.genericNameEn | localizedName: medication.genericNameAr }}</td>
              <td>{{ medication.strengthDisplay || '—' }}</td>
              <td>{{ medication.doseForm || '—' }}</td>
              <td>
                <div class="medication-list__flags">
                  @if (medication.isControlled) {
                    <p-tag severity="danger" [value]="'medications.flags.controlled' | translate" />
                  }
                  @if (medication.isHighAlert) {
                    <p-tag severity="warn" [value]="'medications.flags.highAlert' | translate" />
                  }
                  @if (medication.isHazardous) {
                    <p-tag severity="warn" [value]="'medications.flags.hazardous' | translate" />
                  }
                  @if (medication.lasaGroupItemId) {
                    <p-tag severity="info" [value]="'medications.flags.lasa' | translate" />
                  }
                  @if (!medication.isControlled && !medication.isHighAlert && !medication.isHazardous && !medication.lasaGroupItemId) {
                    <span class="medication-list__muted">—</span>
                  }
                </div>
              </td>
              <td>
                @if (medication.formularyStatus) {
                  <p-tag
                    [severity]="formularySeverity(medication.formularyStatus)"
                    [value]="'formulary.statuses.' + medication.formularyStatus | translate"
                  />
                  @if (medication.requiresFormularyApproval) {
                    <p-tag severity="warn" [value]="'formulary.approvalRequiredShort' | translate" />
                  }
                } @else {
                  <span class="medication-list__muted">{{ 'formulary.noDecision' | translate }}</span>
                }
              </td>
              <td>
                <p-button icon="pi pi-eye" [text]="true" [ariaLabel]="'common.view' | translate" [routerLink]="['/medications', medication.id]" />
                @if (permissionService.hasPermission('pharmacy:medications:write')) {
                  <p-button
                    [text]="true"
                    [label]="'common.deactivate' | translate"
                    (onClick)="deactivate(medication)"
                  />
                }
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="7" class="medication-list__empty">{{ 'medications.empty' | translate }}</td>
            </tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './medication-list.page.scss',
})
export class MedicationListPage {
  private readonly medicationService = inject(MedicationService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  protected readonly permissionService = inject(PermissionService);

  protected readonly medications = signal<MedicationConceptLookup[]>([]);
  protected readonly search = signal('');
  protected readonly showInactive = signal(false);
  protected readonly controlledOnly = signal(false);
  protected readonly loading = signal(false);

  private readonly searchChanged = new Subject<string>();

  constructor() {
    this.load();
    this.searchChanged.pipe(debounceTime(300)).subscribe((term) => {
      this.search.set(term);
      this.load();
    });
  }

  protected onSearchChange(value: string): void {
    this.searchChanged.next(value);
  }

  protected toggleShowInactive(): void {
    this.showInactive.set(!this.showInactive());
    this.load();
  }

  protected toggleControlledOnly(): void {
    this.controlledOnly.set(!this.controlledOnly());
    this.load();
  }

  protected formularySeverity(status: string): 'success' | 'warn' | 'danger' | 'secondary' {
    switch (status) {
      case 'Formulary':
        return 'success';
      case 'Restricted':
      case 'TemporarilyUnavailable':
        return 'warn';
      case 'NonFormulary':
        return 'danger';
      default:
        return 'secondary';
    }
  }

  protected async deactivate(medication: MedicationConceptLookup): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('medications.deactivateConfirmTitle'),
      message: `${this.translate.instant('medications.deactivateConfirmMessage')} "${medication.genericNameEn}"?`,
      confirmLabel: this.translate.instant('common.deactivate'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.medicationService.setActive(medication.id, false).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('medications.deactivatedToast'));
        this.load();
      },
      // The backend refuses while active products still point at the concept, and that reason is
      // the useful part of the message -- surface it rather than a generic failure.
      error: (error: { message?: string }) =>
        this.toastService.error(error?.message || this.translate.instant('medications.deactivateError')),
    });
  }

  private load(): void {
    this.loading.set(true);
    this.medicationService
      .search(this.search() || null, {
        includeInactive: this.showInactive(),
        isControlled: this.controlledOnly() ? true : undefined,
        limit: 100,
      })
      .subscribe({
        next: (rows) => {
          this.medications.set(rows);
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('medications.loadError'));
          this.loading.set(false);
        },
      });
  }
}
