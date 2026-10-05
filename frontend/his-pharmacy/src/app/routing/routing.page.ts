import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { PharmacyLocation } from '../locations/location.models';
import { LocationService } from '../locations/location.service';
import { MedicationConceptLookup } from '../medications/medication.models';
import { OrderPriority, WardSummary } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { MedicationPickerComponent } from '../shared/medication-picker.component';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  AfterHoursEvent,
  EncounterTypeCode,
  RoutedMedicationClass,
  RoutingOutcome,
  RoutingRule,
  describeRule,
  targetHoldsClass,
  outcomeTone,
} from './routing.models';
import { PharmacyRoutingService } from './routing.service';

/**
 * Service routing and the after-hours report (spec §4, §14; HIS-091).
 *
 * The "test an order" panel is the part that makes the rules editable in practice. A person who can
 * see that rule 20 would have sent this to the theatre satellite will write rule 20; one who has to
 * find out by dispensing will leave the rules alone and keep assigning orders by hand.
 */
@Component({
  selector: 'his-pharmacy-routing-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DatePipe,
    DialogModule,
    FormsModule,
    InputNumberModule,
    InputTextModule,
    MedicationPickerComponent,
    MessageModule,
    PharmacyNavComponent,
    SelectModule,
    TableModule,
    TabsModule,
    TagModule,
    TextareaModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="routing">
        <header class="routing__header">
          <div>
            <h1>{{ 'routing.title' | translate }}</h1>
            <p class="routing__subtitle">{{ 'routing.subtitle' | translate }}</p>
          </div>
          <div class="routing__header-actions">
            @if (canGovern()) {
              <p-button icon="pi pi-plus" [label]="'routing.newRule' | translate" (onClick)="openEditor(null)" />
            }
            <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          </div>
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <p-tabs value="rules">
          <p-tablist>
            <p-tab value="rules">{{ 'routing.rulesTab' | translate }}</p-tab>
            <p-tab value="afterHours">{{ 'routing.afterHoursTab' | translate }}</p-tab>
          </p-tablist>

          <p-tabpanels>
            <p-tabpanel value="rules">
              <p-message severity="info" [closable]="false">{{ 'routing.firstMatchWins' | translate }}</p-message>

              <p-table [value]="rules()" dataKey="id" [loading]="loading()" styleClass="pharmacy-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'routing.sequence' | translate }}</th>
                    <th>{{ 'routing.rule' | translate }}</th>
                    <th>{{ 'routing.condition' | translate }}</th>
                    <th>{{ 'routing.requiresOpen' | translate }}</th>
                    <th></th>
                  </tr>
                </ng-template>
                <ng-template #body let-row>
                  <tr>
                    <td>{{ row.sequence }}</td>
                    <td>{{ row.name }}</td>
                    <td>{{ describe(row) }}</td>
                    <td>
                      @if (row.requiresTargetOpen) {
                        <p-tag severity="secondary" [value]="'routing.onlyWhenOpen' | translate" />
                      } @else {
                        —
                      }
                    </td>
                    <td class="routing__row-actions">
                      @if (canGovern()) {
                        <p-button icon="pi pi-pencil" [text]="true" [label]="'routing.edit' | translate" (onClick)="openEditor(row)" />
                        <p-button
                          icon="pi pi-ban"
                          [text]="true"
                          severity="danger"
                          [label]="'routing.deactivate' | translate"
                          (onClick)="deactivate(row)"
                        />
                      }
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="5">{{ 'routing.noRules' | translate }}</td>
                  </tr>
                </ng-template>
              </p-table>

              <!-- Test an order: the difference between a rules editor somebody trusts and one they
                   are afraid of. -->
              <section class="routing__test">
                <h2>{{ 'routing.testTitle' | translate }}</h2>

                <div class="routing__test-inputs">
                  <label for="test-encounter">{{ 'routing.encounterType' | translate }}</label>
                  <p-select
                    inputId="test-encounter"
                    [options]="encounterTypes()"
                    [(ngModel)]="testEncounterType"
                    optionLabel="label"
                    optionValue="value"
                    [showClear]="true"
                  />

                  <label for="test-priority">{{ 'routing.priority' | translate }}</label>
                  <p-select
                    inputId="test-priority"
                    [options]="priorities()"
                    [(ngModel)]="testPriority"
                    optionLabel="label"
                    optionValue="value"
                  />

                  <label for="test-ward">{{ 'routing.ward' | translate }}</label>
                  <p-select
                    inputId="test-ward"
                    [options]="wards()"
                    [(ngModel)]="testWardId"
                    optionLabel="nameEn"
                    optionValue="id"
                    [showClear]="true"
                    [filter]="true"
                  />
                </div>
                <div class="routing__test-medication">
                  <his-pharmacy-medication-picker
                    [label]="'routing.testMedication' | translate"
                    [hint]="'routing.testMedicationHint' | translate"
                    [ngModel]="testMedication()"
                    (ngModelChange)="testMedication.set($event)"
                  />

                  <p-button
                    [label]="'routing.test' | translate"
                    icon="pi pi-play"
                    [loading]="testing()"
                    (onClick)="test()"
                  />
                </div>

                @if (outcome(); as result) {
                  <p-message [severity]="result.pharmacyLocationId ? 'success' : 'warn'" [closable]="false">
                    {{ result.reason }}
                  </p-message>

                  @if (result.pharmacyLocationName) {
                    <p class="routing__meta">
                      <p-tag [severity]="toneOf(result)" [value]="result.pharmacyLocationName" />
                      @if (result.wasAfterHoursFallback) {
                        {{ 'routing.viaFallback' | translate }}
                      }
                    </p>
                  }
                }
              </section>
            </p-tabpanel>

            <p-tabpanel value="afterHours">
              <p-message severity="info" [closable]="false">{{ 'routing.afterHoursNotice' | translate }}</p-message>

              <p-table [value]="afterHours()" dataKey="id" [loading]="loading()" styleClass="pharmacy-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'routing.when' | translate }}</th>
                    <th>{{ 'routing.who' | translate }}</th>
                    <th>{{ 'routing.action' | translate }}</th>
                    <th>{{ 'routing.location' | translate }}</th>
                    <th>{{ 'routing.reason' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-row>
                  <tr>
                    <td>{{ row.occurredAt | date: 'yyyy-MM-dd HH:mm' }}</td>
                    <td>{{ row.userName }}</td>
                    <td>
                      {{ 'routing.actions.' + row.action | translate }}
                      @if (row.medicationDisplay) {
                        <span class="routing__meta">{{ row.medicationDisplay }}</span>
                      }
                    </td>
                    <td>
                      {{ row.pharmacyLocationName }}
                      @if (row.hoursSummary) {
                        <span class="routing__meta">{{ row.hoursSummary }}</span>
                      }
                    </td>
                    <td>{{ row.overrideReasonName || '—' }}</td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="5">{{ 'routing.noAfterHours' | translate }}</td>
                  </tr>
                </ng-template>
              </p-table>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </div>

      <p-dialog
        [visible]="editorOpen()"
        (visibleChange)="editorOpen.set($event)"
        [modal]="true"
        [style]="{ width: '40rem' }"
        [breakpoints]="{ '640px': '96vw' }"
        [header]="(editingId() ? 'routing.editRule' : 'routing.newRule') | translate"
      >
        <div class="routing__form">
          <div class="routing__grid">
            <label class="routing__field" for="rule-sequence">
              <span>{{ 'routing.sequenceLabel' | translate }} <span aria-hidden="true">*</span></span>
              <p-inputnumber inputId="rule-sequence" [min]="0" [max]="9999" [useGrouping]="false" [ngModel]="ruleSequence()" (ngModelChange)="ruleSequence.set($event)" />
            </label>
            <label class="routing__field routing__field--wide" for="rule-name">
              <span>{{ 'routing.ruleName' | translate }} <span aria-hidden="true">*</span></span>
              <input id="rule-name" pInputText maxlength="200" [ngModel]="ruleName()" (ngModelChange)="ruleName.set($event)" />
            </label>
          </div>

          <fieldset class="routing__when">
            <legend>{{ 'routing.whenLegend' | translate }}</legend>
            <p class="routing__meta">{{ 'routing.whenHint' | translate }}</p>
            <div class="routing__grid">
              <label class="routing__field" for="rule-encounter">
                <span>{{ 'routing.encounterType' | translate }}</span>
                <p-select inputId="rule-encounter" appendTo="body" [options]="encounterTypes()" optionLabel="label" optionValue="value" [showClear]="true" [placeholder]="'routing.anyValue' | translate" [ngModel]="ruleEncounterType()" (ngModelChange)="ruleEncounterType.set($event)" />
              </label>
              <label class="routing__field" for="rule-priority">
                <span>{{ 'routing.priority' | translate }}</span>
                <p-select inputId="rule-priority" appendTo="body" [options]="priorities()" optionLabel="label" optionValue="value" [showClear]="true" [placeholder]="'routing.anyValue' | translate" [ngModel]="rulePriority()" (ngModelChange)="rulePriority.set($event)" />
              </label>
              <label class="routing__field" for="rule-class">
                <span>{{ 'routing.medicationClass' | translate }}</span>
                <p-select inputId="rule-class" appendTo="body" [options]="classes()" optionLabel="label" optionValue="value" [ngModel]="ruleClass()" (ngModelChange)="onClassChange($event)" />
              </label>
              <label class="routing__field" for="rule-ward">
                <span>{{ 'routing.ward' | translate }}</span>
                <p-select inputId="rule-ward" appendTo="body" [options]="wards()" optionLabel="nameEn" optionValue="id" [showClear]="true" [filter]="true" [placeholder]="'routing.anyValue' | translate" [ngModel]="ruleWardId()" (ngModelChange)="ruleWardId.set($event)" />
              </label>
            </div>
          </fieldset>

          <label class="routing__field" for="rule-target">
            <span>{{ 'routing.target' | translate }} <span aria-hidden="true">*</span></span>
            <p-select inputId="rule-target" appendTo="body" [options]="targetOptions()" optionLabel="nameEn" optionValue="id" [filter]="true" [ngModel]="ruleTargetId()" (ngModelChange)="ruleTargetId.set($event)" />
            @if (ruleClass() !== 'Any') {
              <small class="routing__meta">{{ 'routing.targetFiltered' | translate }}</small>
            }
          </label>

          <div class="routing__check">
            <p-checkbox inputId="rule-open" [binary]="true" [ngModel]="ruleRequiresOpen()" (ngModelChange)="ruleRequiresOpen.set($event)" />
            <label for="rule-open">{{ 'routing.requiresOpenLabel' | translate }}</label>
          </div>

          <label class="routing__field" for="rule-notes">
            <span>{{ 'routing.notes' | translate }}</span>
            <textarea id="rule-notes" pTextarea rows="2" maxlength="1000" [ngModel]="ruleNotes()" (ngModelChange)="ruleNotes.set($event)"></textarea>
          </label>

          @if (editorError(); as message) {
            <p-message severity="error" [closable]="false">{{ message }}</p-message>
          }

          <div class="routing__actions">
            <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="editorOpen.set(false)" />
            <p-button [label]="'common.save' | translate" [loading]="saving()" [disabled]="!canSave() || saving()" (onClick)="save()" />
          </div>
        </div>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './routing.page.scss',
})
export class RoutingPage {
  private readonly routing = inject(PharmacyRoutingService);
  private readonly locationService = inject(LocationService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly queueService = inject(QueueService);
  private readonly confirmDialogService = inject(ConfirmDialogService);

  protected readonly wards = signal<WardSummary[]>([]);
  protected readonly testMedication = signal<MedicationConceptLookup | null>(null);
  protected testWardId: string | null = null;

  // ---- Rule editor ----
  protected readonly editorOpen = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly ruleSequence = signal<number | null>(null);
  protected readonly ruleName = signal('');
  protected readonly ruleEncounterType = signal<EncounterTypeCode | null>(null);
  protected readonly rulePriority = signal<OrderPriority | null>(null);
  protected readonly ruleClass = signal<RoutedMedicationClass>('Any');
  protected readonly ruleWardId = signal<string | null>(null);
  protected readonly ruleTargetId = signal<string | null>(null);
  protected readonly ruleRequiresOpen = signal(true);
  protected readonly ruleNotes = signal('');
  protected readonly editorError = signal<string | null>(null);
  protected readonly saving = signal(false);

  /** Only the locations that may hold the class: the server refuses the others, so they are not offered. */
  protected readonly targetOptions = computed(() => this.locations().filter((l) => targetHoldsClass(l, this.ruleClass())));

  protected readonly canSave = computed(
    () =>
      this.ruleSequence() !== null &&
      this.ruleName().trim().length > 0 &&
      this.ruleTargetId() !== null &&
      this.targetOptions().some((l) => l.id === this.ruleTargetId()),
  );

  protected readonly rules = signal<RoutingRule[]>([]);
  protected readonly afterHours = signal<AfterHoursEvent[]>([]);
  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly outcome = signal<RoutingOutcome | null>(null);
  protected readonly loading = signal(false);
  protected readonly testing = signal(false);
  protected readonly error = signal<string | null>(null);

  protected testEncounterType: EncounterTypeCode | null = null;
  protected testPriority: OrderPriority = 'Routine';

  protected readonly canGovern = computed(() => this.permissions.hasPermission('pharmacy:routing:govern'));

  protected readonly describe = describeRule;
  protected readonly toneOf = outcomeTone;

  /** Every encounter kind the server routes on, labelled in the reader's language. */
  protected readonly encounterTypes = computed(() => {
    this.translate.currentLang();
    return ENCOUNTER_TYPES.map((value) => ({ value, label: this.translate.instant(`routing.encounterTypes.${value}`) }));
  });

  protected readonly priorities = computed(() => {
    this.translate.currentLang();
    return PRIORITIES.map((value) => ({ value, label: this.translate.instant(`queue.priorities.${value}`) }));
  });

  protected readonly classes = computed(() => {
    this.translate.currentLang();
    return MEDICATION_CLASSES.map((value) => ({ value, label: this.translate.instant(`routing.classes.${value}`) }));
  });

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.routing.rules().subscribe({
      next: (rows) => {
        this.rules.set(rows);
        this.loading.set(false);
      },
      error: (error: { message?: string }) => {
        this.error.set(error?.message || this.translate.instant('routing.loadError'));
        this.loading.set(false);
      },
    });

    this.routing.afterHours().subscribe({
      next: (rows) => this.afterHours.set(rows),
      error: () => this.afterHours.set([]),
    });

    this.locationService.list({ isActive: true }).subscribe({
      next: (rows) => this.locations.set(rows),
      error: () => this.locations.set([]),
    });

    this.queueService.wards().subscribe({
      next: (rows) => this.wards.set(rows),
      error: () => this.wards.set([]),
    });
  }

  protected openEditor(rule: RoutingRule | null): void {
    const nextSequence = this.rules().reduce((max, r) => Math.max(max, r.sequence), 0) + 10;
    this.editingId.set(rule?.id ?? null);
    this.ruleSequence.set(rule?.sequence ?? Math.min(nextSequence, 9999));
    this.ruleName.set(rule?.name ?? '');
    this.ruleEncounterType.set(rule?.encounterType ?? null);
    this.rulePriority.set(rule?.priority ?? null);
    this.ruleClass.set(rule?.medicationClass ?? 'Any');
    this.ruleWardId.set(rule?.wardId ?? null);
    this.ruleTargetId.set(rule?.targetPharmacyLocationId ?? null);
    this.ruleRequiresOpen.set(rule?.requiresTargetOpen ?? true);
    this.ruleNotes.set(rule?.notes ?? '');
    this.editorError.set(null);
    this.editorOpen.set(true);
  }

  protected onClassChange(value: RoutedMedicationClass): void {
    this.ruleClass.set(value);

    // A target that cannot hold the new class is no longer an answer; make the person choose again.
    if (!this.targetOptions().some((l) => l.id === this.ruleTargetId())) {
      this.ruleTargetId.set(null);
    }
  }

  protected save(): void {
    const sequence = this.ruleSequence();
    const target = this.ruleTargetId();

    if (!this.canSave() || sequence === null || !target) {
      return;
    }

    this.saving.set(true);
    this.editorError.set(null);

    this.routing
      .saveRule({
        id: this.editingId(),
        sequence,
        name: this.ruleName().trim(),
        targetPharmacyLocationId: target,
        encounterType: this.ruleEncounterType(),
        priority: this.rulePriority(),
        medicationClass: this.ruleClass(),
        wardId: this.ruleWardId(),
        requiresTargetOpen: this.ruleRequiresOpen(),
        notes: this.ruleNotes().trim() || null,
      })
      .subscribe({
        next: () => {
          this.saving.set(false);
          this.editorOpen.set(false);
          this.toastService.success(this.translate.instant('routing.saved'));
          this.load();
        },
        error: (error: { message?: string }) => {
          this.saving.set(false);
          this.editorError.set(error?.message || this.translate.instant('routing.saveError'));
        },
      });
  }

  protected test(): void {
    this.testing.set(true);

    this.routing
      .test({
        encounterType: this.testEncounterType,
        priority: this.testPriority,
        medicationConceptId: this.testMedication()?.id ?? null,
        wardId: this.testWardId,
      })
      .subscribe({
        next: (outcome) => {
          this.outcome.set(outcome);
          this.testing.set(false);
        },
        error: (error: { message?: string }) => {
          this.testing.set(false);
          this.error.set(error?.message || this.translate.instant('routing.testError'));
        },
      });
  }

  protected async deactivate(rule: RoutingRule): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('routing.deactivateConfirmTitle'),
      message: this.translate.instant('routing.deactivateConfirmMessage', { name: rule.name }),
      confirmLabel: this.translate.instant('routing.deactivate'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.routing.deactivateRule(rule.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('routing.deactivated'));
        this.load();
      },
      error: (error: { message?: string }) =>
        this.error.set(error?.message || this.translate.instant('routing.deactivateError')),
    });
  }
}

const ENCOUNTER_TYPES: EncounterTypeCode[] = ['Inpatient', 'Outpatient', 'Emergency', 'DayCase', 'Telemedicine', 'HomeCare'];
const PRIORITIES: OrderPriority[] = ['Routine', 'Urgent', 'Stat'];
const MEDICATION_CLASSES: RoutedMedicationClass[] = ['Any', 'Controlled', 'Hazardous', 'Compounded', 'HighAlert', 'RestrictedAntimicrobial'];
