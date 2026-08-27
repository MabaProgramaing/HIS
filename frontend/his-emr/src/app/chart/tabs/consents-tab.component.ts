import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { ConsentGivenBy, ConsentService, PatientConsent } from '../../consents/consent.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';

@Component({
  selector: 'his-emr-consents-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, SelectModule, TableModule, ClinicalLookupComponent],
  template: `
    <div class="consents-tab">
      <section class="consents-tab__form">
        <h2>Capture Consent</h2>
        <form [formGroup]="form" (ngSubmit)="capture()">
          <his-emr-clinical-lookup [source]="consentTypeSource" label="Consent Type" [required]="true"
            [item]="consentTypeItem()" (itemChange)="consentTypeItem.set($event)" />
          @if (!consentTypeItem()) {
            <gl-input label="Consent Type (other — not in catalog)" formControlName="consentTypeName" />
          }

          <label class="consents-tab__field" for="consents-tab-given-by">
            Given By
            <p-select inputId="consents-tab-given-by" formControlName="givenBy" [options]="givenByOptions" />
          </label>

          @if (form.value.givenBy === 'Guardian') {
            <gl-input label="Guardian Name" formControlName="guardianName" />
          }

          <gl-input label="Witness Name" formControlName="witnessName" />
          <gl-input label="Signature Reference" formControlName="signatureReference" />
          <gl-input label="Notes" formControlName="notes" />

          <gl-button [loading]="acting()" [disabled]="!canCapture()" (pressed)="capture()">Capture Consent</gl-button>
        </form>
      </section>

      <section>
        <h2>Consents</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (consents().length === 0) {
          <p class="consents-tab__empty">No consents recorded.</p>
        } @else {
          <p-table [value]="consents()">
            <ng-template #header>
              <tr><th>Date</th><th>Type</th><th>Given By</th><th>Witness</th><th>Status</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-consent>
              <tr>
                <td>{{ consent.consentedAt | slice: 0 : 16 }}</td>
                <td>{{ consent.consentTypeName }} (v{{ consent.version }})</td>
                <td>{{ consent.givenBy }}{{ consent.guardianName ? ' — ' + consent.guardianName : '' }}</td>
                <td>{{ consent.witnessName ?? '—' }}</td>
                <td>{{ consent.status }}</td>
                <td>
                  @if (consent.status === 'Active') {
                    <gl-button variant="danger" (pressed)="withdraw(consent)">Withdraw</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </section>
    </div>
  `,
})
export class ConsentsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly consentService = inject(ConsentService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly consents = signal<PatientConsent[]>([]);
  protected readonly loading = signal(false);
  protected readonly acting = signal(false);

  protected readonly givenByOptions: ConsentGivenBy[] = ['Patient', 'Guardian'];
  protected readonly consentTypeSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'consent-type' };
  protected readonly consentTypeItem = signal<ClinicalLookupItem | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    consentTypeName: [''],
    givenBy: ['Patient' as ConsentGivenBy, Validators.required],
    guardianName: [''],
    witnessName: [''],
    signatureReference: [''],
    notes: [''],
  });

  ngOnInit(): void {
    this.load();
  }

  protected canCapture(): boolean {
    const value = this.form.getRawValue();
    const hasType = this.consentTypeItem() !== null || value.consentTypeName.trim().length > 0;
    const guardianOk = value.givenBy !== 'Guardian' || value.guardianName.trim().length > 0;
    return hasType && guardianOk;
  }

  protected capture(): void {
    if (!this.canCapture()) {
      return;
    }

    const value = this.form.getRawValue();
    this.acting.set(true);

    this.consentService
      .capture({
        patientId: this.patientId,
        consentTypeName: this.consentTypeItem() ? null : value.consentTypeName,
        givenBy: value.givenBy,
        consentTypeItemId: this.consentTypeItem()?.id ?? null,
        guardianName: value.guardianName || null,
        witnessName: value.witnessName || null,
        signatureReference: value.signatureReference || null,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Consent captured.');
          this.consentTypeItem.set(null);
          this.form.reset({ consentTypeName: '', givenBy: 'Patient', guardianName: '', witnessName: '', signatureReference: '', notes: '' });
          this.acting.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to capture consent.');
          this.acting.set(false);
        },
      });
  }

  protected withdraw(consent: PatientConsent): void {
    this.consentService.withdraw(consent.id).subscribe({
      next: () => {
        this.toastService.success('Consent withdrawn.');
        this.load();
      },
      error: () => this.toastService.error('Failed to withdraw consent.'),
    });
  }

  private load(): void {
    this.loading.set(true);

    this.consentService.listForPatient(this.patientId).subscribe({
      next: (consents) => {
        this.consents.set(consents);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load consents.');
        this.loading.set(false);
      },
    });
  }
}
