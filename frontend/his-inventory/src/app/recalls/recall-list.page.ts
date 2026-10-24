import { ActivatedRoute, Router } from '@angular/router';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {ConfirmDialogService, LocalizedNamePipe, PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { ListExportRequest } from '../shared/list-export.service';
import { ClickableRowDirective } from '../shared/clickable-row.directive';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import {
  ProductRecall,
  ProductRecallStatus,
  RECALL_CLASSIFICATIONS,
  RECALL_SOURCES,
  RECALL_STATUSES,
  RecallClassification,
  RecallImpact,
  RecallSource,
  RecallSummary,
} from './recall.models';
import { RecallService } from './recall.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const STATUS_SEVERITY: Record<ProductRecallStatus, TagSeverity> = {
  Draft: 'secondary',
  Active: 'danger',
  Closed: 'success',
  Cancelled: 'secondary',
};

const CLASSIFICATION_SEVERITY: Record<RecallClassification, TagSeverity> = {
  ClassI: 'danger',
  ClassII: 'warn',
  ClassIII: 'info',
};

@Component({
  selector: 'his-inventory-recall-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ClickableRowDirective,
    FormsModule,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryFormDialogComponent,
    InventoryListPageComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TagModule,
    TextareaModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page [title]="'nav.recalls' | translate"
      [subtitle]="'recalls.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:recalls:write')) {
            <p-button
          actions [label]="'recalls.create' | translate" (onClick)="openCreate()" />
          }

        <div class="inventory-kpi-grid">
          <div class="inventory-kpi-card inventory-kpi-card--danger">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-megaphone" aria-hidden="true"></i></span>
              {{ 'recalls.kpiActive' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ summary()?.openRecalls ?? '—' }}</span>
          </div>

          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-list" aria-hidden="true"></i></span>
              {{ 'recalls.kpiTotal' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ summary()?.totalRecalls ?? '—' }}</span>
          </div>

          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-ban" aria-hidden="true"></i></span>
              {{ 'recalls.kpiBlocked' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ summary()?.quantityBlocked ?? '—' }}</span>
          </div>

          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-box" aria-hidden="true"></i></span>
              {{ 'recalls.kpiLots' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ summary()?.batchesAffected ?? '—' }}</span>
          </div>
        </div>

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="recalls().length"
        [totalCount]="totalCount()"
        [hasMore]="hasMore()"
        [error]="loadError()"
        [filterSummary]="filterSummary()"
        [exportRequest]="exportRequest()"
        (loadMore)="loadMore()"
        (retry)="reload()"
        (clearFilters)="clearFilters()"
      >
        <ng-container filters>
            <p-iconfield class="recall-list__search">
              <p-inputicon styleClass="pi pi-search" />
              <input
                pInputText
                [placeholder]="'recalls.searchPlaceholder' | translate"
                [ngModel]="search()"
                (ngModelChange)="onSearchChange($event)"
              />
            </p-iconfield>

            <p-select
              [ngModel]="statusFilter()"
              (ngModelChange)="onStatusFilterChange($event)"
              [options]="statusOptions()"
              optionLabel="label"
              optionValue="value"
              [showClear]="true"
              [placeholder]="'recalls.allStatuses' | translate"
            />

            <p-select
              [ngModel]="classificationFilter()"
              (ngModelChange)="onClassificationFilterChange($event)"
              [options]="classificationOptions()"
              optionLabel="label"
              optionValue="value"
              [showClear]="true"
              [placeholder]="'recalls.allClassifications' | translate"
            />
        </ng-container>

          <p-table [value]="recalls()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
                <th>{{ 'common.item' | translate }}</th>
                <th>{{ 'recalls.classification' | translate }}</th>
                <th>{{ 'recalls.blocked' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr (click)="openDetail(row)" hisInventoryClickableRow (rowActivate)="openDetail(row)" class="recall-list__row">
                <td>
                  {{ row.number }}
                  @if (row.externalReference) {
                    <span class="recall-list__external">{{ row.externalReference }}</span>
                  }
                </td>
                <td>{{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}</td>
                <td>
                  <p-tag
                    [severity]="classificationSeverity(row.classification)"
                    [value]="'recalls.classificationValue.' + row.classification | translate"
                  />
                </td>
                <td>{{ row.totalQuantityBlocked | number: '1.0-4' }}</td>
                <td>
                  <p-tag [severity]="statusSeverity(row.status)" [value]="'recalls.statusValue.' + row.status | translate" />
                </td>
                <td class="recall-list__row-actions" (click)="$event.stopPropagation()">
                  <p-button [text]="true" [label]="'recalls.impact' | translate" (onClick)="openImpact(row)" />

                  @if (row.status === 'Draft' && permissionService.hasPermission('inventory:recalls:activate')) {
                    <p-button
                      severity="danger"
                      [text]="true"
                      [label]="'recalls.activate' | translate"
                      (onClick)="activate(row)"
                    />
                  }

                  @if (row.status === 'Active' && permissionService.hasPermission('inventory:recalls:activate')) {
                    <p-button [text]="true" [label]="'recalls.close' | translate" (onClick)="close(row)" />
                    <p-button
                      severity="secondary"
                      [text]="true"
                      [label]="'recalls.withdraw' | translate"
                      (onClick)="cancel(row)"
                    />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="6">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-megaphone" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'recalls.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'recalls.emptySubtitle' | translate }}</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
      </his-inventory-list-page>

      </his-inventory-page>

      <his-inventory-form-dialog
        [visible]="creating()"
        (visibleChange)="onCreateDialogVisibleChange($event)"
        [header]="'recalls.createDialogTitle' | translate"
        [saving]="submitting()"
        [submitDisabled]="createForm.invalid"
        [submitLabel]="'recalls.create' | translate"
        (submitted)="submitCreate()"
        (cancelled)="closeCreateDialog()"
      >
        <div [formGroup]="createForm" class="recall-list__form">
          <label class="inventory-field" for="recall-item">
            {{ 'common.item' | translate }}
            <p-select
              inputId="recall-item"
              formControlName="itemId"
              [placeholder]="'common.itemPlaceholder' | translate"
              [options]="itemOptions()"
              optionLabel="label"
              optionValue="value"
              [filter]="true"
              filterBy="label"
            />
          </label>

          <label class="inventory-field" for="recall-source">
            {{ 'recalls.source' | translate }}
            <p-select
              inputId="recall-source"
              formControlName="source"
              [options]="sourceOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="recall-classification">
            {{ 'recalls.classification' | translate }}
            <p-select
              inputId="recall-classification"
              formControlName="classification"
              [options]="classificationOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="recall-external">
            {{ 'recalls.externalReference' | translate }}
            <input id="recall-external" pInputText formControlName="externalReference" />
          </label>

          <label class="inventory-field" for="recall-reason">
            {{ 'requisitions58.reason' | translate }}
            <input id="recall-reason" pInputText formControlName="reason" [placeholder]="'common.reasonPlaceholder' | translate" />
          </label>

          <label class="inventory-field" for="recall-notice">
            {{ 'recalls.noticeText' | translate }}
            <textarea id="recall-notice" pTextarea rows="3" formControlName="noticeText"></textarea>
          </label>

          <p-message severity="info" [closable]="false">
            {{ 'recalls.createHint' | translate }}
          </p-message>
        </div>
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [visible]="impact() !== null"
        (visibleChange)="onImpactDialogVisibleChange($event)"
        size="wide"
        [readonly]="true"
        [header]="'recalls.impactDialogTitle' | translate"
      >
        @if (impact(); as report) {
          <div class="recall-list__impact">
            <p-message severity="warn" [closable]="false">
              {{ 'recalls.impactHint' | translate }}
            </p-message>

            <h3>{{ 'recalls.blockedLots' | translate }}</h3>
            <p-table [value]="report.blockedLots" dataKey="id" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'recalls.lotNumber' | translate }}</th>
                  <th>{{ 'recalls.blocked' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-lot>
                <tr>
                  <td class="inventory-identifier">{{ lot.lotNumber ?? '—' }}</td>
                  <td>{{ lot.quantityBlocked | number: '1.0-4' }}</td>
                </tr>
              </ng-template>
            </p-table>

            <h3>
              {{ 'recalls.affectedPatients' | translate }}
              <span class="recall-list__count">{{ report.affectedPatients.length }}</span>
            </h3>

            @if (report.affectedPatients.length === 0) {
              <p class="recall-list__none">{{ 'recalls.noAffectedPatients' | translate }}</p>
            } @else {
              <p-table [value]="report.affectedPatients" styleClass="inventory-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'recalls.patientId' | translate }}</th>
                    <th>{{ 'recalls.lotNumber' | translate }}</th>
                    <th>{{ 'common.quantity' | translate }}</th>
                    <th>{{ 'recalls.consumedAt' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-patient>
                  <tr>
                    <td>{{ patient.patientId }}</td>
                    <td class="inventory-identifier">{{ patient.lotNumber ?? '—' }}</td>
                    <td>{{ patient.quantity | number: '1.0-4' }}</td>
                    <td>{{ patient.consumedAt | date: 'short' }}</td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </div>
        }
      </his-inventory-form-dialog>
      `,
  styleUrl: './recall-list.page.scss',
})
export class RecallListPage {
  private readonly recallService = inject(RecallService);
  private readonly itemService = inject(ItemService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly recalls = signal<ProductRecall[]>([]);
  protected readonly items = signal<Item[]>([]);

  protected readonly search = signal('');
  protected readonly statusFilter = signal<ProductRecallStatus | null>(null);
  protected readonly classificationFilter = signal<RecallClassification | null>(null);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);

  /** How many rows match the filters in total, now that the API reports it. */
  protected readonly totalCount = signal<number | undefined>(undefined);

  /**
   * A failed load in place of the table, with a retry. As a toast it vanished and left an
   * empty table behind, which reads exactly like "there is nothing here".
   */
  protected readonly loadError = signal<string | null>(null);

  /** What is narrowing the list, so a short list is explicable without re-reading each control. */
  protected readonly filterSummary = computed(() => {
    const chips: string[] = [];

    if (this.search()) {
      chips.push(`${this.translate.instant('common.search')}: ${this.search()}`);
    }

    const status = this.statusFilter();
    if (status) {
      chips.push(`${this.translate.instant('common.status')}: ${this.translate.instant('recalls.statusValue.' + status)}`);
    }

    const classification = this.classificationFilter();
    if (classification) {
      chips.push(`${this.translate.instant('recalls.classification')}: ${this.translate.instant('recalls.classificationValue.' + classification)}`);
    }

    return chips;
  });

  protected readonly submitting = signal(false);
  protected readonly creating = signal(false);
  protected readonly impact = signal<RecallImpact | null>(null);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    itemId: ['', [Validators.required]],
    source: ['Manufacturer' as RecallSource, [Validators.required]],
    classification: ['ClassII' as RecallClassification, [Validators.required]],
    externalReference: [''],
    reason: ['', [Validators.required, Validators.maxLength(512)]],
    noticeText: [''],
  });

  protected readonly sourceOptions = computed(() =>
    RECALL_SOURCES.map((value) => ({ value, label: this.translate.instant(`recalls.sourceValue.${value}`) })),
  );

  protected readonly classificationOptions = computed(() =>
    RECALL_CLASSIFICATIONS.map((value) => ({
      value,
      label: this.translate.instant(`recalls.classificationValue.${value}`),
    })),
  );

  protected readonly statusOptions = computed(() =>
    RECALL_STATUSES.map((value) => ({ value, label: this.translate.instant(`recalls.statusValue.${value}`) })),
  );

  protected readonly itemOptions = computed(() =>
    this.items().map((item) => ({ value: item.id, label: `${item.code} — ${item.name}` })),
  );

  /**
   * The header figures, counted by the API over every recall the current filters match rather than
   * over the rows loaded so far: an open count, and the blocked quantity and batches those recalls
   * add up to between them.
   */
  protected readonly summary = signal<RecallSummary | undefined>(undefined);

  private nextCursor: string | null = null;
  private searchDebounce: number | undefined;

  /** The same list and filters the page loads, for the frame's Export CSV. */
  protected readonly exportRequest = computed<ListExportRequest>(() => ({
    path: '/inventory/recalls',
    name: 'recalls',
    params: { search: this.search() || undefined, status: this.statusFilter() ?? undefined, classification: this.classificationFilter() ?? undefined },
  }));

  constructor() {
    // A dashboard tile (HIS-061) arrives with the filter it promised in the URL.
    const status = inject(ActivatedRoute).snapshot.queryParamMap.get('status') as ProductRecallStatus | null;
    if (status && RECALL_STATUSES.includes(status)) {
      this.statusFilter.set(status);
    }
    this.load(true);
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
  }


  /** Rows open the full record; the action buttons stop propagation so they still act in place. */
  protected openDetail(row: { id: string }): void {
    this.router.navigate(['/recalls', row.id]);
  }

  protected statusSeverity(status: ProductRecallStatus): TagSeverity {
    return STATUS_SEVERITY[status];
  }

  protected classificationSeverity(classification: RecallClassification): TagSeverity {
    return CLASSIFICATION_SEVERITY[classification];
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = window.setTimeout(() => this.load(true), 300);
  }

  protected onStatusFilterChange(value: ProductRecallStatus | null): void {
    this.statusFilter.set(value);
    this.load(true);
  }

  protected onClassificationFilterChange(value: RecallClassification | null): void {
    this.classificationFilter.set(value);
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected openCreate(): void {
    this.createForm.reset({
      itemId: '',
      source: 'Manufacturer',
      classification: 'ClassII',
      externalReference: '',
      reason: '',
      noticeText: '',
    });
    this.creating.set(true);
  }

  protected closeCreateDialog(): void {
    this.creating.set(false);
  }

  protected onCreateDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeCreateDialog();
    }
  }

  protected openImpact(row: ProductRecall): void {
    this.recallService.getImpact(row.id).subscribe({
      next: (report) => this.impact.set(report),
      error: () => this.toastService.error(this.translate.instant('recalls.impactError')),
    });
  }

  protected onImpactDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.impact.set(null);
    }
  }

  protected submitCreate(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();
    this.submitting.set(true);

    this.recallService
      .create(
        {
          itemId: value.itemId,
          source: value.source,
          classification: value.classification,
          reason: value.reason,
          externalReference: value.externalReference || null,
          noticeText: value.noticeText || null,
          supplierId: null,
          manufacturerId: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('recalls.createdToast'));
          this.submitting.set(false);
          this.closeCreateDialog();
          this.load(true);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('recalls.createError'));
          this.submitting.set(false);
        },
      });
  }

  protected async activate(row: ProductRecall): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('recalls.activateConfirmTitle'),
      message: this.translate.instant('recalls.activateConfirmMessage'),
      confirmLabel: this.translate.instant('recalls.activate'),
    });

    if (!confirmed) {
      return;
    }

    this.act(this.recallService.activate(row.id, null, crypto.randomUUID()), 'recalls.activatedToast', 'recalls.activateError');
  }

  protected async close(row: ProductRecall): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('recalls.closeConfirmTitle'),
      message: this.translate.instant('recalls.closeConfirmMessage'),
      confirmLabel: this.translate.instant('recalls.close'),
    });

    if (!confirmed) {
      return;
    }

    this.act(this.recallService.close(row.id, null, crypto.randomUUID()), 'recalls.closedToast', 'recalls.closeError');
  }

  protected async cancel(row: ProductRecall): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('recalls.withdrawConfirmTitle'),
      message: this.translate.instant('recalls.withdrawConfirmMessage'),
      confirmLabel: this.translate.instant('recalls.withdraw'),
    });

    if (!confirmed) {
      return;
    }

    this.act(this.recallService.cancel(row.id, crypto.randomUUID()), 'recalls.withdrawnToast', 'recalls.withdrawError');
  }

  private act(action: ReturnType<RecallService['cancel']>, successKey: string, errorKey: string): void {
    action.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(successKey));
        this.load(true);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant(errorKey));
      },
    });
  }

  private loadSummary(): void {
    this.recallService
      .summary(this.search() || null, {
        status: this.statusFilter(),
        classification: this.classificationFilter(),
      })
      .subscribe({
        next: (summary) => this.summary.set(summary),
        // The list itself reports any real failure; blank tiles are enough here.
        error: () => undefined,
      });
  }

  protected clearFilters(): void {
    this.search.set('');
    this.statusFilter.set(null);
    this.classificationFilter.set(null);
    this.load(true);
  }

  protected reload(): void {
    this.load(true);
  }

  private load(reset: boolean): void {
    this.loadError.set(null);
    if (reset) {
      this.nextCursor = null;
      this.recalls.set([]);
    }

    this.loading.set(true);

    if (reset) {
      this.loadSummary();
    }

    this.recallService
      .list(this.search() || null, this.nextCursor, {
        status: this.statusFilter(),
        classification: this.classificationFilter(),
      })
      .subscribe({
        next: (page) => {
          this.recalls.update((current) => [...current, ...page.items]);
          this.nextCursor = page.nextCursor;
          this.hasMore.set(page.hasMore);
        this.totalCount.set(page.totalCount);
          this.loading.set(false);
        },
        error: () => {
          this.loadError.set(this.translate.instant('recalls.loadError'));
          this.loading.set(false);
        },
      });
  }
}
