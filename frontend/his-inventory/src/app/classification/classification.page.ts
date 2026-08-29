import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent,
  LocalizedNamePipe,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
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
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    InventoryNavComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    DialogModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TabsModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="classification">
        <header class="classification__header">
          <div>
            <h1>{{ 'nav.classification' | translate }}</h1>
            <p class="classification__subtitle">{{ 'classification.subtitle' | translate }}</p>
          </div>

          @if (permissionService.hasPermission('inventory:classification:run')) {
            <p-button [label]="'classification.runAnalysis' | translate" (onClick)="openAnalysis()" />
          }
        </header>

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
              <div class="classification__filters">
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
              </div>

              <p-message severity="info" [closable]="false">
                {{ 'classification.axesHint' | translate }}
              </p-message>

              <div class="classification__card">
                <p-table [value]="classifications()" [loading]="loading()" dataKey="id" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'common.item' | translate }}</th>
                      <th>{{ 'classification.abc' | translate }}</th>
                      <th>{{ 'classification.ved' | translate }}</th>
                      <th>{{ 'classification.consumptionValue' | translate }}</th>
                      <th>{{ 'classification.countEvery' | translate }}</th>
                      <th></th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr>
                      <td>{{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}</td>
                      <td>
                        @if (row.abc) {
                          <p-tag [severity]="abcSeverity(row.abc)" [value]="row.abc" />
                        } @else {
                          <span class="classification__none">{{ 'classification.notAnalysed' | translate }}</span>
                        }
                      </td>
                      <td>
                        @if (row.ved) {
                          <p-tag
                            [severity]="vedSeverity(row.ved)"
                            [value]="'classification.vedValue.' + row.ved | translate"
                          />
                        } @else {
                          <span class="classification__none">{{ 'classification.notJudged' | translate }}</span>
                        }
                      </td>
                      <td>{{ row.annualConsumptionValue !== null ? (row.annualConsumptionValue | number: '1.2-2') : '—' }}</td>
                      <td>
                        {{
                          row.suggestedCountIntervalDays !== null
                            ? ('classification.everyDays' | translate: { days: row.suggestedCountIntervalDays })
                            : '—'
                        }}
                      </td>
                      <td class="classification__row-actions">
                        @if (permissionService.hasPermission('inventory:classification:write')) {
                          <p-button [text]="true" [label]="'classification.setVed' | translate" (onClick)="openVed(row)" />
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="6">
                        <div class="inventory-empty">
                          <span class="inventory-empty__icon"><i class="pi pi-sort-amount-down" aria-hidden="true"></i></span>
                          <p class="inventory-empty__title">{{ 'classification.emptyTitle' | translate }}</p>
                          <p class="inventory-empty__subtitle">{{ 'classification.emptySubtitle' | translate }}</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </div>
            </p-tabpanel>

            <p-tabpanel value="unclassified">
              <p-message severity="warn" [closable]="false">
                {{ 'classification.unclassifiedHint' | translate }}
              </p-message>

              <div class="classification__card">
                <p-table [value]="unclassified()" dataKey="itemId" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'common.item' | translate }}</th>
                      <th>{{ 'classification.abc' | translate }}</th>
                      <th>{{ 'classification.consumptionValue' | translate }}</th>
                      <th></th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr>
                      <td>{{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}</td>
                      <td>
                        @if (row.abc) {
                          <p-tag [severity]="abcSeverity(row.abc)" [value]="row.abc" />
                        } @else {
                          <span class="classification__none">{{ 'classification.notAnalysed' | translate }}</span>
                        }
                      </td>
                      <td>{{ row.annualConsumptionValue !== null ? (row.annualConsumptionValue | number: '1.2-2') : '—' }}</td>
                      <td class="classification__row-actions">
                        @if (permissionService.hasPermission('inventory:classification:write')) {
                          <p-button [text]="true" [label]="'classification.setVed' | translate" (onClick)="openVed(row)" />
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="4">
                        <div class="inventory-empty">
                          <p class="inventory-empty__title">{{ 'classification.allJudged' | translate }}</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </div>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </div>

      <p-dialog
        [visible]="analysisOpen()"
        (visibleChange)="onAnalysisDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '30rem' }"
        [header]="'classification.runAnalysis' | translate"
      >
        <form [formGroup]="analysisForm" (ngSubmit)="submitAnalysis()" class="classification__form">
          <p-message severity="info" [closable]="false">
            {{ 'classification.analysisHint' | translate }}
          </p-message>

          <label class="classification__field" for="abc-from">
            {{ 'consignment.effectiveFrom' | translate }}
            <input id="abc-from" pInputText type="date" formControlName="periodStart" />
          </label>

          <label class="classification__field" for="abc-to">
            {{ 'consignment.effectiveTo' | translate }}
            <input id="abc-to" pInputText type="date" formControlName="periodEnd" />
          </label>

          <label class="classification__field" for="abc-a">
            {{ 'classification.aThreshold' | translate }}
            <input id="abc-a" pInputText type="number" min="1" max="99" formControlName="classAThresholdPercent" />
          </label>

          <label class="classification__field" for="abc-b">
            {{ 'classification.bThreshold' | translate }}
            <input id="abc-b" pInputText type="number" min="1" max="99" formControlName="classBThresholdPercent" />
          </label>

          <div class="classification__dialog-actions">
            <p-button
              type="button"
              severity="secondary"
              [text]="true"
              [label]="'common.cancel' | translate"
              (onClick)="closeAnalysisDialog()"
            />
            <p-button
              type="submit"
              [loading]="running()"
              [disabled]="analysisForm.invalid"
              [label]="'classification.run' | translate"
            />
          </div>
        </form>
      </p-dialog>

      <p-dialog
        [visible]="vedFor() !== null"
        (visibleChange)="onVedDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '30rem' }"
        [header]="'classification.setVed' | translate"
      >
        <form [formGroup]="vedForm" (ngSubmit)="submitVed()" class="classification__form">
          <p-message severity="info" [closable]="false">
            {{ 'classification.vedHint' | translate }}
          </p-message>

          <label class="classification__field" for="ved-class">
            {{ 'classification.ved' | translate }}
            <p-select
              inputId="ved-class"
              formControlName="ved"
              [options]="vedOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="classification__field" for="ved-rationale">
            {{ 'classification.rationale' | translate }}
            <input id="ved-rationale" pInputText formControlName="rationale" />
          </label>

          @if (vedFor()?.vedSetAt; as setAt) {
            <p class="classification__meta">
              {{ 'classification.lastJudged' | translate }}: {{ setAt | date: 'short' }}
            </p>
          }

          <div class="classification__dialog-actions">
            <p-button
              type="button"
              severity="secondary"
              [text]="true"
              [label]="'common.cancel' | translate"
              (onClick)="closeVedDialog()"
            />
            <p-button type="submit" [disabled]="vedForm.invalid" [label]="'common.save' | translate" />
          </div>
        </form>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './classification.page.scss',
})
export class ClassificationPage {
  private readonly classificationService = inject(ClassificationService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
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
      periodStart: yearAgo.toISOString().slice(0, 10),
      periodEnd: today.toISOString().slice(0, 10),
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
