import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import {
  ENCOUNTER_DISPOSITION_OPTIONS,
  ENCOUNTER_TYPE_OPTIONS,
  Encounter,
  EncounterDispositionType,
  EncounterType,
} from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';

@Component({
  selector: 'his-emr-encounters-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, SelectModule, TableModule, ClinicalLookupComponent],
  template: `
    <div class="encounters-tab">
      <section class="encounters-tab__form">
        <h2>Open Encounter</h2>
        <form [formGroup]="form" (ngSubmit)="openEncounter()">
          <label class="encounters-tab__field" for="encounters-tab-type">
            Type
            <p-select inputId="encounters-tab-type" formControlName="encounterType" [options]="encounterTypeOptions" />
          </label>
          <gl-input label="Reason" formControlName="reason" />
          <gl-input label="Chief Complaint" formControlName="chiefComplaint" />
          <gl-input label="Facility" formControlName="facility" />
          <gl-input label="Department" formControlName="department" />
          <gl-button [loading]="opening()" [disabled]="form.invalid" (pressed)="openEncounter()">
            Open Encounter
          </gl-button>
        </form>
      </section>

      <section>
        <h2>Encounters</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (encounters().length === 0) {
          <p class="encounters-tab__empty">No encounters recorded.</p>
        } @else {
          <p-table [value]="encounters()">
            <ng-template #header>
              <tr><th>Date</th><th>Type</th><th>Reason</th><th>Status</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-encounter>
              <tr>
                <td>{{ encounter.startedAt | slice: 0 : 10 }}</td>
                <td>{{ encounter.encounterType }}</td>
                <td>{{ encounter.reason }}</td>
                <td>{{ encounter.status }}</td>
                <td>
                  @if (encounter.status === 'InProgress' || encounter.status === 'Planned') {
                    <gl-button variant="secondary" (pressed)="complete(encounter)">Complete</gl-button>
                    <gl-button variant="danger" (pressed)="openCancelForm(encounter)">Cancel</gl-button>
                    @if (encounter.encounterType === 'Inpatient') {
                      <gl-button variant="secondary" (pressed)="openTransferForm(encounter)">Transfer</gl-button>
                    }
                  }
                  @if (encounter.disposition) {
                    <div class="encounters-tab__disposition">{{ encounter.disposition }}</div>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
          }
        }
      </section>

      @if (cancellingEncounter(); as encounter) {
        <section class="encounters-tab__inline-form">
          <h3>Cancel Encounter</h3>
          <form [formGroup]="cancelForm" (ngSubmit)="submitCancel(encounter.id)">
            <his-emr-clinical-lookup [source]="cancelReasonSource" label="Reason" [required]="true"
              [item]="cancelReasonItem()" (itemChange)="cancelReasonItem.set($event)" />
            @if (!cancelReasonItem()) {
              <gl-input label="Reason (other — free text)" formControlName="reason" />
            }
            <gl-button [loading]="cancelling()" [disabled]="!canCancel()" (pressed)="submitCancel(encounter.id)">Submit</gl-button>
            <gl-button variant="secondary" (pressed)="cancellingEncounter.set(null)">Close</gl-button>
          </form>
        </section>
      }

      @if (transferringEncounter(); as encounter) {
        <section class="encounters-tab__inline-form">
          <h3>Transfer — {{ encounter.department ?? 'Unassigned' }} / {{ encounter.location ?? 'Unassigned' }}</h3>
          <form [formGroup]="transferForm" (ngSubmit)="submitTransfer(encounter.id)">
            <gl-input label="New Department" formControlName="department" />
            <gl-input label="New Location" formControlName="location" />
            <gl-input label="Reason" formControlName="reason" />
            <gl-button [loading]="transferring()" [disabled]="transferForm.invalid" (pressed)="submitTransfer(encounter.id)">
              Submit
            </gl-button>
            <gl-button variant="secondary" (pressed)="transferringEncounter.set(null)">Cancel</gl-button>
          </form>
        </section>
      }

      @if (completingEncounter(); as encounter) {
        <section class="encounters-tab__inline-form">
          <h3>Complete — {{ encounter.reason }}</h3>
          <form [formGroup]="completeForm" (ngSubmit)="submitComplete(encounter.id)">
            <label class="encounters-tab__field" for="encounters-tab-disposition">
              Disposition
              <p-select inputId="encounters-tab-disposition" formControlName="disposition" [options]="dispositionOptions" />
            </label>
            <gl-input label="Disposition Notes" formControlName="dispositionNotes" />
            <gl-button [loading]="completing()" (pressed)="submitComplete(encounter.id)">Complete Encounter</gl-button>
            <gl-button variant="secondary" (pressed)="completingEncounter.set(null)">Cancel</gl-button>
          </form>
        </section>
      }
    </div>
  `,
})
export class EncountersTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly opening = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly transferringEncounter = signal<Encounter | null>(null);
  protected readonly cancellingEncounter = signal<Encounter | null>(null);
  protected readonly cancelling = signal(false);
  protected readonly cancelReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-cancellation' };
  protected readonly cancelReasonItem = signal<ClinicalLookupItem | null>(null);
  protected readonly transferring = signal(false);
  protected readonly completingEncounter = signal<Encounter | null>(null);
  protected readonly completing = signal(false);

  protected readonly encounterTypeOptions = ENCOUNTER_TYPE_OPTIONS;
  protected readonly dispositionOptions = ENCOUNTER_DISPOSITION_OPTIONS;

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    encounterType: ['Outpatient' as EncounterType, Validators.required],
    reason: ['', Validators.required],
    chiefComplaint: [''],
    facility: ['', Validators.required],
    department: [''],
  });

  protected readonly cancelForm = this.formBuilder.nonNullable.group({
    reason: [''],
  });

  protected readonly transferForm = this.formBuilder.nonNullable.group({
    department: [''],
    location: [''],
    reason: ['', Validators.required],
  });

  protected readonly completeForm = this.formBuilder.nonNullable.group({
    disposition: ['' as EncounterDispositionType | ''],
    dispositionNotes: [''],
  });

  ngOnInit(): void {
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected openEncounter(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.opening.set(true);

    this.encounterService
      .open({
        patientId: this.patientId,
        encounterType: value.encounterType,
        reason: value.reason,
        facility: value.facility,
        chiefComplaint: value.chiefComplaint || null,
        department: value.department || null,
        providerId: null,
        location: null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Encounter opened.');
          this.form.reset({ encounterType: 'Outpatient', reason: '', chiefComplaint: '', facility: '', department: '' });
          this.opening.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to open encounter.');
          this.opening.set(false);
        },
      });
  }

  protected complete(encounter: Encounter): void {
    if (encounter.encounterType === 'Emergency' || encounter.encounterType === 'Inpatient') {
      this.completeForm.reset({ disposition: '', dispositionNotes: '' });
      this.completingEncounter.set(encounter);
      return;
    }

    this.encounterService.complete(encounter.id).subscribe({
      next: () => {
        this.toastService.success('Encounter completed.');
        this.load(true);
      },
      error: () => this.toastService.error('Failed to complete encounter.'),
    });
  }

  protected submitComplete(id: string): void {
    const value = this.completeForm.getRawValue();
    this.completing.set(true);

    this.encounterService.complete(id, value.disposition || null, value.dispositionNotes || null).subscribe({
      next: () => {
        this.toastService.success('Encounter completed.');
        this.completing.set(false);
        this.completingEncounter.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to complete encounter.');
        this.completing.set(false);
      },
    });
  }

  protected openCancelForm(encounter: Encounter): void {
    this.cancelForm.reset({ reason: '' });
    this.cancelReasonItem.set(null);
    this.cancellingEncounter.set(encounter);
    this.transferringEncounter.set(null);
  }

  protected canCancel(): boolean {
    return this.cancelReasonItem() !== null || this.cancelForm.getRawValue().reason.trim().length > 0;
  }

  protected submitCancel(id: string): void {
    if (!this.canCancel()) {
      return;
    }

    this.cancelling.set(true);

    const reason = this.cancelReasonItem()?.nameEn ?? this.cancelForm.getRawValue().reason;

    this.encounterService.cancel(id, reason).subscribe({
      next: () => {
        this.toastService.success('Encounter cancelled.');
        this.cancelling.set(false);
        this.cancellingEncounter.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to cancel encounter.');
        this.cancelling.set(false);
      },
    });
  }

  protected openTransferForm(encounter: Encounter): void {
    this.transferForm.reset({ department: '', location: '', reason: '' });
    this.transferringEncounter.set(encounter);
  }

  protected submitTransfer(id: string): void {
    if (this.transferForm.invalid) {
      return;
    }

    const value = this.transferForm.getRawValue();
    this.transferring.set(true);

    this.encounterService.transfer(id, value.department || null, value.location || null, value.reason).subscribe({
      next: () => {
        this.toastService.success('Encounter transferred.');
        this.transferring.set(false);
        this.transferringEncounter.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to transfer encounter.');
        this.transferring.set(false);
      },
    });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.encounters.set([]);
    }

    this.loading.set(true);

    this.encounterService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.encounters.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load encounters.');
        this.loading.set(false);
      },
    });
  }
}
