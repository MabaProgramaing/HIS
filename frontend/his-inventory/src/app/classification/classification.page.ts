import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  DataTableCellDirective,
  DataTableComponent,
  DataTableFiltersDirective,
  LocalizedNamePipe,
  PermissionService,
  ToastService,
  localDateKey,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import {
  ABC_CLASSES,
  AbcAnalysisResult,
  AbcClass,
  ItemClassification,
  VED_CLASSES,
  VedClass,
} from './classification.models';
import { ClassificationService } from './classification.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const ABC_SEVERITY: Record<AbcClass, TagSeverity> = { A: 'danger', B: 'warn', C: 'secondary' };

const VED_SEVERITY: Record<VedClass, TagSeverity> = {
  Vital: 'danger',
  Essential: 'warn',
  Desirable: 'secondary',
};

@Component({
  selector: 'his-inventory-classification-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  // DecimalPipe is also injected directly for the tables' `columns()` cell callbacks.
  providers: [DecimalPipe],
  imports: [
    FormsModule,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryFormDialogComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    InputTextModule,
    MessageModule,
    SelectModule,
    TabsModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page [title]="'nav.classification' | translate"
      [subtitle]="'classification.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:classification:run')) {
            <p-button
          actions [label]="'classification.runAnalysis' | translate" (onClick)="openAnalysis()" />
          }

        @if (lastResult(); as result) {
          <p-message severity="success" [closable]="true">
            {{
              'classification.analysisSummary'
                | translate
                  : {
                      items: result.itemsAnalysed,
                      a: result.classA,
                      b: result.classB,
                      c: result.classC,
                      share: result.classAValueShare | number: '1.0-1'
                    }
            }}
          </p-message>
        }

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)">
          <p-tablist>
            <p-tab value="classified">{{ 'classification.classified' | translate }}</p-tab>
            <p-tab value="unclassified">{{ 'classification.unclassified' | translate }}</p-tab>
          </p-tablist>

          <p-tabpanels>
            <p-tabpanel value="classified">
              <p class="classification__hint">{{ 'classification.axesHint' | translate }}</p>

              <gl-data-table
                [items]="classifications()"
                [columns]="classifiedColumns()"
                [loading]="loading()"
                [lazy]="false"
                [rowKey]="'id'"
                [showFiltersButton]="true"
                [activeFilterSummary]="activeFilterSummary()"
                [rowActions]="rowActions()"
                (clearFilters)="onAbcFilterChange(null); onVedFilterChange(null)"
              >
                <ng-template glFilters>
                  <p-select
                    [ngModel]="abcFilter()"
                    (ngModelChange)="onAbcFilterChange($event)"
                    [options]="abcOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [showClear]="true"
                    [placeholder]="'classification.abc' | translate"
                  />

                  <p-select
                    [ngModel]="vedFilter()"
                    (ngModelChange)="onVedFilterChange($event)"
                    [options]="vedOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [showClear]="true"
                    [placeholder]="'classification.ved' | translate"
                  />
                </ng-template>
                <ng-template glCell="item" let-row>
                  {{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}
                </ng-template>
                <ng-template glCell="abc" let-row>
                  @if (row.abc) {
                    <p-tag [severity]="abcSeverity(row.abc)" [value]="row.abc" />
                  } @else {
                    <span class="classification__none">{{ 'classification.notAnalysed' | translate }}</span>
                  }
                </ng-template>
                <ng-template glCell="ved" let-row>
                  @if (row.ved) {
                    <p-tag [severity]="vedSeverity(row.ved)" [value]="'classification.vedValue.' + row.ved | translate" />
                  } @else {
                    <span class="classification__none">{{ 'classification.notJudged' | translate }}</span>
                  }
                </ng-template>
              </gl-data-table>
            </p-tabpanel>

            <p-tabpanel value="unclassified">
              <p class="classification__hint">{{ 'classification.unclassifiedHint' | translate }}</p>

              <gl-data-table
                [items]="unclassified()"
                [columns]="unclassifiedColumns()"
                [lazy]="false"
                [rowKey]="'itemId'"
                [rowActions]="rowActions()"
              >
                <ng-template glCell="item" let-row>
                  {{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}
                </ng-template>
                <ng-template glCell="abc" let-row>
                  @if (row.abc) {
                    <p-tag [severity]="abcSeverity(row.abc)" [value]="row.abc" />
                  } @else {
                    <span class="classification__none">{{ 'classification.notAnalysed' | translate }}</span>
                  }
                </ng-template>
              </gl-data-table>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </his-inventory-page>

      <his-inventory-form-dialog
        [visible]="analysisOpen()"
        (visibleChange)="onAnalysisDialogVisibleChange($event)"
        [header]="'classification.runAnalysis' | translate"
        [saving]="running()"
        [submitDisabled]="analysisForm.invalid"
        [submitLabel]="'classification.run' | translate"
        (submitted)="submitAnalysis()"
        (cancelled)="closeAnalysisDialog()"
      >
        <div [formGroup]="analysisForm" class="classification__form">
          <p-message severity="info" [closable]="false">
            {{ 'classification.analysisHint' | translate }}
          </p-message>

          <label class="inventory-field" for="abc-from">
            {{ 'consignment.effectiveFrom' | translate }}
            <input id="abc-from" pInputText type="date" formControlName="periodStart" />
          </label>

          <label class="inventory-field" for="abc-to">
            {{ 'consignment.effectiveTo' | translate }}
            <input id="abc-to" pInputText type="date" formControlName="periodEnd" />
          </label>

          <label class="inventory-field" for="abc-a">
            {{ 'classification.aThreshold' | translate }}
            <input id="abc-a" pInputText type="number" min="1" max="99" formControlName="classAThresholdPercent" />
          </label>

          <label class="inventory-field" for="abc-b">
            {{ 'classification.bThreshold' | translate }}
            <input id="abc-b" pInputText type="number" min="1" max="99" formControlName="classBThresholdPercent" />
          </label>

        </div>
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [visible]="vedFor() !== null"
        (visibleChange)="onVedDialogVisibleChange($event)"
        [header]="'classification.setVed' | translate"
        [submitDisabled]="vedForm.invalid"
        (submitted)="submitVed()"
        (cancelled)="closeVedDialog()"
      >
        <div [formGroup]="vedForm" class="classification__form">
          <p-message severity="info" [closable]="false">
            {{ 'classification.vedHint' | translate }}
          </p-message>

          <label class="inventory-field" for="ved-class">
            {{ 'classification.ved' | translate }}
            <p-select
              inputId="ved-class"
              formControlName="ved"
              [options]="vedOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="ved-rationale">
            {{ 'classification.rationale' | translate }}
            <input id="ved-rationale" pInputText formControlName="rationale" />
          </label>

          @if (vedFor()?.vedSetAt; as setAt) {
            <p class="classification__meta">
              {{ 'classification.lastJudged' | translate }}: {{ setAt | date: 'short' }}
            </p>
          }

        </div>
      </his-inventory-form-dialog>
      `,
  styleUrl: './classification.page.scss',
})
export class ClassificationPage {
  private readonly classificationService = inject(ClassificationService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly decimalPipe = inject(DecimalPipe);
  protected readonly permissionService = inject(PermissionService);

  protected readonly classifications = signal<ItemClassification[]>([]);
  protected readonly unclassified = signal<ItemClassification[]>([]);
  protected readonly lastResult = signal<AbcAnalysisResult | null>(null);

  protected readonly activeTab = signal<string>('classified');
  protected readonly abcFilter = signal<AbcClass | null>(null);
  protected readonly vedFilter = signal<VedClass | null>(null);
  protected readonly loading = signal(false);
  protected readonly running = signal(false);
  protected readonly analysisOpen = signal(false);
  protected readonly vedFor = signal<ItemClassification | null>(null);

  protected readonly analysisForm = this.formBuilder.nonNullable.group({
    periodStart: ['', [Validators.required]],
    periodEnd: ['', [Validators.required]],
    classAThresholdPercent: [80 as number | null, [Validators.required, Validators.min(1), Validators.max(99)]],
    classBThresholdPercent: [95 as number | null, [Validators.required, Validators.min(1), Validators.max(99)]],
  });

  protected readonly vedForm = this.formBuilder.nonNullable.group({
    ved: ['Essential' as VedClass, [Validators.required]],
    rationale: [''],
  });

  protected readonly abcOptions = computed(() => ABC_CLASSES.map((value) => ({ value, label: value })));

  protected readonly vedOptions = computed(() =>
    VED_CLASSES.map((value) => ({ value, label: this.translate.instant(`classification.vedValue.${value}`) })),
  );

  protected readonly activeFilterSummary = computed(() => {
    const summary: string[] = [];
    const abc = this.abcFilter();
    const ved = this.vedFilter();
    if (abc) summary.push(abc);
    if (ved) summary.push(this.translate.instant(`classification.vedValue.${ved}`));
    return summary;
  });

  protected readonly classifiedColumns = computed<DataTableColumn<ItemClassification>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('common.item'), alwaysVisible: true },
      { key: 'abc', header: this.translate.instant('classification.abc'), exportable: false },
      { key: 'ved', header: this.translate.instant('classification.ved'), exportable: false },
      {
        key: 'consumptionValue',
        header: this.translate.instant('classification.consumptionValue'),
        cell: (row) => (row.annualConsumptionValue !== null ? (this.decimalPipe.transform(row.annualConsumptionValue, '1.2-2') ?? '') : '—'),
      },
      {
        key: 'countEvery',
        header: this.translate.instant('classification.countEvery'),
        cell: (row) =>
          row.suggestedCountIntervalDays !== null
            ? this.translate.instant('classification.everyDays', { days: row.suggestedCountIntervalDays })
            : '—',
      },
    ];
  });

  protected readonly unclassifiedColumns = computed<DataTableColumn<ItemClassification>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('common.item'), alwaysVisible: true },
      { key: 'abc', header: this.translate.instant('classification.abc'), exportable: false },
      {
        key: 'consumptionValue',
        header: this.translate.instant('classification.consumptionValue'),
        cell: (row) => (row.annualConsumptionValue !== null ? (this.decimalPipe.transform(row.annualConsumptionValue, '1.2-2') ?? '') : '—'),
      },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<ItemClassification>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-check-circle',
        label: this.translate.instant('classification.setVed'),
        visible: () => this.permissionService.hasPermission('inventory:classification:write'),
        onClick: (row) => this.openVed(row),
      },
    ];
  });

  constructor() {
    this.loadClassifications();
  }

  protected abcSeverity(abc: AbcClass): TagSeverity {
    return ABC_SEVERITY[abc];
  }

  protected vedSeverity(ved: VedClass): TagSeverity {
    return VED_SEVERITY[ved];
  }

  protected onTabChange(value: string | number | undefined): void {
    const tab = String(value ?? 'classified');
    this.activeTab.set(tab);

    if (tab === 'unclassified') {
      this.loadUnclassified();
    }
  }

  protected onAbcFilterChange(value: AbcClass | null): void {
    this.abcFilter.set(value);
    this.loadClassifications();
  }

  protected onVedFilterChange(value: VedClass | null): void {
    this.vedFilter.set(value);
    this.loadClassifications();
  }

  protected openAnalysis(): void {
    const today = new Date();
    const yearAgo = new Date(today);
    yearAgo.setFullYear(today.getFullYear() - 1);

    this.analysisForm.reset({
      periodStart: localDateKey(yearAgo),
      periodEnd: localDateKey(today),
      classAThresholdPercent: 80,
      classBThresholdPercent: 95,
    });
    this.analysisOpen.set(true);
  }

  protected closeAnalysisDialog(): void {
    this.analysisOpen.set(false);
  }

  protected onAnalysisDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeAnalysisDialog();
    }
  }

  protected submitAnalysis(): void {
    if (this.analysisForm.invalid) {
      return;
    }

    const value = this.analysisForm.getRawValue();
    this.running.set(true);

    this.classificationService
      .runAbcAnalysis(
        {
          periodStart: value.periodStart,
          periodEnd: value.periodEnd,
          classAThresholdPercent: value.classAThresholdPercent ?? 80,
          classBThresholdPercent: value.classBThresholdPercent ?? 95,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.lastResult.set(result);
          this.running.set(false);
          this.closeAnalysisDialog();
          this.loadClassifications();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('classification.analysisError'));
          this.running.set(false);
        },
      });
  }

  protected openVed(row: ItemClassification): void {
    this.vedForm.reset({ ved: row.ved ?? 'Essential', rationale: row.vedRationale ?? '' });
    this.vedFor.set(row);
  }

  protected closeVedDialog(): void {
    this.vedFor.set(null);
  }

  protected onVedDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeVedDialog();
    }
  }

  protected submitVed(): void {
    const row = this.vedFor();
    if (!row || this.vedForm.invalid) {
      return;
    }

    const value = this.vedForm.getRawValue();

    this.classificationService.setVed(row.itemId, { ved: value.ved, rationale: value.rationale || null }).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('classification.vedSavedToast'));
        this.closeVedDialog();
        this.loadClassifications();

        if (this.activeTab() === 'unclassified') {
          this.loadUnclassified();
        }
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('classification.saveError'));
      },
    });
  }

  private loadClassifications(): void {
    this.loading.set(true);

    this.classificationService.list({ abc: this.abcFilter(), ved: this.vedFilter() }).subscribe({
      next: (rows) => {
        this.classifications.set([...rows]);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('classification.loadError'));
        this.loading.set(false);
      },
    });
  }

  private loadUnclassified(): void {
    this.classificationService.listUnclassified().subscribe({
      next: (rows) => this.unclassified.set([...rows]),
      error: () => this.toastService.error(this.translate.instant('classification.loadError')),
    });
  }
}
