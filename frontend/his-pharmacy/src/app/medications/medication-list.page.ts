import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Subject, debounceTime } from 'rxjs';
import {
  AppShellLayoutComponent,
  ConfirmDialogService,
  DataTableCellDirective,
  DataTableComponent,
  DataTableFiltersDirective,
  LocalizedNamePipe,
  PermissionService,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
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
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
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
        <gl-data-table
          [items]="medications()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'medications.title' | translate"
          [description]="'medications.subtitle' | translate"
          [searchable]="true"
          [search]="search()"
          (searchChange)="onSearchChange($event)"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="controlledOnly.set(false); showInactive.set(false); load()"
          [rowActions]="rowActions()"
        >
          @if (permissionService.hasPermission('pharmacy:medications:write')) {
            <p-button toolbar-actions icon="pi pi-plus" [label]="'medications.newButton' | translate" routerLink="/medications/new" />
          }
          <ng-template glFilters>
            <label class="medication-list__toggle" for="med-controlled-only">
              <p-checkbox inputId="med-controlled-only" [ngModel]="controlledOnly()" (ngModelChange)="toggleControlledOnly()" [binary]="true" />
              {{ 'medications.controlledOnly' | translate }}
            </label>

            <label class="medication-list__toggle" for="med-show-inactive">
              <p-checkbox inputId="med-show-inactive" [ngModel]="showInactive()" (ngModelChange)="toggleShowInactive()" [binary]="true" />
              {{ 'common.showInactive' | translate }}
            </label>
          </ng-template>
          <ng-template glCell="genericName" let-medication>
            {{ medication.genericNameEn | localizedName: medication.genericNameAr }}
          </ng-template>
          <ng-template glCell="safetyFlags" let-medication>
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
          </ng-template>
          <ng-template glCell="formularyStatus" let-medication>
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
          </ng-template>
        </gl-data-table>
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
  private readonly router = inject(Router);
  protected readonly permissionService = inject(PermissionService);

  protected readonly medications = signal<MedicationConceptLookup[]>([]);
  protected readonly search = signal('');
  protected readonly showInactive = signal(false);
  protected readonly controlledOnly = signal(false);
  protected readonly loading = signal(false);

  private readonly searchChanged = new Subject<string>();

  protected readonly activeFilterSummary = computed(() => {
    const summary: string[] = [];
    if (this.controlledOnly()) summary.push(this.translate.instant('medications.controlledOnly'));
    if (this.showInactive()) summary.push(this.translate.instant('common.showInactive'));
    return summary;
  });

  protected readonly columns = computed<DataTableColumn<MedicationConceptLookup>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'genericName', header: this.translate.instant('medications.genericName'), exportable: false },
      { key: 'strength', header: this.translate.instant('medications.strength'), cell: (row) => row.strengthDisplay || '—' },
      { key: 'doseForm', header: this.translate.instant('medications.doseForm'), cell: (row) => row.doseForm || '—' },
      { key: 'safetyFlags', header: this.translate.instant('medications.safetyFlags'), exportable: false },
      { key: 'formularyStatus', header: this.translate.instant('formulary.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<MedicationConceptLookup>[]>(() => {
    this.translate.currentLang();
    const actions: DataTableRowAction<MedicationConceptLookup>[] = [
      { icon: 'pi pi-eye', label: this.translate.instant('common.view'), onClick: (row) => this.router.navigate(['/medications', row.id]) },
    ];
    if (this.permissionService.hasPermission('pharmacy:medications:write')) {
      actions.push({ icon: 'pi pi-ban', label: this.translate.instant('common.deactivate'), severity: 'danger', onClick: (row) => this.deactivate(row) });
    }
    return actions;
  });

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

  protected load(): void {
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
