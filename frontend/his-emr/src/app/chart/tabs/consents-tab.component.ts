import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { ConsentGivenBy, ConsentService, PatientConsent } from '../../consents/consent.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe } from '../../shared/enum-label';
import { EmrWhenPipe } from '../../shared/local-time';

@Component({
  selector: 'his-emr-consents-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, EmrEnumPipe, TranslatePipe, ReactiveFormsModule, ButtonComponent, InputComponent, SelectModule, TableModule, ClinicalLookupComponent, SectionCardComponent, StatusBadgeComponent, EmptyStateComponent],
  template: `
    <div class="consents-tab">
      <his-emr-section [heading]="'emr.s.consentsInForce' | translate" [count]="loading() ? null : activeConsents().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.captureConsent2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
        <form class="consents-tab__inline-form" [formGroup]="form" (ngSubmit)="capture()">
          <his-emr-clinical-lookup [source]="consentTypeSource" [label]="'emr.s.consentType' | translate" [required]="true"
            [item]="consentTypeItem()" (itemChange)="consentTypeItem.set($event)" />
          @if (!consentTypeItem()) {
            <gl-input [label]="'emr.s.consentTypeOtherNotInCatalog' | translate" formControlName="consentTypeName" />
          }

          <label class="consents-tab__field" for="consents-tab-given-by">
            {{ 'emr.s.givenBy2' | translate }}
            <p-select inputId="consents-tab-given-by" formControlName="givenBy" [options]="givenByOptions">
              <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
              <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
            </p-select>
          </label>

          @if (form.value.givenBy === 'Guardian') {
            <gl-input [label]="'emr.s.guardianName' | translate" formControlName="guardianName" />
          }

          <gl-input [label]="'emr.s.witnessName' | translate" formControlName="witnessName" />
          <gl-input [label]="'emr.s.signatureReference' | translate" formControlName="signatureReference" />
          <gl-input [label]="'emr.s.notes' | translate" formControlName="notes" />

          <gl-button [loading]="acting()" [disabled]="!canCapture()" (pressed)="capture()">{{ 'emr.s.captureConsent' | translate }}</gl-button>
        </form>
        }

        @if (loading()) {
          <p class="consents-tab__meta">{{ 'emr.s.loadingConsents' | translate }}</p>
        } @else if (activeConsents().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noConsentIsCurrentlyInForce' | translate"
            [hint]="'emr.s.proceduresAndRestrictedServicesNeedARecorded' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.captureConsent2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="activeConsents()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.consent' | translate }}</th>
                <th>{{ 'emr.s.version' | translate }}</th>
                <th>{{ 'emr.s.givenBy' | translate }}</th>
                <th>{{ 'emr.s.witness' | translate }}</th>
                <th>{{ 'emr.s.date' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th class="consents-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-consent>
              <tr>
                <td class="consents-tab__name">{{ consent.consentTypeName }}</td>
                <td class="consents-tab__code">v{{ consent.version }}</td>
                <td>{{ consent.givenBy | emrEnum }}{{ consent.guardianName ? ' — ' + consent.guardianName : '' }}</td>
                <td>{{ consent.witnessName ?? '—' }}</td>
                <td>{{ consent.consentedAt | emrWhen }}</td>
                <td><his-emr-status-badge [value]="consent.status" /></td>
                <td class="consents-tab__actions-col">
                  @if (canWrite()) {
                    <gl-button variant="danger" (pressed)="withdraw(consent)">{{ 'emr.s.withdraw' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      @if (pastConsents().length > 0) {
        <his-emr-section [heading]="'emr.s.withdrawnExpiredConsents' | translate" [count]="pastConsents().length">
          <p-table [value]="pastConsents()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.consent' | translate }}</th>
                <th>{{ 'emr.s.version' | translate }}</th>
                <th>{{ 'emr.s.givenBy' | translate }}</th>
                <th>{{ 'emr.s.date' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-consent>
              <tr class="gl-row--inactive">
                <td>{{ consent.consentTypeName }}</td>
                <td class="consents-tab__code">v{{ consent.version }}</td>
                <td>{{ consent.givenBy | emrEnum }}</td>
                <td>{{ consent.consentedAt | emrWhen }}</td>
                <td><his-emr-status-badge [value]="consent.status" /></td>
              </tr>
            </ng-template>
          </p-table>
        </his-emr-section>
      }
    </div>
  `,
})
export class ConsentsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly consentService = inject(ConsentService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly consents = signal<PatientConsent[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:consents:write'));

  protected readonly activeConsents = computed(() => this.consents().filter((consent) => consent.status === 'Active'));
  protected readonly pastConsents = computed(() => this.consents().filter((consent) => consent.status !== 'Active'));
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
