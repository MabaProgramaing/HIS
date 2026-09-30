import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  AttachmentsComponent,
  GlAttachment,
  GlAttachmentUpload,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { PharmacyAttachment, PharmacyAttachmentService } from '../attachments/attachments.service';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { MedicationProduct } from '../products/product.models';
import { ProductService } from '../products/product.service';
import { PharmacyLookupComponent } from '../shared/pharmacy-lookup.component';
import { PharmacyLookupItem } from '../shared/pharmacy-reference.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  CompoundingOrder,
  NutritionAccessRoute,
  NutritionOrder,
  NutritionSafety,
  PreparationClinicalContext,
  PreparationLabValue,
  PreparationSafetyCheck,
  SafetyCheckStatus,
} from './compounding.models';
import { CompoundingService } from './compounding.service';
import { OncologyDoseBandCheck, OncologyDoseVerdict, OncologyProtocol } from './oncology.models';
import { OncologyProtocolService } from './oncology.service';

interface NutritionComponentRow {
  nutritionComponentItemId: string;
  componentName: string;
  amount: number;
  unitItemId: string;
  unitName: string;
  medicationProductId: string | null;
}

/**
 * Everything that has to be true about one compounding order before a batch is made (spec §35, §36).
 *
 * Patient parameters are imported from the chart rather than retyped, and they carry the time they
 * were measured; a pharmacist then verifies them, and any later change to the numbers clears that
 * verification. For a hazardous order the containment checklist lives here too, and for a nutrition
 * order the structured components and the totals the governed configuration makes of them.
 */
@Component({
  selector: 'his-pharmacy-compounding-order-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    AttachmentsComponent,
    DatePipe,
    FormsModule,
    PharmacyNavComponent,
    PharmacyLookupComponent,
    ButtonModule,
    DialogModule,
    InputNumberModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TagModule,
    TextareaModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="order-detail">
        @if (order(); as compoundingOrder) {
          <header class="order-detail__header">
            <div>
              <h1>{{ compoundingOrder.number }}</h1>
              <p class="order-detail__subtitle">
                {{ compoundingOrder.formulaName }} · v{{ compoundingOrder.formulaVersion }} ·
                {{ 'compounding.types.' + compoundingOrder.compoundingType | translate }}
              </p>
            </div>
            <p-tag
              [value]="'compounding.orderStatuses.' + compoundingOrder.status | translate"
              severity="secondary"
            />
          </header>

          <section class="order-detail__section">
            <div class="order-detail__section-header">
              <h2>{{ 'compounding.parameters.title' | translate }}</h2>
              @if (canPrepare()) {
                <p-button [text]="true" [label]="'compounding.parameters.edit' | translate" (onClick)="openParameters()" />
              }
            </div>

            @if (parameters(); as context) {
              <dl class="order-detail__grid">
                <div>
                  <dt>{{ 'compounding.parameters.weight' | translate }}</dt>
                  <dd>{{ context.weightKg ?? '—' }}</dd>
                </div>
                <div>
                  <dt>{{ 'compounding.parameters.height' | translate }}</dt>
                  <dd>{{ context.heightCm ?? '—' }}</dd>
                </div>
                <div>
                  <dt>{{ 'compounding.parameters.bsa' | translate }}</dt>
                  <dd>
                    {{ context.bodySurfaceAreaM2 ?? '—' }}
                    @if (context.bsaFormulaName) {
                      <span class="order-detail__meta"> · {{ context.bsaFormulaName }}</span>
                    }
                  </dd>
                </div>
                <div>
                  <dt>{{ 'compounding.parameters.measuredAt' | translate }}</dt>
                  <dd>{{ context.measuredAt ? (context.measuredAt | date: 'short') : '—' }}</dd>
                </div>
              </dl>

              @if (context.labValues.length > 0) {
                <p-table [value]="context.labValues" styleClass="pharmacy-table pharmacy-table--nested">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'compounding.parameters.labTest' | translate }}</th>
                      <th>{{ 'compounding.parameters.labValue' | translate }}</th>
                      <th>{{ 'compounding.parameters.observedAt' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-lab>
                    <tr>
                      <td>{{ lab.testName }}</td>
                      <td>
                        {{ lab.numericValue ?? lab.textValue }}{{ lab.unit ? ' ' + lab.unit : '' }}
                        @if (lab.isAbnormal) {
                          <p-tag severity="warn" [value]="'compounding.parameters.abnormal' | translate" />
                        }
                      </td>
                      <td>{{ lab.observedAt ? (lab.observedAt | date: 'short') : '—' }}</td>
                    </tr>
                  </ng-template>
                </p-table>
              }

              @if (context.isVerified) {
                <p-message severity="success" [closable]="false">
                  {{ 'compounding.parameters.verifiedBy' | translate }} {{ context.verifiedByName }} ·
                  {{ context.verifiedAt | date: 'short' }}
                </p-message>
              } @else {
                <p-message severity="warn" [closable]="false">{{ 'compounding.parameters.notVerified' | translate }}</p-message>
                @if (canPrepare()) {
                  <p-button [label]="'compounding.parameters.verify' | translate" (onClick)="verifyParameters()" />
                }
              }
            } @else {
              <p-message severity="info" [closable]="false">{{ 'compounding.parameters.none' | translate }}</p-message>
            }
          </section>

          <section class="order-detail__section">
            <div class="order-detail__section-header">
              <h2>{{ 'protocols.orderSection' | translate }}</h2>
              @if (canPrepare()) {
                <p-button [text]="true" [label]="'protocols.place' | translate" (onClick)="openPlacement()" />
              }
            </div>
            <p class="order-detail__hint">{{ 'protocols.orderHint' | translate }}</p>

            @if (doseChecks().length > 0) {
              <p-table [value]="doseChecks()" dataKey="id" styleClass="pharmacy-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'products.medication' | translate }}</th>
                    <th class="order-detail__num">{{ 'protocols.ordered' | translate }}</th>
                    <th class="order-detail__num">{{ 'protocols.allowed' | translate }}</th>
                    <th>{{ 'protocols.verdict' | translate }}</th>
                    <th>{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-check>
                  <tr>
                    <td>{{ check.medicationName }}</td>
                    <td class="order-detail__num">{{ check.orderedDose }} {{ check.doseUnitCode ?? '' }}</td>
                    <td class="order-detail__num">
                      @if (check.allowedMinimum !== null || check.allowedMaximum !== null) {
                        {{ check.allowedMinimum ?? '—' }}–{{ check.allowedMaximum ?? '—' }}
                      } @else {
                        —
                      }
                    </td>
                    <td>
                      <p-tag [severity]="verdictTone(check.verdict)" [value]="'protocols.verdicts.' + check.verdict | translate" />
                      @if (check.explanation) {
                        <div class="order-detail__meta">{{ check.explanation }}</div>
                      }
                      @if (check.overrideReasonName) {
                        <div class="order-detail__meta">{{ check.overrideReasonName }} · {{ check.overriddenByName }}</div>
                      }
                      @if (check.secondCheckByName) {
                        <div class="order-detail__meta">{{ 'protocols.secondCheckedBy' | translate }} {{ check.secondCheckByName }}</div>
                      }
                    </td>
                    <td>
                      @if (check.isOffProtocol && !check.overrideReasonName && canPrepare()) {
                        <p-button [text]="true" [label]="'protocols.explain' | translate" (onClick)="openDeviation(check)" />
                      }
                      @if (check.isOffProtocol && check.overrideReasonName && !check.secondCheckByName && canRelease()) {
                        <p-button [text]="true" [label]="'protocols.secondCheck' | translate" (onClick)="secondCheck(check)" />
                      }
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            } @else {
              <p-message severity="info" [closable]="false">{{ 'protocols.notPlaced' | translate }}</p-message>
            }
          </section>

          @if (compoundingOrder.compoundingType === 'Hazardous') {
            <section class="order-detail__section">
              <h2>{{ 'compounding.safety.title' | translate }}</h2>
              <p class="order-detail__hint">{{ 'compounding.safety.hint' | translate }}</p>

              <p-table [value]="safetyChecks()" styleClass="pharmacy-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'compounding.safety.check' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th>{{ 'compounding.safety.answeredBy' | translate }}</th>
                    <th>{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-check>
                  <tr>
                    <td>
                      {{ check.safetyCheckName }}
                      @if (check.isMandatory) {
                        <span aria-hidden="true"> *</span>
                      }
                    </td>
                    <td>
                      <p-tag
                        [severity]="safetyTone(check.status)"
                        [value]="'compounding.safety.statuses.' + check.status | translate"
                      />
                      @if (check.notes) {
                        <div class="order-detail__meta">{{ check.notes }}</div>
                      }
                    </td>
                    <td>
                      {{ check.confirmedByName || '—' }}
                      @if (check.confirmedAt) {
                        <div class="order-detail__meta">{{ check.confirmedAt | date: 'short' }}</div>
                      }
                    </td>
                    <td>
                      @if (check.status === 'Pending' && canPrepare()) {
                        <p-button
                          [text]="true"
                          [label]="'compounding.safety.confirm' | translate"
                          (onClick)="confirmCheck(check)"
                        />
                        <p-button
                          [text]="true"
                          severity="secondary"
                          [label]="'compounding.safety.notApplicable' | translate"
                          (onClick)="openNotApplicable(check)"
                        />
                      }
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="4" class="order-detail__empty">{{ 'compounding.safety.empty' | translate }}</td>
                  </tr>
                </ng-template>
              </p-table>
            </section>
          }

          @if (compoundingOrder.compoundingType === 'ParenteralNutrition') {
            <section class="order-detail__section">
              <div class="order-detail__section-header">
                <h2>{{ 'compounding.nutrition.title' | translate }}</h2>
                @if (canPrepare() && compoundingOrder.status === 'Requested') {
                  <p-button [text]="true" [label]="'compounding.nutrition.edit' | translate" (onClick)="openNutrition()" />
                }
              </div>

              @if (nutrition(); as nutritionOrder) {
                <p-table [value]="nutritionOrder.components" styleClass="pharmacy-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'compounding.nutrition.component' | translate }}</th>
                      <th>{{ 'compounding.nutrition.amount' | translate }}</th>
                      <th>{{ 'compounding.nutrition.profile' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-component>
                    <tr>
                      <td>{{ component.componentName }}</td>
                      <td>{{ component.amount }} {{ component.unitName }}</td>
                      <td>
                        @if (component.hasProfile) {
                          <p-tag severity="success" [value]="'compounding.nutrition.configured' | translate" />
                        } @else {
                          <p-tag severity="danger" [value]="'compounding.nutrition.unconfigured' | translate" />
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="3" class="order-detail__empty">{{ 'compounding.nutrition.empty' | translate }}</td>
                    </tr>
                  </ng-template>
                </p-table>

                @if (nutritionOrder.calculation.unconfiguredComponents.length > 0) {
                  <p-message severity="warn" [closable]="false">
                    {{ 'compounding.nutrition.cannotCalculate' | translate }}
                    {{ nutritionOrder.calculation.unconfiguredComponents.join(', ') }}
                  </p-message>
                } @else if (nutritionOrder.components.length > 0) {
                  <div class="pharmacy-kpi-grid">
                    <article class="pharmacy-kpi-card">
                      <div class="pharmacy-kpi-card__label">{{ 'compounding.nutrition.totalVolume' | translate }}</div>
                      <div class="pharmacy-kpi-card__value">{{ nutritionOrder.calculation.totalVolumeMl ?? '—' }}</div>
                    </article>
                    <article class="pharmacy-kpi-card">
                      <div class="pharmacy-kpi-card__label">{{ 'compounding.nutrition.totalKcal' | translate }}</div>
                      <div class="pharmacy-kpi-card__value">{{ nutritionOrder.calculation.totalKilocalories ?? '—' }}</div>
                    </article>
                    <article class="pharmacy-kpi-card">
                      <div class="pharmacy-kpi-card__label">{{ 'compounding.nutrition.osmolarity' | translate }}</div>
                      <div class="pharmacy-kpi-card__value">{{ nutritionOrder.calculation.osmolarityMOsmPerL ?? '—' }}</div>
                    </article>
                  </div>
                }

                <label class="order-detail__field" for="nutrition-access-route">
                  {{ 'compounding.nutrition.accessRoute' | translate }}
                  <p-select
                    inputId="nutrition-access-route"
                    [options]="accessRoutes"
                    [ngModel]="accessRoute()"
                    (ngModelChange)="onAccessRouteChange($event)"
                    optionLabel="label"
                    optionValue="value"
                    [showClear]="true"
                    [disabled]="!canPrepare()"
                    appendTo="body"
                    [placeholder]="'compounding.nutrition.accessRouteHint' | translate"
                  />
                </label>

                @for (check of nutritionSafety()?.checks ?? []; track check.limitType + (check.accessRoute ?? '')) {
                  <p-message [severity]="limitSeverity(check.outcome)" [closable]="false">
                    {{ check.message }}
                    @if (check.reference) {
                      <span class="order-detail__meta"> · {{ check.reference }}</span>
                    }
                  </p-message>
                }
              }
            </section>
          }
        }

        <p-dialog
          [(visible)]="parametersVisible"
          [modal]="true"
          [style]="{ width: '42rem' }"
          [header]="'compounding.parameters.title' | translate"
        >
          <div class="order-detail__form">
            <p class="order-detail__hint">{{ 'compounding.parameters.importHint' | translate }}</p>

            @if (chartAvailable()) {
              <p-button
                [text]="true"
                icon="pi pi-download"
                [label]="'compounding.parameters.importFromChart' | translate"
                (onClick)="importFromChart()"
              />
            }

            <div class="order-detail__grid">
              <label class="order-detail__field" for="parameters-weight">
                {{ 'compounding.parameters.weight' | translate }}
                <p-inputnumber inputId="parameters-weight" [(ngModel)]="formWeight" [min]="0" [maxFractionDigits]="2" />
              </label>
              <label class="order-detail__field" for="parameters-height">
                {{ 'compounding.parameters.height' | translate }}
                <p-inputnumber inputId="parameters-height" [(ngModel)]="formHeight" [min]="0" [maxFractionDigits]="2" />
              </label>
              <label class="order-detail__field" for="parameters-bsa">
                {{ 'compounding.parameters.bsa' | translate }}
                <p-inputnumber inputId="parameters-bsa" [(ngModel)]="formBsa" [min]="0" [maxFractionDigits]="3" />
              </label>
            </div>

            <his-pharmacy-lookup
              catalog="bsa-formula"
              [label]="'compounding.parameters.bsaFormula' | translate"
              [required]="formBsa() !== null"
              [(selected)]="formBsaFormula"
            />
            <p class="order-detail__hint">{{ 'compounding.parameters.bsaFormulaHint' | translate }}</p>

            <label class="order-detail__field" for="parameters-notes">
              {{ 'common.notes' | translate }}
              <textarea id="parameters-notes" pTextarea rows="2" [(ngModel)]="formNotes"></textarea>
            </label>

            @if (parametersError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="order-detail__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="parametersVisible.set(false)" />
              <p-button [disabled]="!canSaveParameters()" [label]="'common.save' | translate" (onClick)="saveParameters()" />
            </div>
          </div>
        </p-dialog>

        <p-dialog
          [(visible)]="notApplicableVisible"
          [modal]="true"
          [style]="{ width: '32rem' }"
          [header]="'compounding.safety.notApplicable' | translate"
        >
          <div class="order-detail__form">
            <label class="order-detail__field" for="not-applicable-reason">
              {{ 'compounding.safety.reason' | translate }} <span aria-hidden="true">*</span>
              <textarea id="not-applicable-reason" pTextarea rows="3" [(ngModel)]="notApplicableReason"></textarea>
            </label>
            <p class="order-detail__hint">{{ 'compounding.safety.notApplicableHint' | translate }}</p>

            <div class="order-detail__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="notApplicableVisible.set(false)" />
              <p-button
                [disabled]="notApplicableReason().trim().length === 0"
                [label]="'common.save' | translate"
                (onClick)="saveNotApplicable()"
              />
            </div>
          </div>
        </p-dialog>

        <p-dialog
          [(visible)]="nutritionVisible"
          [modal]="true"
          [style]="{ width: '46rem' }"
          [header]="'compounding.nutrition.title' | translate"
        >
          <div class="order-detail__form">
            <div class="order-detail__component-add">
              <his-pharmacy-lookup
                catalog="nutrition-component-type"
                [label]="'compounding.nutrition.component' | translate"
                [(selected)]="componentType"
              />
              <p-inputnumber
                [(ngModel)]="componentAmount"
                [min]="0"
                [maxFractionDigits]="6"
                [placeholder]="'compounding.nutrition.amount' | translate"
              />
              <his-pharmacy-lookup
                catalog="dose-unit"
                [label]="'compounding.nutrition.unit' | translate"
                [(selected)]="componentUnit"
              />
              <p-select
                [(ngModel)]="componentProductId"
                [options]="products()"
                optionLabel="brandNameEn"
                optionValue="id"
                [filter]="true"
                filterBy="brandNameEn"
                [showClear]="true"
                appendTo="body"
                [placeholder]="'compounding.selectProduct' | translate"
              />
              <p-button
                icon="pi pi-plus"
                [label]="'compounding.addIngredient' | translate"
                [disabled]="!canAddComponent()"
                (onClick)="addComponent()"
              />
            </div>

            <p-table [value]="componentRows()" styleClass="pharmacy-table pharmacy-table--nested">
              <ng-template #header>
                <tr>
                  <th>{{ 'compounding.nutrition.component' | translate }}</th>
                  <th>{{ 'compounding.nutrition.amount' | translate }}</th>
                  <th>{{ 'common.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-row let-index="rowIndex">
                <tr>
                  <td>{{ row.componentName }}</td>
                  <td>{{ row.amount }} {{ row.unitName }}</td>
                  <td>
                    <p-button
                      [text]="true"
                      severity="danger"
                      icon="pi pi-trash"
                      [ariaLabel]="'compounding.remove' | translate"
                      (onClick)="removeComponent(index)"
                    />
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr>
                  <td colspan="3" class="order-detail__empty">{{ 'compounding.nutrition.empty' | translate }}</td>
                </tr>
              </ng-template>
            </p-table>

            @if (nutritionError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="order-detail__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="nutritionVisible.set(false)" />
              <p-button
                [disabled]="componentRows().length === 0"
                [label]="'common.save' | translate"
                (onClick)="saveNutrition()"
              />
            </div>
          </div>
        </p-dialog>

        <p-dialog
          [visible]="placementVisible()"
          (visibleChange)="$event ? null : placementVisible.set(false)"
          [modal]="true"
          [style]="{ width: '34rem' }"
          [header]="'protocols.place' | translate"
        >
          <div class="order-detail__form">
            <p-message severity="info" [closable]="false">{{ 'protocols.placeHint' | translate }}</p-message>

            <label class="order-detail__field" for="placement-version">
              {{ 'protocols.protocol' | translate }} <span aria-hidden="true">*</span>
              <p-select
                inputId="placement-version"
                [options]="versionOptions()"
                [ngModel]="placementVersionId()"
                (ngModelChange)="placementVersionId.set($event)"
                optionLabel="label"
                optionValue="id"
                [filter]="true"
                filterBy="label"
                appendTo="body"
                [placeholder]="'protocols.selectProtocol' | translate"
              />
            </label>

            <label class="order-detail__field" for="placement-cycle">
              {{ 'protocols.cycleNumber' | translate }} <span aria-hidden="true">*</span>
              <p-inputnumber inputId="placement-cycle" [ngModel]="placementCycle()" (ngModelChange)="placementCycle.set($event)" [min]="1" />
            </label>

            <label class="order-detail__field" for="placement-day">
              {{ 'protocols.dayNumber' | translate }} <span aria-hidden="true">*</span>
              <p-inputnumber inputId="placement-day" [ngModel]="placementDay()" (ngModelChange)="placementDay.set($event)" [min]="1" />
            </label>

            @if (protocolError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="order-detail__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="placementVisible.set(false)" />
              <p-button [disabled]="placementVersionId() === null" [label]="'common.save' | translate" (onClick)="savePlacement()" />
            </div>
          </div>
        </p-dialog>

        <p-dialog
          [visible]="deviationVisible()"
          (visibleChange)="$event ? null : deviationVisible.set(false)"
          [modal]="true"
          [style]="{ width: '34rem' }"
          [header]="'protocols.explain' | translate"
        >
          <div class="order-detail__form">
            <p class="order-detail__hint">{{ 'protocols.explainHint' | translate }}</p>

            <his-pharmacy-lookup
              catalog="oncology-dose-deviation"
              [label]="'protocols.deviationReason' | translate"
              [required]="true"
              [(selected)]="deviationReason"
            />

            <label class="order-detail__field" for="deviation-notes">
              {{ 'common.notes' | translate }}
              <textarea pTextarea id="deviation-notes" rows="3" [ngModel]="deviationNotes()" (ngModelChange)="deviationNotes.set($event)"></textarea>
            </label>

            @if (protocolError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="order-detail__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="deviationVisible.set(false)" />
              <p-button [disabled]="deviationReason() === null" [label]="'common.save' | translate" (onClick)="saveDeviation()" />
            </div>
          </div>
        </p-dialog>
        <!-- The batch record a technician actually worked from (spec §44; HIS-092). Replacing one
             keeps the old version, because that is the one the question is about later. -->
        <section class="order-detail__section">
          <gl-attachments
            [attachments]="attachmentRows()"
            [canUpload]="canAttach()"
            [error]="attachmentError()"
            [heading]="'attachments.title' | translate"
            [uploadLabel]="'attachments.upload' | translate"
            [replaceLabel]="'attachments.replace' | translate"
            [downloadLabel]="'attachments.download' | translate"
            [emptyLabel]="'attachments.empty' | translate"
            [fileLabel]="'attachments.file' | translate"
            [kindLabel]="'attachments.kind' | translate"
            [versionLabel]="'attachments.version' | translate"
            [uploadedLabel]="'attachments.uploaded' | translate"
            [supersededLabel]="'attachments.superseded' | translate"
            [notScannedLabel]="'attachments.notScanned' | translate"
            [infectedLabel]="'attachments.infected' | translate"
            (upload)="onAttachmentUpload($event)"
            (download)="onAttachmentDownload($event)"
          />
        </section>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './order-detail.page.scss',
})
export class CompoundingOrderDetailPage {
  private readonly compoundingService = inject(CompoundingService);
  private readonly protocolService = inject(OncologyProtocolService);
  private readonly productService = inject(ProductService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly attachmentService = inject(PharmacyAttachmentService);

  readonly id = input.required<string>();

  // ---- Attachments (spec §44; HIS-092) ----------------------------------------------------------

  protected readonly attachments = signal<PharmacyAttachment[]>([]);

  protected readonly attachmentError = signal<string | null>(null);

  protected readonly canAttach = computed(() =>
    this.permissionService.hasPermission('pharmacy:attachments:write')
    && this.permissionService.hasPermission('pharmacy:compounding:prepare'));

  /** The shared panel speaks in files and versions; the classification label is ours to translate. */
  protected readonly attachmentRows = computed<GlAttachment[]>(() =>
    this.attachments().map((a) => ({
      id: a.id,
      fileName: a.fileName,
      contentType: a.contentType,
      fileSizeBytes: a.fileSizeBytes,
      version: a.version,
      isCurrent: a.isCurrent,
      classificationLabel: this.translate.instant('attachments.classifications.' + a.classification),
      uploadedAt: a.uploadedAt,
      uploadedByName: a.uploadedByName,
      effectiveDate: a.effectiveDate,
      description: a.description,
      scanStatus: a.scanStatus,
    })));

  protected loadAttachments(): void {
    this.attachmentService.list('CompoundingOrder', this.id(), true).subscribe({
      next: (rows) => this.attachments.set(rows),
      error: () => this.attachments.set([]),
    });
  }

  protected onAttachmentUpload(event: GlAttachmentUpload): void {
    this.attachmentError.set(null);

    this.attachmentService
      .upload('CompoundingOrder', this.id(), 'CompoundingWorksheet', event.file, event.replacesAttachmentId)
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('attachments.uploadedToast'));
          this.loadAttachments();
        },
        error: (error: { message?: string }) =>
          this.attachmentError.set(error?.message || this.translate.instant('attachments.uploadError')),
      });
  }

  protected onAttachmentDownload(attachment: GlAttachment): void {
    this.attachmentService.download(attachment.id).subscribe({
      next: (blob) => {
        // Handed to the browser rather than opened in a tab: a worksheet is a file somebody keeps,
        // and the server has already recorded that it left.
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = attachment.fileName;
        link.click();
        URL.revokeObjectURL(url);
      },
      error: (error: { message?: string }) =>
        this.attachmentError.set(error?.message || this.translate.instant('attachments.downloadError')),
    });
  }

  protected readonly order = signal<CompoundingOrder | null>(null);
  protected readonly parameters = signal<PreparationClinicalContext | null>(null);
  protected readonly safetyChecks = signal<PreparationSafetyCheck[]>([]);
  protected readonly nutrition = signal<NutritionOrder | null>(null);
  protected readonly products = signal<MedicationProduct[]>([]);

  protected readonly parametersVisible = signal(false);
  protected readonly parametersError = signal<string | null>(null);
  protected readonly formWeight = signal<number | null>(null);
  protected readonly formHeight = signal<number | null>(null);
  protected readonly formBsa = signal<number | null>(null);
  protected readonly formBsaFormula = signal<PharmacyLookupItem | null>(null);
  protected readonly formNotes = signal('');
  protected readonly formMeasuredAt = signal<string | null>(null);
  protected readonly formVitalSignsId = signal<string | null>(null);
  protected readonly formLabValues = signal<PreparationLabValue[]>([]);
  private readonly chartLabValues = signal<PreparationLabValue[]>([]);
  private readonly chartHeight = signal<number | null>(null);
  private readonly chartWeight = signal<number | null>(null);
  private readonly chartRecordedAt = signal<string | null>(null);
  private readonly chartVitalSignsId = signal<string | null>(null);

  protected readonly notApplicableVisible = signal(false);
  protected readonly notApplicableReason = signal('');
  private readonly notApplicableTargetId = signal<string | null>(null);

  protected readonly nutritionVisible = signal(false);
  protected readonly nutritionError = signal<string | null>(null);
  protected readonly componentRows = signal<NutritionComponentRow[]>([]);
  protected readonly componentType = signal<PharmacyLookupItem | null>(null);
  protected readonly componentUnit = signal<PharmacyLookupItem | null>(null);
  protected readonly componentAmount = signal<number | null>(null);
  protected readonly componentProductId = signal<string | null>(null);

  // TPN hard limits (HIS-114). The vein the bag is for, and what the governed ceilings make of it.
  protected readonly nutritionSafety = signal<NutritionSafety | null>(null);
  protected readonly accessRoute = signal<NutritionAccessRoute | null>(null);

  protected readonly accessRoutes = [
    { value: 'Peripheral' as NutritionAccessRoute, label: this.translate.instant('compounding.nutrition.routes.Peripheral') },
    { value: 'Central' as NutritionAccessRoute, label: this.translate.instant('compounding.nutrition.routes.Central') },
  ];

  // Oncology protocols (HIS-113). The placement and the dose verdicts it produces.
  protected readonly protocols = signal<OncologyProtocol[]>([]);
  protected readonly doseChecks = signal<OncologyDoseBandCheck[]>([]);
  protected readonly placementVisible = signal(false);
  protected readonly placementVersionId = signal<string | null>(null);
  protected readonly placementCycle = signal<number>(1);
  protected readonly placementDay = signal<number>(1);
  protected readonly deviationVisible = signal(false);
  protected readonly deviationCheckId = signal<string | null>(null);
  protected readonly deviationReason = signal<PharmacyLookupItem | null>(null);
  protected readonly deviationNotes = signal('');
  protected readonly protocolError = signal<string | null>(null);

  /** Only published versions are offered: a draft regimen is a proposal, and the server refuses it anyway. */
  protected readonly versionOptions = computed(() =>
    this.protocols().flatMap((protocol) =>
      protocol.versions
        .filter((version) => version.status === 'Published')
        .map((version) => ({
          id: version.id,
          label: `${protocol.code} · v${version.version} · ${version.cycleLengthDays}d`,
        })),
    ),
  );

  protected readonly canPrepare = computed(() => this.permissionService.hasPermission('pharmacy:compounding:prepare'));

  protected readonly canRelease = computed(() => this.permissionService.hasPermission('pharmacy:compounding:release'));
  protected readonly chartAvailable = computed(() => this.chartVitalSignsId() !== null || this.chartLabValues().length > 0);

  constructor() {
    queueMicrotask(() => {
      this.load();
      this.loadAttachments();
    });
  }

  protected limitSeverity(outcome: string): 'success' | 'error' | 'warn' | 'info' {
    switch (outcome) {
      case 'WithinLimit':
        return 'success';
      case 'Breached':
        return 'error';
      case 'CannotEvaluate':
        return 'warn';
      default:
        return 'info';
    }
  }

  protected onAccessRouteChange(route: NutritionAccessRoute | null): void {
    this.accessRoute.set(route);

    this.compoundingService.setNutritionAccessRoute(this.id(), route).subscribe({
      // Re-read rather than guess: the ceiling that applies changed, so the verdicts did too.
      next: () => this.loadNutritionSafety(),
      error: (error: { message?: string }) =>
        this.toastService.error(error?.message || this.translate.instant('compounding.saveError')),
    });
  }

  private loadNutritionSafety(): void {
    this.compoundingService.nutritionSafety(this.id()).subscribe({
      next: (safety) => this.nutritionSafety.set(safety),
      error: () => this.nutritionSafety.set(null),
    });
  }

  protected verdictTone(verdict: OncologyDoseVerdict): 'success' | 'danger' | 'warn' | 'secondary' {
    switch (verdict) {
      case 'WithinBand':
        return 'success';
      case 'BelowBand':
      case 'AboveBand':
        return 'danger';
      case 'NoBandForThisDay':
        return 'warn';
      default:
        return 'secondary';
    }
  }

  protected openPlacement(): void {
    this.protocolError.set(null);
    this.placementVisible.set(true);

    if (this.protocols().length === 0) {
      this.protocolService.protocols({ publishedVersionsOnly: true }).subscribe({
        next: (rows) => this.protocols.set(rows),
        error: () => this.protocols.set([]),
      });
    }
  }

  protected savePlacement(): void {
    const versionId = this.placementVersionId();

    if (!versionId) {
      return;
    }

    this.protocolError.set(null);

    this.protocolService
      .place(this.id(), {
        oncologyProtocolVersionId: versionId,
        cycleNumber: this.placementCycle(),
        dayNumber: this.placementDay(),
      })
      .subscribe({
        next: (checks) => {
          this.doseChecks.set(checks);
          this.placementVisible.set(false);

          // The toast says what the regimen made of the doses, not merely that the placement saved:
          // a cytotoxic outside its band is the whole reason for placing the order.
          const off = checks.filter((check) => check.isOffProtocol).length;

          if (off > 0) {
            this.toastService.warning(this.translate.instant('protocols.offProtocolToast', { count: off }));
          } else {
            this.toastService.success(this.translate.instant('protocols.placedToast'));
          }
        },
        error: (error: { message?: string }) =>
          this.protocolError.set(error?.message || this.translate.instant('protocols.placeError')),
      });
  }

  protected openDeviation(check: OncologyDoseBandCheck): void {
    this.protocolError.set(null);
    this.deviationCheckId.set(check.id);
    this.deviationReason.set(null);
    this.deviationNotes.set('');
    this.deviationVisible.set(true);
  }

  protected saveDeviation(): void {
    const checkId = this.deviationCheckId();
    const reason = this.deviationReason();

    if (!checkId || !reason) {
      return;
    }

    this.protocolError.set(null);

    this.protocolService.recordDeviation(checkId, { reasonItemId: reason.id, notes: this.deviationNotes() || null }).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('protocols.deviationToast'));
        this.deviationVisible.set(false);
        this.loadDoseChecks();
      },
      error: (error: { message?: string }) =>
        this.protocolError.set(error?.message || this.translate.instant('protocols.deviationError')),
    });
  }

  protected secondCheck(check: OncologyDoseBandCheck): void {
    this.protocolService.secondCheck(check.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('protocols.secondCheckToast'));
        this.loadDoseChecks();
      },
      error: (error: { message?: string }) =>
        this.toastService.error(error?.message || this.translate.instant('protocols.deviationError')),
    });
  }

  private loadDoseChecks(): void {
    this.protocolService.doseChecks(this.id()).subscribe({
      next: (rows) => this.doseChecks.set(rows),
      error: () => this.doseChecks.set([]),
    });
  }

  protected safetyTone(status: SafetyCheckStatus): 'success' | 'warn' | 'secondary' {
    switch (status) {
      case 'Confirmed':
        return 'success';
      case 'Pending':
        return 'warn';
      default:
        return 'secondary';
    }
  }

  protected openParameters(): void {
    const context = this.parameters();

    this.parametersError.set(null);
    this.formWeight.set(context?.weightKg ?? null);
    this.formHeight.set(context?.heightCm ?? null);
    this.formBsa.set(context?.bodySurfaceAreaM2 ?? null);
    this.formBsaFormula.set(
      context?.bsaFormulaItemId
        ? { id: context.bsaFormulaItemId, code: '', nameEn: context.bsaFormulaName ?? '', nameAr: null }
        : null,
    );
    this.formNotes.set(context?.notes ?? '');
    this.formMeasuredAt.set(context?.measuredAt ?? null);
    this.formVitalSignsId.set(context?.sourceVitalSignsId ?? null);
    this.formLabValues.set(context?.labValues ?? []);
    this.parametersVisible.set(true);
  }

  /** Carries the chart values across with the time they were taken, not the time they were copied. */
  protected importFromChart(): void {
    this.formHeight.set(this.chartHeight());
    this.formWeight.set(this.chartWeight());
    this.formMeasuredAt.set(this.chartRecordedAt());
    this.formVitalSignsId.set(this.chartVitalSignsId());
    this.formLabValues.set(this.chartLabValues());
  }

  protected canSaveParameters(): boolean {
    // Mirrors the server rule: a body surface area without the formula behind it is a number nobody
    // can check.
    return this.formBsa() === null || this.formBsaFormula() !== null;
  }

  protected saveParameters(): void {
    if (!this.canSaveParameters()) {
      return;
    }

    this.compoundingService
      .saveParameters(this.id(), {
        heightCm: this.formHeight(),
        weightKg: this.formWeight(),
        measuredAt: this.formMeasuredAt(),
        sourceVitalSignsId: this.formVitalSignsId(),
        bodySurfaceAreaM2: this.formBsa(),
        bsaFormulaItemId: this.formBsaFormula()?.id ?? null,
        labValues: this.formLabValues().map((lab) => ({
          testName: lab.testName,
          numericValue: lab.numericValue,
          textValue: lab.textValue,
          unit: lab.unit,
          observedAt: lab.observedAt,
          isAbnormal: lab.isAbnormal,
          laboratoryResultId: lab.laboratoryResultId,
          labTestDefinitionId: null,
        })),
        notes: this.formNotes().trim() || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('compounding.parameters.savedToast'));
          this.parametersVisible.set(false);
          this.load();
        },
        error: (error: { message?: string }) =>
          this.parametersError.set(error?.message || this.translate.instant('compounding.saveError')),
      });
  }

  protected verifyParameters(): void {
    this.compoundingService.verifyParameters(this.id(), crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('compounding.parameters.verifiedToast'));
        this.load();
      },
      error: (error: { message?: string }) =>
        this.toastService.error(error?.message || this.translate.instant('compounding.saveError')),
    });
  }

  protected confirmCheck(check: PreparationSafetyCheck): void {
    this.compoundingService.answerSafetyCheck(check.id, 'Confirmed', null).subscribe({
      next: () => this.load(),
      error: (error: { message?: string }) =>
        this.toastService.error(error?.message || this.translate.instant('compounding.saveError')),
    });
  }

  protected openNotApplicable(check: PreparationSafetyCheck): void {
    this.notApplicableTargetId.set(check.id);
    this.notApplicableReason.set('');
    this.notApplicableVisible.set(true);
  }

  protected saveNotApplicable(): void {
    const id = this.notApplicableTargetId();
    const reason = this.notApplicableReason().trim();

    if (!id || reason.length === 0) {
      return;
    }

    this.compoundingService.answerSafetyCheck(id, 'NotApplicable', reason).subscribe({
      next: () => {
        this.notApplicableVisible.set(false);
        this.load();
      },
      error: (error: { message?: string }) =>
        this.toastService.error(error?.message || this.translate.instant('compounding.saveError')),
    });
  }

  protected openNutrition(): void {
    this.nutritionError.set(null);
    this.componentRows.set(
      (this.nutrition()?.components ?? []).map((component) => ({
        nutritionComponentItemId: component.nutritionComponentItemId,
        componentName: component.componentName,
        amount: component.amount,
        unitItemId: component.unitItemId,
        unitName: component.unitName,
        medicationProductId: component.medicationProductId,
      })),
    );
    this.componentType.set(null);
    this.componentUnit.set(null);
    this.componentAmount.set(null);
    this.componentProductId.set(null);
    this.nutritionVisible.set(true);
  }

  protected canAddComponent(): boolean {
    return this.componentType() !== null && this.componentUnit() !== null && (this.componentAmount() ?? 0) > 0;
  }

  protected addComponent(): void {
    const type = this.componentType();
    const unit = this.componentUnit();
    const amount = this.componentAmount();

    if (!type || !unit || !amount) {
      return;
    }

    this.componentRows.set([
      ...this.componentRows(),
      {
        nutritionComponentItemId: type.id,
        componentName: type.nameEn,
        amount,
        unitItemId: unit.id,
        unitName: unit.nameEn,
        medicationProductId: this.componentProductId(),
      },
    ]);

    this.componentType.set(null);
    this.componentUnit.set(null);
    this.componentAmount.set(null);
    this.componentProductId.set(null);
  }

  protected removeComponent(index: number): void {
    this.componentRows.set(this.componentRows().filter((_, position) => position !== index));
  }

  protected saveNutrition(): void {
    this.compoundingService
      .saveNutrition(
        this.id(),
        this.componentRows().map((row, index) => ({
          nutritionComponentItemId: row.nutritionComponentItemId,
          amount: row.amount,
          unitItemId: row.unitItemId,
          medicationProductId: row.medicationProductId,
          displayOrder: index,
          notes: null,
        })),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('compounding.nutrition.savedToast'));
          this.nutritionVisible.set(false);
          this.load();
        },
        error: (error: { message?: string }) =>
          this.nutritionError.set(error?.message || this.translate.instant('compounding.saveError')),
      });
  }

  protected load(): void {
    this.compoundingService.order(this.id()).subscribe({
      next: (found) => {
        this.order.set(found);

        if (found?.patientId) {
          this.loadChartParameters(found.patientId);
        }

        if (found?.compoundingType === 'Hazardous') {
          this.loadSafetyChecks();
        }

        if (found?.compoundingType === 'ParenteralNutrition') {
          this.loadNutrition();
          this.loadNutritionSafety();
          this.accessRoute.set(found.nutritionAccessRoute ?? null);
        }
      },
      error: () => this.toastService.error(this.translate.instant('compounding.loadError')),
    });

    this.compoundingService.parameters(this.id()).subscribe({
      next: (context) => this.parameters.set(context),
      error: () => this.parameters.set(null),
    });

    this.productService.list({ isActive: true, limit: 200 }).subscribe({
      next: (rows) => this.products.set(rows),
      error: () => this.products.set([]),
    });

    this.loadDoseChecks();
  }

  private loadSafetyChecks(): void {
    this.compoundingService.safetyChecks(this.id()).subscribe({
      next: (rows) => this.safetyChecks.set(rows),
      error: () => this.safetyChecks.set([]),
    });
  }

  private loadNutrition(): void {
    this.compoundingService.nutrition(this.id()).subscribe({
      next: (order) => this.nutrition.set(order),
      error: () => this.nutrition.set(null),
    });
  }

  private loadChartParameters(patientId: string): void {
    this.compoundingService.chartParameters(patientId).subscribe({
      next: (chart) => {
        this.chartHeight.set(chart.heightCm);
        this.chartWeight.set(chart.weightKg);
        this.chartRecordedAt.set(chart.recordedAt);
        this.chartVitalSignsId.set(chart.vitalSignsId);
        this.chartLabValues.set(chart.recentLabValues);
      },
      error: () => {
        this.chartLabValues.set([]);
        this.chartVitalSignsId.set(null);
      },
    });
  }
}
