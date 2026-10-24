import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { InputNumberModule } from 'primeng/inputnumber';
import { CheckboxModule } from 'primeng/checkbox';
import {
  ButtonComponent,
  InputComponent,
  PermissionService,
  SimpleChartComponent,
  SimpleChartDatum,
  ToastService,
} from '@greenland/his-shared';
import { LABORATORY_DOMAIN_OPTIONS, LaboratoryDomain, LaboratoryResult } from '../../laboratory-results/laboratory-result.models';
import { LaboratoryResultService } from '../../laboratory-results/laboratory-result.service';
import { ClinicalOrder } from '../../clinical-orders/clinical-order.models';
import { ClinicalOrderService } from '../../clinical-orders/clinical-order.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe } from '../../shared/enum-label';
import { EmrWhenPipe, localDay } from '../../shared/local-time';

/**
 * Screens 18 and 19 -- laboratory results and their trend. Critical results that nobody has
 * acknowledged are lifted out of the list into their own panel, because a critical potassium
 * buried on row nine of a table is a patient-safety failure (spec §25, §57). The result table
 * carries the reference range beside the value, and any test with repeated numeric results can be
 * plotted without leaving the tab.
 */
@Component({
  selector: 'his-emr-lab-results-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, EmrEnumPipe, TranslatePipe, 
    ReactiveFormsModule,
    FormsModule,
    ButtonComponent,
    InputComponent,
    SimpleChartComponent,
    SelectModule,
    TableModule,
    InputNumberModule,
    CheckboxModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="lab-results-tab">
      @if (unacknowledgedCritical().length > 0) {
        <his-emr-section [heading]="'emr.s.criticalResultsAwaitingAcknowledgement' | translate" [count]="unacknowledgedCritical().length">
          <p-table [value]="unacknowledgedCritical()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.test' | translate }}</th>
                <th>{{ 'emr.s.result' | translate }}</th>
                <th>{{ 'emr.s.referenceRange2' | translate }}</th>
                <th>{{ 'emr.s.resulted' | translate }}</th>
                <th class="lab-results-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-result>
              <tr class="gl-row--critical">
                <td class="lab-results-tab__name">{{ result.testName }}</td>
                <td class="gl-numeric">{{ resultValue(result) }} {{ result.unit }}</td>
                <td>{{ result.referenceRange || '—' }}</td>
                <td>{{ result.resultedAt ? (result.resultedAt | emrWhen) : '—' }}</td>
                <td class="lab-results-tab__actions-col">
                  @if (canWrite()) {
                    <gl-button variant="danger" (pressed)="acknowledgeCritical(result)">{{ 'emr.s.acknowledge' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        </his-emr-section>
      }

      <his-emr-section [heading]="'emr.s.results' | translate" [count]="loading() ? null : filteredResults().length">
        <div section-actions class="lab-results-tab__filters">
          <p-select
            [ngModel]="testFilter()"
            (ngModelChange)="testFilter.set($event)"
            [options]="testFilterOptions()"
            optionLabel="label"
            optionValue="value"
            [placeholder]="'emr.s.allTests' | translate"
          />
          @if (canWrite()) {
            <gl-button variant="secondary" (pressed)="formOpen.set(!formOpen())">
              {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.recordResult2' | translate) }}
            </gl-button>
          }
        </div>

        @if (formOpen()) {
          @if (laboratoryOrders().length === 0) {
            <p class="lab-results-tab__gap-notice">
              {{ 'emr.s.aResultBelongsToALaboratoryOrderPlaceTheOrde' | translate }}
            </p>
          } @else {
            <form class="lab-results-tab__inline-form" [formGroup]="form" (ngSubmit)="record()">
              <label class="lab-results-tab__field" for="lab-results-tab-order">
                {{ 'emr.s.order' | translate }}
                <p-select
                  inputId="lab-results-tab-order"
                  formControlName="clinicalOrderId"
                  [options]="orderOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'emr.s.selectOrder' | translate"
                />
              </label>

              <label class="lab-results-tab__field" for="lab-results-tab-domain">
                {{ 'emr.s.domain' | translate }}
                <p-select inputId="lab-results-tab-domain" formControlName="domain" [options]="domainOptions">
                  <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                  <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
                </p-select>
              </label>

              <his-emr-clinical-lookup
                [source]="labTestSource"
                [label]="'emr.s.test' | translate"
                [required]="true"
                [item]="labTestItem()"
                (itemChange)="labTestItem.set($event)"
              />
              @if (!labTestItem()) {
                <gl-input [label]="'emr.s.testNameOtherNotInCatalog' | translate" formControlName="testName" />
              }
              <gl-input [label]="'emr.s.panel' | translate" formControlName="panel" />

              <label class="lab-results-tab__field" for="lab-results-tab-numeric">
                {{ 'emr.s.numericResult' | translate }}
                <p-inputnumber
                  inputId="lab-results-tab-numeric"
                  formControlName="numericResult"
                  [minFractionDigits]="0"
                  [maxFractionDigits]="4"
                />
              </label>

              <gl-input [label]="'emr.s.textResultIfNotNumeric' | translate" formControlName="textResult" />
              <gl-input [label]="'emr.s.unit' | translate" formControlName="unit" />
              <gl-input [label]="'emr.s.referenceRange' | translate" formControlName="referenceRange" />

              <label class="lab-results-tab__field lab-results-tab__field--inline" for="lab-results-tab-abnormal">
                <p-checkbox inputId="lab-results-tab-abnormal" formControlName="abnormalFlag" [binary]="true" />
                {{ 'emr.s.abnormal' | translate }}
              </label>

              <label class="lab-results-tab__field lab-results-tab__field--inline" for="lab-results-tab-critical">
                <p-checkbox inputId="lab-results-tab-critical" formControlName="criticalFlag" [binary]="true" />
                {{ 'emr.s.critical' | translate }}
              </label>

              <gl-input [label]="'emr.s.interpretation' | translate" formControlName="interpretation" />
              <gl-input [label]="'emr.s.performingLaboratory' | translate" formControlName="performingLaboratory" />

              <gl-button [loading]="recording()" [disabled]="!canRecord()" (pressed)="record()">{{ 'emr.s.recordResult' | translate }}</gl-button>
            </form>
          }
        }

        @if (loading() && results().length === 0) {
          <p class="lab-results-tab__meta">{{ 'emr.s.loadingResults' | translate }}</p>
        } @else if (filteredResults().length === 0) {
          <his-emr-empty
            [message]="(testFilter() ? 'emr.s.labNoResultsForTest' : 'emr.s.noLaboratoryResultsRecorded') | translate"
            [hint]="'emr.s.resultsAppearHereOnceTheLaboratoryReportsAga' | translate"
          />
        } @else {
          <p-table [value]="filteredResults()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.test' | translate }}</th>
                <th>{{ 'emr.s.result' | translate }}</th>
                <th>{{ 'emr.s.unit' | translate }}</th>
                <th>{{ 'emr.s.referenceRange2' | translate }}</th>
                <th>{{ 'emr.s.flag' | translate }}</th>
                <th>{{ 'emr.s.resulted' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th class="lab-results-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-result>
              <tr [class.gl-row--critical]="result.criticalFlag" [class.gl-row--warning]="result.abnormalFlag && !result.criticalFlag">
                <td class="lab-results-tab__name">{{ result.testName }}</td>
                <td class="gl-numeric">{{ resultValue(result) }}</td>
                <td>{{ result.unit || '—' }}</td>
                <td>{{ result.referenceRange || '—' }}</td>
                <td>
                  @if (result.criticalFlag) {
                    <his-emr-status-badge value="Critical" />
                  } @else if (result.abnormalFlag) {
                    <his-emr-status-badge value="Abnormal" />
                  } @else {
                    <his-emr-status-badge value="Normal" />
                  }
                </td>
                <td>{{ result.resultedAt ? (result.resultedAt | emrWhen) : '—' }}</td>
                <td><his-emr-status-badge [value]="result.status" /></td>
                <td class="lab-results-tab__actions-col">
                  <gl-button variant="secondary" (pressed)="trendTest.set(result.testName)">{{ 'emr.s.trend' | translate }}</gl-button>
                  @if (canWrite()) {
                    @if (result.status === 'Preliminary') {
                      <gl-button variant="secondary" (pressed)="verify(result)">{{ 'emr.s.verify' | translate }}</gl-button>
                    }
                    @if (result.status === 'Final') {
                      <gl-button variant="secondary" (pressed)="openCorrectForm(result)">{{ 'emr.s.correct' | translate }}</gl-button>
                    }
                    @if (result.criticalFlag && !result.criticalAcknowledgedAt) {
                      <gl-button variant="danger" (pressed)="acknowledgeCritical(result)">{{ 'emr.s.acknowledge' | translate }}</gl-button>
                    }
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadOlderResults' | translate }}</gl-button>
          }
        }
      </his-emr-section>

      <his-emr-section [heading]="'emr.s.trend' | translate" [subtitle]="trendSubtitle()">
        <p-select
          section-actions
          [ngModel]="trendTest()"
          (ngModelChange)="trendTest.set($event)"
          [options]="trendTestOptions()"
          optionLabel="label"
          optionValue="value"
          [placeholder]="'emr.s.selectATest' | translate"
        />
        @if (trendData().length < 2) {
          <his-emr-empty
            [message]="'emr.s.selectATestWithAtLeastTwoNumericResultsToPlo' | translate"
            [hint]="'emr.s.creatinineHaemoglobinGlucoseAndPotassiumAreT' | translate"
          />
        } @else {
          <div class="lab-results-tab__chart">
            <gl-simple-chart type="line" [data]="trendData()" [label]="trendTest() ?? ''" [ariaLabel]="'emr.s.labTrendChartAria' | translate" />
          </div>
        }
      </his-emr-section>

      @if (correctingResult(); as result) {
        <his-emr-section [heading]="'emr.s.correctResultHeading' | translate: { test: result.testName }">
          <form class="lab-results-tab__inline-form" [formGroup]="correctForm" (ngSubmit)="submitCorrect(result.id)">
            <label class="lab-results-tab__field" for="lab-results-tab-correct-numeric">
              {{ 'emr.s.numericResult' | translate }}
              <p-inputnumber
                inputId="lab-results-tab-correct-numeric"
                formControlName="numericResult"
                [minFractionDigits]="0"
                [maxFractionDigits]="4"
              />
            </label>

            <gl-input [label]="'emr.s.textResultIfNotNumeric' | translate" formControlName="textResult" />

            <label class="lab-results-tab__field lab-results-tab__field--inline" for="lab-results-tab-correct-abnormal">
              <p-checkbox inputId="lab-results-tab-correct-abnormal" formControlName="abnormalFlag" [binary]="true" />
              {{ 'emr.s.abnormal' | translate }}
            </label>

            <label class="lab-results-tab__field lab-results-tab__field--inline" for="lab-results-tab-correct-critical">
              <p-checkbox inputId="lab-results-tab-correct-critical" formControlName="criticalFlag" [binary]="true" />
              {{ 'emr.s.critical' | translate }}
            </label>

            <gl-input [label]="'emr.s.interpretation' | translate" formControlName="interpretation" />
            <gl-input [label]="'emr.s.comments' | translate" formControlName="comments" />

            <gl-button [loading]="correcting()" [disabled]="correctForm.invalid" (pressed)="submitCorrect(result.id)">{{ 'emr.s.submitCorrection' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="correctingResult.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }
    </div>
  `,
})
export class LabResultsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly resultService = inject(LaboratoryResultService);
  private readonly orderService = inject(ClinicalOrderService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly results = signal<LaboratoryResult[]>([]);
  protected readonly laboratoryOrders = signal<ClinicalOrder[]>([]);
  protected readonly loading = signal(false);
  protected readonly recording = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly correctingResult = signal<LaboratoryResult | null>(null);
  protected readonly correcting = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly testFilter = signal<string | null>(null);
  protected readonly trendTest = signal<string | null>(null);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:lab-results:write'));

  protected readonly unacknowledgedCritical = computed(() =>
    this.results().filter((result) => result.criticalFlag && !result.criticalAcknowledgedAt),
  );

  protected readonly filteredResults = computed(() => {
    const test = this.testFilter();
    return test ? this.results().filter((result) => result.testName === test) : this.results();
  });

  private readonly distinctTests = computed(() => [...new Set(this.results().map((result) => result.testName))].sort());

  protected readonly testFilterOptions = computed(() => [
    { label: 'All tests', value: null },
    ...this.distinctTests().map((test) => ({ label: test, value: test })),
  ]);

  protected readonly trendTestOptions = computed(() =>
    this.distinctTests().map((test) => ({ label: test, value: test })),
  );

  protected readonly trendSubtitle = computed(() => {
    const test = this.trendTest();

    if (!test) {
      return null;
    }

    const reference = this.results().find((result) => result.testName === test && result.referenceRange);
    return reference?.referenceRange ? `reference ${reference.referenceRange}` : null;
  });

  // Results arrive newest-first; the chart wants them chronological.
  protected readonly trendData = computed<SimpleChartDatum[]>(() => {
    const test = this.trendTest();

    if (!test) {
      return [];
    }

    return [...this.results()]
      .reverse()
      .filter((result) => result.testName === test && result.numericResult !== null)
      .map((result) => ({
        label: (result.resultedAt ?? result.collectedAt ?? '').slice(5, 16).replace('T', ' '),
        value: result.numericResult as number,
      }));
  });

  protected readonly domainOptions = LABORATORY_DOMAIN_OPTIONS;

  protected readonly labTestSource: ClinicalLookupSource = { kind: 'lab-tests' };
  protected readonly labTestItem = signal<ClinicalLookupItem | null>(null);

  protected readonly orderOptions = computed(() =>
    this.laboratoryOrders().map((order) => ({
      label: `${localDay(order.orderedAt)} — ${order.orderableName || order.clinicalIndication}`,
      value: order.id,
    })),
  );

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    clinicalOrderId: [null as string | null, Validators.required],
    domain: ['Chemistry' as LaboratoryDomain, Validators.required],
    testName: [''],
    panel: [''],
    numericResult: [null as number | null],
    textResult: [''],
    unit: [''],
    referenceRange: [''],
    abnormalFlag: [false],
    criticalFlag: [false],
    interpretation: [''],
    performingLaboratory: [''],
  });

  protected readonly correctForm = this.formBuilder.nonNullable.group({
    numericResult: [null as number | null],
    textResult: [''],
    abnormalFlag: [false],
    criticalFlag: [false],
    interpretation: [''],
    comments: [''],
  });

  ngOnInit(): void {
    this.load(true);

    this.orderService.listForPatient(this.patientId, null, 50, 'Laboratory').subscribe((page) => {
      this.laboratoryOrders.set([...page.items]);
    });
  }

  protected resultValue(result: LaboratoryResult): string {
    if (result.numericResult !== null) {
      return `${result.numericResult}`;
    }

    return result.textResult ?? '—';
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected canRecord(): boolean {
    const hasTest = this.labTestItem() !== null || this.form.getRawValue().testName.trim().length > 0;
    return this.form.valid && hasTest;
  }

  protected record(): void {
    if (!this.canRecord()) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.clinicalOrderId) {
      return;
    }

    this.recording.set(true);

    this.resultService
      .record({
        patientId: this.patientId,
        clinicalOrderId: value.clinicalOrderId,
        domain: value.domain,
        testName: this.labTestItem() ? null : value.testName,
        labTestDefinitionId: this.labTestItem()?.id ?? null,
        panel: value.panel || null,
        specimenInfo: null,
        collectedAt: null,
        resultedAt: new Date().toISOString(),
        numericResult: value.numericResult,
        textResult: value.textResult || null,
        unit: value.unit || null,
        referenceRange: value.referenceRange || null,
        abnormalFlag: value.abnormalFlag,
        criticalFlag: value.criticalFlag,
        interpretation: value.interpretation || null,
        performingLaboratory: value.performingLaboratory || null,
        comments: null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Laboratory result recorded.');
          this.labTestItem.set(null);
          this.form.reset({
            clinicalOrderId: value.clinicalOrderId,
            domain: value.domain,
            testName: '',
            panel: '',
            numericResult: null,
            textResult: '',
            unit: '',
            referenceRange: '',
            abnormalFlag: false,
            criticalFlag: false,
            interpretation: '',
            performingLaboratory: '',
          });
          this.recording.set(false);
          this.formOpen.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to record the result. Nothing was saved — check the values and try again.');
          this.recording.set(false);
        },
      });
  }

  protected verify(result: LaboratoryResult): void {
    this.resultService.verify(result.id).subscribe({
      next: () => {
        this.toastService.success('Result verified.');
        this.load(true);
      },
      error: () => this.toastService.error('Failed to verify the result. No change was saved.'),
    });
  }

  protected openCorrectForm(result: LaboratoryResult): void {
    this.correctForm.reset({
      numericResult: result.numericResult,
      textResult: result.textResult ?? '',
      abnormalFlag: result.abnormalFlag,
      criticalFlag: result.criticalFlag,
      interpretation: result.interpretation ?? '',
      comments: '',
    });
    this.correctingResult.set(result);
  }

  protected submitCorrect(id: string): void {
    if (this.correctForm.invalid) {
      return;
    }

    const value = this.correctForm.getRawValue();
    this.correcting.set(true);

    this.resultService
      .correct(id, {
        numericResult: value.numericResult,
        textResult: value.textResult || null,
        abnormalFlag: value.abnormalFlag,
        criticalFlag: value.criticalFlag,
        interpretation: value.interpretation || null,
        comments: value.comments || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Result corrected. The original stays on the record.');
          this.correcting.set(false);
          this.correctingResult.set(null);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to correct the result. No change was saved.');
          this.correcting.set(false);
        },
      });
  }

  protected acknowledgeCritical(result: LaboratoryResult): void {
    this.resultService.acknowledgeCritical(result.id).subscribe({
      next: () => {
        this.toastService.success('Critical result acknowledged.');
        this.load(true);
      },
      error: () => this.toastService.error('Failed to acknowledge the critical result. No change was saved.'),
    });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.results.set([]);
    }

    this.loading.set(true);

    this.resultService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.results.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load laboratory results.');
        this.loading.set(false);
      },
    });
  }
}
