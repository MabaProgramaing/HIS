import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { InputTextModule } from 'primeng/inputtext';
import { InputNumberModule } from 'primeng/inputnumber';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, PermissionService, ToastService, localDateKey } from '@greenland/his-shared';
import { Immunization, ImmunizationService } from '../../immunizations/immunization.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrWhenPipe } from '../../shared/local-time';

@Component({
  selector: 'his-emr-immunizations-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, TranslatePipe, InputTextModule, InputNumberModule, ReactiveFormsModule, ButtonComponent, InputComponent, TableModule, ClinicalLookupComponent, SectionCardComponent, EmptyStateComponent],
  template: `
    <div class="immunizations-tab">
      @if (dueImmunizations().length > 0) {
        <his-emr-section [heading]="'emr.s.nextDoseDue' | translate" [count]="dueImmunizations().length">
          <p-table [value]="dueImmunizations()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.vaccine' | translate }}</th>
                <th>{{ 'emr.s.lastDose' | translate }}</th>
                <th>{{ 'emr.s.dose2' | translate }}</th>
                <th>{{ 'emr.s.due' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-immunization>
              <tr class="gl-row--warning">
                <td class="immunizations-tab__name">{{ immunization.vaccineName }}</td>
                <td>{{ immunization.administeredAt | emrWhen: 'date' }}</td>
                <td class="gl-numeric">{{ immunization.doseNumber ?? '—' }}</td>
                <td>{{ immunization.nextDoseDueOn }}</td>
              </tr>
            </ng-template>
          </p-table>
        </his-emr-section>
      }

      <his-emr-section [heading]="'emr.s.immunizationHistory' | translate" [count]="loading() ? null : immunizations().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.recordImmunization2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
        <form class="immunizations-tab__inline-form" [formGroup]="form" (ngSubmit)="record()">
          <his-emr-clinical-lookup [source]="vaccineSource" [label]="'emr.s.vaccine' | translate" [required]="true"
            [item]="vaccineItem()" (itemChange)="vaccineItem.set($event)" />
          @if (!vaccineItem()) {
            <gl-input [label]="'emr.s.vaccineOtherNotInCatalog' | translate" formControlName="vaccineName" />
          }

          <label class="immunizations-tab__field" for="immunizations-tab-dose-number">
            {{ 'emr.s.doseNumber' | translate }}
            <p-inputnumber inputId="immunizations-tab-dose-number" formControlName="doseNumber" [min]="1" />
          </label>

          <!-- Coded dose and site (structured-data policy §1/§16); free text only when the catalog has no fit. -->
          <label class="immunizations-tab__field" for="immunizations-tab-dose-value">
            {{ 'emr.s.doseValue' | translate }}
            <p-inputnumber inputId="immunizations-tab-dose-value" formControlName="doseValue" [min]="0"
              [minFractionDigits]="0" [maxFractionDigits]="4" />
          </label>
          <his-emr-clinical-lookup [source]="doseUnitSource" [label]="'emr.s.doseUnit' | translate"
            [item]="doseUnitItem()" (itemChange)="doseUnitItem.set($event)" />
          @if (!doseUnitItem()) {
            <gl-input [label]="'emr.s.doseOtherFreeText' | translate" formControlName="dose" />
          }

          <his-emr-clinical-lookup [source]="routeSource" [label]="'emr.s.route' | translate"
            [item]="routeItem()" (itemChange)="routeItem.set($event)" />

          <his-emr-clinical-lookup [source]="siteSource" [label]="'emr.s.site' | translate"
            [item]="siteItem()" (itemChange)="siteItem.set($event)" />
          @if (!siteItem()) {
            <gl-input [label]="'emr.s.siteOtherNotInCatalog' | translate" formControlName="site" />
          }
          <gl-input [label]="'emr.s.manufacturer' | translate" formControlName="manufacturer" />
          <gl-input [label]="'emr.s.batchNumber' | translate" formControlName="batchNumber" />

          <label class="immunizations-tab__field">
            {{ 'emr.s.nextDoseDue2' | translate }}
            <input pInputText type="date" formControlName="nextDoseDueOn" />
          </label>

          <gl-input [label]="'emr.s.notes' | translate" formControlName="notes" />

          <gl-button [loading]="recording()" [disabled]="!canRecord()" (pressed)="record()">{{ 'emr.s.recordImmunization' | translate }}</gl-button>
        </form>
        }

        @if (loading()) {
          <p class="immunizations-tab__meta">{{ 'emr.s.loadingImmunizations' | translate }}</p>
        } @else if (immunizations().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noImmunizationsRecorded' | translate"
            [hint]="'emr.s.immunizationsEmptyHint' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.recordImmunization2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="immunizations()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.date' | translate }}</th>
                <th>{{ 'emr.s.vaccine' | translate }}</th>
                <th>{{ 'emr.s.dose2' | translate }}</th>
                <th>{{ 'emr.s.dose' | translate }}</th>
                <th>{{ 'emr.s.route' | translate }}</th>
                <th>{{ 'emr.s.site' | translate }}</th>
                <th>{{ 'emr.s.manufacturer' | translate }}</th>
                <th>{{ 'emr.s.batch' | translate }}</th>
                <th>{{ 'emr.s.nextDue' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-immunization>
              <tr>
                <td>{{ immunization.administeredAt | emrWhen: 'date' }}</td>
                <td class="immunizations-tab__name">{{ immunization.vaccineName }}</td>
                <td class="gl-numeric">{{ immunization.doseNumber ?? '—' }}</td>
                <td>{{ immunization.dose ?? '—' }}</td>
                <td>{{ immunization.route ?? '—' }}</td>
                <td>{{ immunization.site ?? '—' }}</td>
                <td>{{ immunization.manufacturer ?? '—' }}</td>
                <td class="immunizations-tab__code">{{ immunization.batchNumber ?? '—' }}</td>
                <td>{{ immunization.nextDoseDueOn ?? '—' }}</td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>
    </div>
  `,
})
export class ImmunizationsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly immunizationService = inject(ImmunizationService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly immunizations = signal<Immunization[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:immunizations:write'));

  protected readonly dueImmunizations = computed(() =>
    this.immunizations().filter(
      (immunization) => immunization.nextDoseDueOn !== null && immunization.nextDoseDueOn <= this.today,
    ),
  );

  private readonly today = localDateKey();
  protected readonly recording = signal(false);

  protected readonly vaccineSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'vaccine' };
  protected readonly routeSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'route' };
  protected readonly vaccineItem = signal<ClinicalLookupItem | null>(null);
  protected readonly routeItem = signal<ClinicalLookupItem | null>(null);
  protected readonly doseUnitSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'dose-unit' };
  protected readonly siteSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'anatomical-site' };
  protected readonly doseUnitItem = signal<ClinicalLookupItem | null>(null);
  protected readonly siteItem = signal<ClinicalLookupItem | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    vaccineName: [''],
    doseNumber: [null as number | null],
    doseValue: [null as number | null],
    dose: [''],
    site: [''],
    manufacturer: [''],
    batchNumber: [''],
    nextDoseDueOn: [''],
    notes: [''],
  });

  ngOnInit(): void {
    this.load();
  }

  protected canRecord(): boolean {
    const value = this.form.getRawValue();
    const hasVaccine = this.vaccineItem() !== null || value.vaccineName.trim().length > 0;
    // A coded dose needs both halves; the backend refuses a value without a unit and vice versa.
    const doseComplete = (value.doseValue === null) === (this.doseUnitItem() === null);
    return hasVaccine && doseComplete;
  }

  protected record(): void {
    if (!this.canRecord()) {
      return;
    }

    const value = this.form.getRawValue();
    this.recording.set(true);

    this.immunizationService
      .record({
        patientId: this.patientId,
        vaccineName: this.vaccineItem() ? null : value.vaccineName,
        administeredAt: new Date().toISOString(),
        vaccineItemId: this.vaccineItem()?.id ?? null,
        doseNumber: value.doseNumber,
        doseValue: this.doseUnitItem() ? value.doseValue : null,
        doseUnitItemId: this.doseUnitItem()?.id ?? null,
        dose: this.doseUnitItem() ? null : value.dose || null,
        routeItemId: this.routeItem()?.id ?? null,
        siteItemId: this.siteItem()?.id ?? null,
        site: this.siteItem() ? null : value.site || null,
        manufacturer: value.manufacturer || null,
        batchNumber: value.batchNumber || null,
        nextDoseDueOn: value.nextDoseDueOn || null,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.immunizationRecorded'));
          this.vaccineItem.set(null);
          this.routeItem.set(null);
          this.doseUnitItem.set(null);
          this.siteItem.set(null);
          this.form.reset({
            vaccineName: '', doseNumber: null, doseValue: null, dose: '', site: '', manufacturer: '', batchNumber: '',
            nextDoseDueOn: '', notes: '',
          });
          this.recording.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToRecordImmunization'));
          this.recording.set(false);
        },
      });
  }

  private load(): void {
    this.loading.set(true);

    this.immunizationService.listForPatient(this.patientId).subscribe({
      next: (immunizations) => {
        this.immunizations.set(immunizations);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load immunizations.');
        this.loading.set(false);
      },
    });
  }
}
