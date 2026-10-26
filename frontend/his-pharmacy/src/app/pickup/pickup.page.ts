import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { PharmacyLocation } from '../locations/location.models';
import { LocationService } from '../locations/location.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { PharmacyLookupComponent } from '../shared/pharmacy-lookup.component';
import { PharmacyLookupItem, PharmacyReferenceService } from '../shared/pharmacy-reference.service';
import {
  CounselingLanguage,
  CounselingRequirement,
  CounselingStatus,
  HandoverRecipientKind,
  MedicationInstructionSheet,
  PickupQueueItem,
} from './pickup.models';
import { HandoverScanCheckComponent } from './handover-scan-check.component';
import { PickupService } from './pickup.service';

/**
 * The outpatient counter (spec §13, §31; HIS-084): who is waiting, what is ready, the leaflet that
 * goes in the bag, the counselling that has to happen first, and the record of who took it away.
 *
 * The counselling flag is on the queue row rather than only inside the hand-over dialog, because a
 * pharmacist wants to know which of the people in front of them needs five minutes before they call
 * the number, not after.
 */
@Component({
  selector: 'his-pharmacy-pickup-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DatePipe,
    DialogModule,
    FormsModule,
    InputTextModule,
    MessageModule,
    PharmacyLookupComponent,
    HandoverScanCheckComponent,
    PharmacyNavComponent,
    SelectModule,
    TagModule,
    TextareaModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="pickup">
        <header class="pickup__header">
          <div>
            <h1>{{ 'pickup.title' | translate }}</h1>
            <p class="pickup__subtitle">{{ 'pickup.subtitle' | translate }}</p>
          </div>
          <div class="pickup__header-actions">
            <p-select
              [options]="locations()"
              [ngModel]="locationId()"
              (ngModelChange)="onLocationChange($event)"
              optionLabel="nameEn"
              optionValue="id"
              [placeholder]="'pickup.pickLocation' | translate"
            />
            @if (locationId()) {
              <p-button
                icon="pi pi-desktop"
                [text]="true"
                [label]="'pickup.openBoard' | translate"
                (onClick)="openBoard()"
              />
            }
            <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          </div>
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        @if (!locationId()) {
          <p-message severity="info" [closable]="false">{{ 'pickup.pickLocationHint' | translate }}</p-message>
        } @else {
          <gl-data-table
            [items]="rows()"
            [columns]="columns()"
            [loading]="loading()"
            [lazy]="false"
            [rowKey]="'pharmacyOrderId'"
            [rowActions]="rowActions()"
          >
            <ng-template glCell="patient" let-row>
              {{ row.patientName }}
              <span class="pickup__meta">{{ row.patientMrn }}</span>
            </ng-template>
            <ng-template glCell="status" let-row>
              <p-tag
                [severity]="row.isCollectable ? 'success' : 'secondary'"
                [value]="'queue.statuses.' + row.status | translate"
              />
              @if (row.isHandedOver) {
                <p-tag severity="info" [value]="'pickup.collected' | translate" />
              }
            </ng-template>
            <ng-template glCell="counseling" let-row>
              @if (row.counselingRecorded) {
                <p-tag severity="success" [value]="'pickup.counselingDone' | translate" />
              } @else if (row.counselingRequired) {
                <p-tag severity="warn" [value]="'pickup.counselingRequired' | translate" />
              } @else {
                —
              }
            </ng-template>
          </gl-data-table>
        }
      </div>
    </gl-app-shell-layout>

    <!-- Counselling (spec §31): coded topics, or a coded reason it did not happen. -->
    <p-dialog
      [visible]="counselingFor() !== null"
      (visibleChange)="closeCounseling()"
      [modal]="true"
      [style]="{ width: '34rem' }"
      [header]="'pickup.counselingTitle' | translate"
    >
      @if (dialogError(); as message) {
        <p-message severity="error" [closable]="false">{{ message }}</p-message>
      }

      @if (requirement(); as req) {
        @if (req.isRequired) {
          <p-message [severity]="req.blocksHandover ? 'warn' : 'info'" [closable]="false">
            {{ 'pickup.counselingRequiredBecause' | translate }}:
            @if (req.hasControlled) {
              {{ 'medications.flags.controlled' | translate }}
            }
            @if (req.hasHighAlert) {
              {{ 'medications.flags.highAlert' | translate }}
            }
            @if (req.hasHazardous) {
              {{ 'medications.flags.hazardous' | translate }}
            }
            @if (req.isFirstFill) {
              {{ 'pickup.firstFill' | translate }}
            }
          </p-message>
        }
      }

      <div class="pickup__form">
        <label class="pickup__field" for="counseling-status">
          {{ 'common.status' | translate }}
          <p-select
            inputId="counseling-status"
            [options]="counselingStatuses"
            [ngModel]="counselingStatus()"
            (ngModelChange)="counselingStatus.set($event)"
            optionLabel="label"
            optionValue="value"
          />
        </label>
        <label class="pickup__field" for="counseling-language">
          {{ 'pickup.language' | translate }}
          <p-select
            inputId="counseling-language"
            [options]="counselingLanguages"
            [ngModel]="counselingLanguage()"
            (ngModelChange)="counselingLanguage.set($event)"
            optionLabel="label"
            optionValue="value"
          />
        </label>
      </div>

      @if (counselingStatus() === 'Done') {
        <fieldset class="pickup__topics">
          <legend>{{ 'pickup.topics' | translate }}</legend>
          @for (topic of topics(); track topic.id) {
            <label class="pickup__topic" [for]="'topic-' + topic.id">
              <p-checkbox
                [inputId]="'topic-' + topic.id"
                [binary]="true"
                [ngModel]="selectedTopics().has(topic.id)"
                (ngModelChange)="toggleTopic(topic.id, $event)"
              />
              {{ topic.nameEn }}
              @if (topic.nameAr) {
                <span class="pickup__meta">{{ topic.nameAr }}</span>
              }
            </label>
          }
        </fieldset>
      } @else {
        <his-pharmacy-lookup
          catalog="reason-counseling-not-given"
          [label]="'pickup.reason' | translate"
          [required]="true"
          (selectedIdChange)="counselingReasonId.set($event)"
        />
      }

      <label class="pickup__field" for="counseling-notes">
        {{ 'common.notes' | translate }}
        <textarea pTextarea id="counseling-notes" rows="2" [ngModel]="counselingNotes()" (ngModelChange)="counselingNotes.set($event)"></textarea>
      </label>

      <ng-template #footer>
        <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="closeCounseling()" />
        <p-button [label]="'common.save' | translate" [disabled]="submitting()" (onClick)="recordCounseling()" />
      </ng-template>
    </p-dialog>

    <!-- Hand-over (spec §13): who took it, how they were identified, what they signed. -->
    <p-dialog
      [visible]="handoverFor() !== null"
      (visibleChange)="closeHandover()"
      [modal]="true"
      [style]="{ width: '34rem' }"
      [header]="'pickup.handoverTitle' | translate"
    >
      @if (dialogError(); as message) {
        <p-message severity="error" [closable]="false">{{ message }}</p-message>
      }

      <!--
        Before the recipient's details, not after: the bag is checked against the dispense while it
        is still on the counter. The server decides how hard a mismatch stops (HIS-081).
      -->
      @if (canCheckLabels()) {
        @if (handoverFor()?.dispenseId; as dispenseId) {
          <his-pharmacy-handover-scan-check [dispenseId]="dispenseId" />
        }
      }

      <div class="pickup__form">
        <label class="pickup__field" for="handover-kind">
          {{ 'pickup.recipient' | translate }}
          <p-select
            inputId="handover-kind"
            [options]="recipientKinds"
            [ngModel]="recipientKind()"
            (ngModelChange)="recipientKind.set($event)"
            optionLabel="label"
            optionValue="value"
          />
        </label>
        <label class="pickup__field" for="handover-name">
          {{ 'pickup.recipientName' | translate }}
          <input pInputText id="handover-name" [ngModel]="recipientName()" (ngModelChange)="recipientName.set($event)" fluid />
        </label>
      </div>

      @if (recipientKind() !== 'Patient') {
        <p-message severity="info" [closable]="false">{{ 'pickup.representativeHint' | translate }}</p-message>

        <div class="pickup__form">
          <his-pharmacy-lookup
            catalog="identification-type"
            [label]="'pickup.identificationType' | translate"
            [required]="true"
            (selectedIdChange)="identificationTypeId.set($event)"
          />
          <label class="pickup__field" for="handover-id-reference">
            {{ 'pickup.identificationReference' | translate }}
            <input pInputText id="handover-id-reference" [ngModel]="identificationReference()" (ngModelChange)="identificationReference.set($event)" fluid />
          </label>
          <his-pharmacy-lookup
            catalog="patient-relationship"
            [label]="'pickup.relationship' | translate"
            (selectedIdChange)="relationshipId.set($event)"
          />
        </div>
      }

      <label class="pickup__field" for="handover-signature">
        {{ 'pickup.signatureReference' | translate }}
        <input pInputText id="handover-signature" [ngModel]="signatureReference()" (ngModelChange)="signatureReference.set($event)" fluid />
        <span class="pickup__meta">{{ 'pickup.signatureHint' | translate }}</span>
      </label>

      <ng-template #footer>
        <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="closeHandover()" />
        <p-button [label]="'pickup.confirmHandover' | translate" [disabled]="submitting()" (onClick)="recordHandover()" />
      </ng-template>
    </p-dialog>

    <!-- The patient's leaflet, printed from structured data in their language. -->
    <p-dialog
      [visible]="sheet() !== null"
      (visibleChange)="closeInstructions()"
      [modal]="true"
      [style]="{ width: '46rem' }"
      [header]="'pickup.instructionsTitle' | translate"
    >
      @if (sheet(); as leaflet) {
        <div class="pickup__leaflet" [attr.dir]="leaflet.isRightToLeft ? 'rtl' : 'ltr'">
          <header class="pickup__leaflet-head">
            <strong>{{ leaflet.patientName }}</strong>
            <span class="pickup__meta">{{ leaflet.patientMrn }} · {{ leaflet.dispenseNumber }}</span>
            <span class="pickup__meta">{{ leaflet.pharmacyLocationName }} · {{ leaflet.dispensedAt | date: 'short' }}</span>
          </header>

          @for (line of leaflet.lines; track line.dispenseLineId) {
            <article class="pickup__leaflet-line">
              <h3>{{ line.medicationName }} @if (line.brandName) { ({{ line.brandName }}) }</h3>
              <p>{{ line.doseInstruction }} · {{ line.scheduleInstruction }} · {{ line.routeInstruction }}</p>
              @if (line.techniqueNote) {
                <p>{{ line.techniqueNote }}</p>
              }
              @for (precaution of line.precautions; track precaution) {
                <p class="pickup__leaflet-warning">{{ precaution }}</p>
              }
              @if (line.storageInstruction) {
                <p class="pickup__meta">{{ line.storageInstruction }}</p>
              }
            </article>
          }

          <ul class="pickup__leaflet-advice">
            @for (advice of leaflet.generalAdvice; track advice) {
              <li>{{ advice }}</li>
            }
          </ul>
        </div>
      }

      <ng-template #footer>
        <p-select
          [options]="counselingLanguages"
          [ngModel]="sheetLanguage()"
          (ngModelChange)="onSheetLanguageChange($event)"
          optionLabel="label"
          optionValue="value"
        />
        <p-button icon="pi pi-print" [label]="'labels.print' | translate" (onClick)="print()" />
        <p-button [text]="true" [label]="'common.back' | translate" (onClick)="closeInstructions()" />
      </ng-template>
    </p-dialog>
  `,
  styleUrl: './pickup.page.scss',
})
export class PickupPage {
  private readonly pickupService = inject(PickupService);
  private readonly locationService = inject(LocationService);
  private readonly referenceService = inject(PharmacyReferenceService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly rows = signal<PickupQueueItem[]>([]);
  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly topics = signal<PharmacyLookupItem[]>([]);
  protected readonly locationId = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly dialogError = signal<string | null>(null);
  protected readonly submitting = signal(false);

  protected readonly counselingFor = signal<PickupQueueItem | null>(null);
  protected readonly handoverFor = signal<PickupQueueItem | null>(null);
  protected readonly requirement = signal<CounselingRequirement | null>(null);
  protected readonly sheet = signal<MedicationInstructionSheet | null>(null);
  protected readonly sheetFor = signal<PickupQueueItem | null>(null);
  protected readonly sheetLanguage = signal<CounselingLanguage | null>(null);

  protected readonly counselingStatus = signal<CounselingStatus>('Done');
  protected readonly counselingLanguage = signal<CounselingLanguage>('English');
  protected readonly counselingReasonId = signal<string | null>(null);
  protected readonly counselingNotes = signal<string | null>(null);
  protected readonly selectedTopics = signal<ReadonlySet<string>>(new Set());

  protected readonly recipientKind = signal<HandoverRecipientKind>('Patient');
  protected readonly recipientName = signal<string | null>(null);
  protected readonly identificationTypeId = signal<string | null>(null);
  protected readonly identificationReference = signal<string | null>(null);
  protected readonly relationshipId = signal<string | null>(null);
  protected readonly signatureReference = signal<string | null>(null);

  protected readonly canManage = computed(() => this.permissions.hasPermission('pharmacy:pickup:manage'));
  protected readonly canHandover = computed(() => this.permissions.hasPermission('pharmacy:pickup:handover'));
  protected readonly canCounsel = computed(() => this.permissions.hasPermission('pharmacy:counseling:record'));

  /** The permission the scan-check query itself requires, so the panel is absent rather than 403ing. */
  protected readonly canCheckLabels = computed(() => this.permissions.hasPermission('pharmacy:dispense:label'));

  protected readonly counselingStatuses: { label: string; value: CounselingStatus }[] = [
    { label: 'Done', value: 'Done' },
    { label: 'Refused', value: 'Refused' },
    { label: 'Unable', value: 'Unable' },
  ];

  protected readonly counselingLanguages: { label: string; value: CounselingLanguage }[] = [
    { label: 'English', value: 'English' },
    { label: 'العربية', value: 'Arabic' },
    { label: 'Interpreted', value: 'Interpreted' },
  ];

  protected readonly recipientKinds: { label: string; value: HandoverRecipientKind }[] = [
    { label: 'Patient', value: 'Patient' },
    { label: 'Representative', value: 'Representative' },
    { label: 'Courier', value: 'Courier' },
  ];

  protected readonly columns = computed<DataTableColumn<PickupQueueItem>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'ticketNumber', header: this.translate.instant('pickup.ticket'), alwaysVisible: true, cell: (row) => row.ticketNumber || '—' },
      { key: 'patient', header: this.translate.instant('queue.patient') },
      { key: 'medicationDisplay', header: this.translate.instant('queue.medication') },
      { key: 'status', header: this.translate.instant('common.status') },
      {
        key: 'waitingMinutes',
        header: this.translate.instant('pickup.waiting'),
        cell: (row) => `${row.waitingMinutes} ${this.translate.instant('board.minutesShort')}`,
      },
      { key: 'counseling', header: this.translate.instant('pickup.counseling') },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<PickupQueueItem>[]>(() => [
    {
      icon: 'pi pi-ticket',
      label: this.translate.instant('pickup.issueTicket'),
      visible: (row) => !row.ticketNumber && this.canManage(),
      onClick: (row) => this.issueTicket(row),
    },
    {
      icon: 'pi pi-megaphone',
      label: this.translate.instant('pickup.call'),
      visible: (row) => !!row.pickupTicketId && this.canManage() && !row.isHandedOver,
      onClick: (row) => this.callTicket(row),
    },
    {
      icon: 'pi pi-print',
      label: this.translate.instant('pickup.instructions'),
      visible: (row) => !!row.dispenseId,
      onClick: (row) => this.openInstructions(row),
    },
    {
      icon: 'pi pi-comments',
      label: this.translate.instant('pickup.counsel'),
      visible: (row) => !!row.dispenseId && this.canCounsel() && !row.counselingRecorded,
      onClick: (row) => this.openCounseling(row),
    },
    {
      icon: 'pi pi-check',
      label: this.translate.instant('pickup.handover'),
      visible: (row) => !!row.dispenseId && this.canHandover() && !row.isHandedOver,
      onClick: (row) => this.openHandover(row),
    },
  ]);

  constructor() {
    this.locationService.list({ isActive: true }).subscribe({
      next: (rows) => {
        this.locations.set(rows);

        if (rows.length === 1) {
          this.onLocationChange(rows[0].id);
        }
      },
      error: () => this.locations.set([]),
    });

    this.referenceService.lookup('counseling-topic', null, 50).subscribe({
      next: (rows) => this.topics.set(rows),
      error: () => this.topics.set([]),
    });
  }

  protected onLocationChange(locationId: string | null): void {
    this.locationId.set(locationId);
    this.load();
  }

  protected load(): void {
    const locationId = this.locationId();

    if (!locationId) {
      this.rows.set([]);
      return;
    }

    this.loading.set(true);
    this.error.set(null);

    this.pickupService.queue(locationId).subscribe({
      next: (rows) => {
        this.rows.set(rows);
        this.loading.set(false);
      },
      error: (error: { message?: string }) => {
        this.error.set(error?.message || this.translate.instant('pickup.loadError'));
        this.loading.set(false);
      },
    });
  }

  protected openBoard(): void {
    window.open(`/pharmacy/pickup/board/${this.locationId()}`, '_blank');
  }

  protected issueTicket(row: PickupQueueItem): void {
    this.pickupService.issueTicket(row.pharmacyOrderId).subscribe({
      next: () => this.load(),
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('pickup.ticketError')),
    });
  }

  protected callTicket(row: PickupQueueItem): void {
    if (!row.pickupTicketId) {
      return;
    }

    this.pickupService.callTicket(row.pickupTicketId).subscribe({
      next: () => this.load(),
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('pickup.ticketError')),
    });
  }

  // ---- Counselling -------------------------------------------------------------------------

  protected openCounseling(row: PickupQueueItem): void {
    this.counselingFor.set(row);
    this.dialogError.set(null);
    this.counselingStatus.set('Done');
    this.counselingLanguage.set('English');
    this.counselingReasonId.set(null);
    this.counselingNotes.set(null);
    this.selectedTopics.set(new Set());

    if (row.dispenseId) {
      this.pickupService.counseling(row.dispenseId).subscribe({
        next: (requirement) => this.requirement.set(requirement),
        error: () => this.requirement.set(null),
      });
    }
  }

  protected closeCounseling(): void {
    this.counselingFor.set(null);
    this.requirement.set(null);
    this.dialogError.set(null);
  }

  protected toggleTopic(topicId: string, checked: boolean): void {
    this.selectedTopics.update((current) => {
      const next = new Set(current);

      if (checked) {
        next.add(topicId);
      } else {
        next.delete(topicId);
      }

      return next;
    });
  }

  protected recordCounseling(): void {
    const row = this.counselingFor();

    if (!row?.dispenseId) {
      return;
    }

    const status = this.counselingStatus();
    const topics = [...this.selectedTopics()];

    if (status === 'Done' && topics.length === 0) {
      this.dialogError.set(this.translate.instant('pickup.topicsRequired'));
      return;
    }

    if (status !== 'Done' && !this.counselingReasonId()) {
      this.dialogError.set(this.translate.instant('pickup.reasonRequired'));
      return;
    }

    this.submitting.set(true);
    this.dialogError.set(null);

    this.pickupService
      .recordCounseling({
        dispenseId: row.dispenseId,
        status,
        language: this.counselingLanguage(),
        topicItemIds: status === 'Done' ? topics : null,
        reasonItemId: status === 'Done' ? null : this.counselingReasonId(),
        notes: this.counselingNotes(),
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('pickup.counselingSaved'));
          this.submitting.set(false);
          this.closeCounseling();
          this.load();
        },
        error: (error: { message?: string }) => {
          this.dialogError.set(error?.message || this.translate.instant('pickup.counselingError'));
          this.submitting.set(false);
        },
      });
  }

  // ---- Hand-over ---------------------------------------------------------------------------

  protected openHandover(row: PickupQueueItem): void {
    this.handoverFor.set(row);
    this.dialogError.set(null);
    this.recipientKind.set('Patient');
    this.recipientName.set(row.patientName);
    this.identificationTypeId.set(null);
    this.identificationReference.set(null);
    this.relationshipId.set(null);
    this.signatureReference.set(null);
  }

  protected closeHandover(): void {
    this.handoverFor.set(null);
    this.dialogError.set(null);
  }

  protected recordHandover(): void {
    const row = this.handoverFor();
    const name = this.recipientName();

    if (!row?.dispenseId || !name) {
      this.dialogError.set(this.translate.instant('pickup.recipientRequired'));
      return;
    }

    this.submitting.set(true);
    this.dialogError.set(null);

    this.pickupService
      .recordHandover({
        dispenseId: row.dispenseId,
        recipientKind: this.recipientKind(),
        recipientName: name,
        identificationTypeItemId: this.identificationTypeId(),
        identificationReference: this.identificationReference(),
        relationshipItemId: this.relationshipId(),
        signatureDocumentReference: this.signatureReference(),
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('pickup.handoverSaved'));
          this.submitting.set(false);
          this.closeHandover();
          this.load();
        },
        error: (error: { message?: string }) => {
          // The server's refusal is the useful text here -- "needs counselling first" is exactly
          // what the pharmacist has to read.
          this.dialogError.set(error?.message || this.translate.instant('pickup.handoverError'));
          this.submitting.set(false);
        },
      });
  }

  // ---- Leaflet -----------------------------------------------------------------------------

  protected openInstructions(row: PickupQueueItem): void {
    this.sheetFor.set(row);
    this.sheetLanguage.set(null);
    this.loadSheet();
  }

  protected onSheetLanguageChange(language: CounselingLanguage): void {
    this.sheetLanguage.set(language);
    this.loadSheet();
  }

  private loadSheet(): void {
    const row = this.sheetFor();

    if (!row?.dispenseId) {
      return;
    }

    this.pickupService.instructions(row.dispenseId, this.sheetLanguage()).subscribe({
      next: (sheet) => {
        this.sheet.set(sheet);
        this.sheetLanguage.set(sheet.language);
      },
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('pickup.instructionsError')),
    });
  }

  protected closeInstructions(): void {
    this.sheet.set(null);
    this.sheetFor.set(null);
  }

  protected print(): void {
    window.print();
  }
}
