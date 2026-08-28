import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { InputTextModule } from 'primeng/inputtext';
import { InputNumberModule } from 'primeng/inputnumber';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { Immunization, ImmunizationService } from '../../immunizations/immunization.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';

@Component({
  selector: 'his-emr-immunizations-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, InputNumberModule, ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, TableModule, ClinicalLookupComponent, SectionCardComponent, EmptyStateComponent],
  template: `
    <div class="immunizations-tab">
      @if (dueImmunizations().length > 0) {
        <his-emr-section heading="Next dose due" [count]="dueImmunizations().length">
          <p-table [value]="dueImmunizations()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>Vaccine</th>
                <th>Last dose</th>
                <th>Dose #</th>
                <th>Due</th>
              </tr>
            </ng-template>
            <ng-template #body let-immunization>
              <tr class="gl-row--warning">
                <td class="immunizations-tab__name">{{ immunization.vaccineName }}</td>
                <td>{{ immunization.administeredAt | slice: 0 : 10 }}</td>
                <td class="gl-numeric">{{ immunization.doseNumber ?? '—' }}</td>
                <td>{{ immunization.nextDoseDueOn }}</td>
              </tr>
            </ng-template>
          </p-table>
        </his-emr-section>
      }

      <his-emr-section heading="Immunization history" [count]="loading() ? null : immunizations().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? 'Cancel' : 'Record immunization' }}
          </gl-button>
        }

        @if (formOpen()) {
        <form class="immunizations-tab__inline-form" [formGroup]="form" (ngSubmit)="record()">
          <his-emr-clinical-lookup [source]="vaccineSource" label="Vaccine" [required]="true"
            [item]="vaccineItem()" (itemChange)="vaccineItem.set($event)" />
          @if (!vaccineItem()) {
            <gl-input label="Vaccine (other — not in catalog)" formControlName="vaccineName" />
          }

          <label class="immunizations-tab__field" for="immunizations-tab-dose-number">
            Dose Number
            <p-inputnumber inputId="immunizations-tab-dose-number" formControlName="doseNumber" [min]="1" />
          </label>

          <gl-input label="Dose" formControlName="dose" />

          <his-emr-clinical-lookup [source]="routeSource" label="Route"
            [item]="routeItem()" (itemChange)="routeItem.set($event)" />

          <gl-input label="Site" formControlName="site" />
          <gl-input label="Manufacturer" formControlName="manufacturer" />
          <gl-input label="Batch Number" formControlName="batchNumber" />

          <label class="immunizations-tab__field">
            Next Dose Due
            <input pInputText type="date" formControlName="nextDoseDueOn" />
          </label>

          <gl-input label="Notes" formControlName="notes" />

          <gl-button [loading]="recording()" [disabled]="!canRecord()" (pressed)="record()">Record Immunization</gl-button>
        </form>
        }

        @if (loading()) {
          <p class="immunizations-tab__meta">Loading immunizations…</p>
        } @else if (immunizations().length === 0) {
          <his-emr-empty
            message="No immunizations recorded."
            hint="An empty record is not evidence the patient is unvaccinated — ask and record what they have had."
            [actionLabel]="canWrite() && !formOpen() ? 'Record immunization' : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="immunizations()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>Date</th>
                <th>Vaccine</th>
                <th>Dose #</th>
                <th>Dose</th>
                <th>Route</th>
                <th>Site</th>
                <th>Manufacturer</th>
                <th>Batch</th>
                <th>Next due</th>
              </tr>
            </ng-template>
            <ng-template #body let-immunization>
              <tr>
                <td>{{ immunization.administeredAt | slice: 0 : 10 }}</td>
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

  protected readonly immunizations = signal<Immunization[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:immunizations:write'));

  protected readonly dueImmunizations = computed(() =>
    this.immunizations().filter(
      (immunization) => immunization.nextDoseDueOn !== null && immunization.nextDoseDueOn <= this.today,
    ),
  );

  private readonly today = new Date().toISOString().slice(0, 10);
  protected readonly recording = signal(false);

  protected readonly vaccineSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'vaccine' };
  protected readonly routeSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'route' };
  protected readonly vaccineItem = signal<ClinicalLookupItem | null>(null);
  protected readonly routeItem = signal<ClinicalLookupItem | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    vaccineName: [''],
    doseNumber: [null as number | null],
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
    return this.vaccineItem() !== null || this.form.getRawValue().vaccineName.trim().length > 0;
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
        dose: value.dose || null,
        routeItemId: this.routeItem()?.id ?? null,
        site: value.site || null,
        manufacturer: value.manufacturer || null,
        batchNumber: value.batchNumber || null,
        nextDoseDueOn: value.nextDoseDueOn || null,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Immunization recorded.');
          this.vaccineItem.set(null);
          this.routeItem.set(null);
          this.form.reset({
            vaccineName: '', doseNumber: null, dose: '', site: '', manufacturer: '', batchNumber: '',
            nextDoseDueOn: '', notes: '',
          });
          this.recording.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to record immunization.');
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
