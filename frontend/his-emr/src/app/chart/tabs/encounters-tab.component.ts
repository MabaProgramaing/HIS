import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { ENCOUNTER_TYPE_OPTIONS, Encounter, EncounterType } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';

@Component({
  selector: 'his-emr-encounters-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe],
  template: `
    <div class="encounters-tab">
      <section class="encounters-tab__form">
        <h2>Open Encounter</h2>
        <form [formGroup]="form" (ngSubmit)="openEncounter()">
          <label class="encounters-tab__field">
            Type
            <select formControlName="encounterType">
              @for (option of encounterTypeOptions; track option) {
                <option [ngValue]="option">{{ option }}</option>
              }
            </select>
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
          <table class="encounters-tab__table">
            <thead>
              <tr><th>Date</th><th>Type</th><th>Reason</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody>
              @for (encounter of encounters(); track encounter.id) {
                <tr>
                  <td>{{ encounter.startedAt | slice: 0 : 10 }}</td>
                  <td>{{ encounter.encounterType }}</td>
                  <td>{{ encounter.reason }}</td>
                  <td>{{ encounter.status }}</td>
                  <td>
                    @if (encounter.status === 'InProgress' || encounter.status === 'Planned') {
                      <gl-button variant="secondary" (pressed)="complete(encounter)">Complete</gl-button>
                      <gl-button variant="danger" (pressed)="cancel(encounter)">Cancel</gl-button>
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
          }
        }
      </section>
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

  protected readonly encounterTypeOptions = ENCOUNTER_TYPE_OPTIONS;

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    encounterType: ['Outpatient' as EncounterType, Validators.required],
    reason: ['', Validators.required],
    chiefComplaint: [''],
    facility: ['', Validators.required],
    department: [''],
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
    this.encounterService.complete(encounter.id).subscribe({
      next: () => {
        this.toastService.success('Encounter completed.');
        this.load(true);
      },
      error: () => this.toastService.error('Failed to complete encounter.'),
    });
  }

  protected cancel(encounter: Encounter): void {
    const reason = prompt('Cancellation reason:');

    if (!reason) {
      return;
    }

    this.encounterService.cancel(encounter.id, reason).subscribe({
      next: () => {
        this.toastService.success('Encounter cancelled.');
        this.load(true);
      },
      error: () => this.toastService.error('Failed to cancel encounter.'),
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
