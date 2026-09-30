import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { PharmacyAttachmentService } from '../attachments/attachments.service';
import { MedicationConceptLookup } from '../medications/medication.models';
import {
  CounselingLanguage,
  PatientLeaflet,
  PatientLeafletVersion,
  PatientLeafletVersionStatus,
} from '../pickup/pickup.models';
import { PickupService } from '../pickup/pickup.service';
import { MedicationPickerComponent } from '../shared/medication-picker.component';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { PharmacyLookupComponent } from '../shared/pharmacy-lookup.component';
import { PharmacyLookupItem } from '../shared/pharmacy-reference.service';

/** A leaflet is written in a language; "Interpreted" describes a conversation, not a document. */
const WRITTEN_LANGUAGES: CounselingLanguage[] = ['English', 'Arabic'];

/**
 * The leaflet library (spec §31; HIS-119).
 *
 * These are **not** the instruction sheet the counter prints — that one is rendered from the
 * structured order every time it is asked for and has no version to record. These are documents the
 * hospital wrote and approved, so that "which leaflet did this patient get" has an answer months
 * later. The page therefore shows the whole version history, not just what is current.
 */
@Component({
  selector: 'his-pharmacy-leaflets-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    DialogModule,
    FormsModule,
    InputTextModule,
    MedicationPickerComponent,
    MessageModule,
    PharmacyLookupComponent,
    PharmacyNavComponent,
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

      <div class="leaflets">
        <header class="leaflets__header">
          <div>
            <h1>{{ 'leaflets.title' | translate }}</h1>
            <p class="leaflets__subtitle">{{ 'leaflets.subtitle' | translate }}</p>
          </div>
          <div class="leaflets__row">
            <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
            @if (canGovern()) {
              <p-button icon="pi pi-plus" [label]="'leaflets.newButton' | translate" (onClick)="openLeaflet()" />
            }
          </div>
        </header>

        <section class="leaflets__filters">
          <label class="leaflets__field" for="leaflets-language">
            {{ 'leaflets.language' | translate }}
            <p-select
              inputId="leaflets-language"
              [options]="languageFilters"
              optionLabel="label"
              optionValue="value"
              [ngModel]="languageFilter()"
              (ngModelChange)="languageFilter.set($event); load()"
              [showClear]="true"
              appendTo="body"
            />
          </label>
        </section>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        @if (leaflets().length === 0) {
          <p class="leaflets__empty">{{ 'leaflets.none' | translate }}</p>
        }

        @for (leaflet of leaflets(); track leaflet.id) {
          <section class="leaflets__card">
            <header class="leaflets__row">
              <div>
                <h2>{{ leaflet.title }}</h2>
                <p class="leaflets__meta">
                  @if (leaflet.medicationName) {
                    {{ leaflet.medicationName }}
                  } @else {
                    {{ 'leaflets.classLeaflet' | translate }}: {{ leaflet.therapeuticClassName }}
                  }
                  · {{ 'leaflets.languages.' + leaflet.language | translate }}
                </p>
              </div>
              @if (canGovern()) {
                <p-button
                  icon="pi pi-plus"
                  [text]="true"
                  [label]="'leaflets.newVersion' | translate"
                  (onClick)="openVersion(leaflet)"
                />
              }
            </header>

            @if (leaflet.versions.length === 0) {
              <p class="leaflets__empty">{{ 'leaflets.noVersions' | translate }}</p>
            } @else {
              <p-table [value]="leaflet.versions" styleClass="p-datatable-sm">
                <ng-template #header>
                  <tr>
                    <th>{{ 'leaflets.version' | translate }}</th>
                    <th>{{ 'leaflets.status' | translate }}</th>
                    <th>{{ 'leaflets.document' | translate }}</th>
                    <th>{{ 'leaflets.publishedBy' | translate }}</th>
                    <th>{{ 'leaflets.summary' | translate }}</th>
                    <th></th>
                  </tr>
                </ng-template>
                <ng-template #body let-version>
                  <tr>
                    <td>{{ version.version }}</td>
                    <td>
                      <p-tag
                        [severity]="statusTone(version.status)"
                        [value]="'leaflets.statuses.' + version.status | translate"
                      />
                    </td>
                    <td>
                      @if (version.attachmentFileName) {
                        {{ version.attachmentFileName }}
                      } @else {
                        <span class="leaflets__warn">{{ 'leaflets.noDocument' | translate }}</span>
                      }
                    </td>
                    <td>{{ version.publishedByName ?? '—' }}</td>
                    <td>{{ version.summary ?? '—' }}</td>
                    <td class="leaflets__row">
                      @if (canGovern() && version.status === 'Draft') {
                        <p-button
                          icon="pi pi-upload"
                          [text]="true"
                          [label]="'leaflets.attach' | translate"
                          (onClick)="pickFile(version)"
                        />
                        <p-button
                          [text]="true"
                          [label]="'leaflets.publish' | translate"
                          [disabled]="!version.pharmacyAttachmentId"
                          (onClick)="publish(version)"
                        />
                      }
                      @if (canGovern() && version.status === 'Published') {
                        <p-button
                          severity="danger"
                          [text]="true"
                          [label]="'leaflets.retire' | translate"
                          (onClick)="retire(version)"
                        />
                      }
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </section>
        }

        <!-- Outside the table so the picked file survives a re-render of the row it came from. -->
        <input
          #fileInput
          type="file"
          class="leaflets__file"
          accept="application/pdf,image/*"
          (change)="upload($event)"
        />
      </div>

      <p-dialog
        [visible]="leafletDialog()"
        (visibleChange)="leafletDialog.set($event)"
        [modal]="true"
        [style]="{ width: '34rem' }"
        [header]="'leaflets.newTitle' | translate"
      >
        <div class="leaflets__form">
          <p class="leaflets__hint">{{ 'leaflets.subjectHint' | translate }}</p>

          <his-pharmacy-medication-picker
            [label]="'leaflets.medication' | translate"
            [ngModel]="medication()"
            [ngModelOptions]="{ standalone: true }"
            [disabled]="therapeuticClass() !== null"
            (ngModelChange)="medication.set($event)"
          />

          <his-pharmacy-lookup
            catalog="therapeutic-class"
            [label]="'leaflets.therapeuticClass' | translate"
            [disabled]="medication() !== null"
            [(selected)]="therapeuticClass"
          />

          <label class="leaflets__field" for="leaflet-language">
            {{ 'leaflets.language' | translate }} <span aria-hidden="true">*</span>
            <p-select
              inputId="leaflet-language"
              [options]="languageOptions"
              optionLabel="label"
              optionValue="value"
              [ngModel]="language()"
              (ngModelChange)="language.set($event)"
              appendTo="body"
            />
          </label>
          <p class="leaflets__hint">{{ 'leaflets.languageHint' | translate }}</p>

          <label class="leaflets__field" for="leaflet-title">
            {{ 'leaflets.titleField' | translate }} <span aria-hidden="true">*</span>
            <input pInputText id="leaflet-title" [ngModel]="title()" (ngModelChange)="title.set($event)" />
          </label>

          @if (dialogError(); as message) {
            <p-message severity="error" [closable]="false">{{ message }}</p-message>
          }

          <div class="leaflets__actions">
            <p-button
              severity="secondary"
              [text]="true"
              [label]="'common.cancel' | translate"
              (onClick)="leafletDialog.set(false)"
            />
            <p-button [label]="'common.save' | translate" [disabled]="!canSaveLeaflet()" (onClick)="saveLeaflet()" />
          </div>
        </div>
      </p-dialog>

      <p-dialog
        [visible]="versionDialog() !== null"
        (visibleChange)="versionDialog.set(null)"
        [modal]="true"
        [style]="{ width: '32rem' }"
        [header]="'leaflets.newVersion' | translate"
      >
        <div class="leaflets__form">
          <p class="leaflets__hint">{{ 'leaflets.versionHint' | translate }}</p>

          <label class="leaflets__field" for="leaflet-summary">
            {{ 'leaflets.summary' | translate }}
            <textarea
              pTextarea
              id="leaflet-summary"
              rows="3"
              [ngModel]="summary()"
              (ngModelChange)="summary.set($event)"
            ></textarea>
          </label>

          @if (dialogError(); as message) {
            <p-message severity="error" [closable]="false">{{ message }}</p-message>
          }

          <div class="leaflets__actions">
            <p-button
              severity="secondary"
              [text]="true"
              [label]="'common.cancel' | translate"
              (onClick)="versionDialog.set(null)"
            />
            <p-button [label]="'common.save' | translate" (onClick)="saveVersion()" />
          </div>
        </div>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './leaflets.page.scss',
})
export class PatientLeafletsPage {
  private readonly pickupService = inject(PickupService);
  private readonly attachmentService = inject(PharmacyAttachmentService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly leaflets = signal<PatientLeaflet[]>([]);
  protected readonly error = signal<string | null>(null);
  protected readonly dialogError = signal<string | null>(null);
  protected readonly languageFilter = signal<CounselingLanguage | null>(null);

  protected readonly leafletDialog = signal(false);
  protected readonly versionDialog = signal<PatientLeaflet | null>(null);
  protected readonly medication = signal<MedicationConceptLookup | null>(null);
  protected readonly therapeuticClass = signal<PharmacyLookupItem | null>(null);
  protected readonly language = signal<CounselingLanguage>('English');
  protected readonly title = signal('');
  protected readonly summary = signal('');

  /** The draft whose document the file input is about to replace. */
  private readonly attaching = signal<PatientLeafletVersion | null>(null);

  protected readonly languageOptions = WRITTEN_LANGUAGES.map((value) => ({
    value,
    label: this.translate.instant('leaflets.languages.' + value),
  }));

  protected readonly languageFilters = this.languageOptions;

  protected readonly canGovern = computed(() => this.permissionService.hasPermission('pharmacy:counseling:govern'));

  constructor() {
    this.load();
  }

  protected statusTone(status: PatientLeafletVersionStatus): 'success' | 'warn' | 'secondary' {
    if (status === 'Published') {
      return 'success';
    }

    return status === 'Draft' ? 'warn' : 'secondary';
  }

  protected load(): void {
    this.error.set(null);

    this.pickupService.leaflets({ language: this.languageFilter(), includeInactive: true }).subscribe({
      next: (rows) => this.leaflets.set(rows),
      error: (error: { message?: string }) =>
        this.error.set(error?.message || this.translate.instant('leaflets.loadError')),
    });
  }

  protected openLeaflet(): void {
    this.dialogError.set(null);
    this.medication.set(null);
    this.therapeuticClass.set(null);
    this.language.set('English');
    this.title.set('');
    this.leafletDialog.set(true);
  }

  protected canSaveLeaflet(): boolean {
    // Mirrors the server rule: a leaflet is about a medication or a class, never neither and never
    // both. A class leaflet already covers its medicines.
    const subjects = (this.medication() ? 1 : 0) + (this.therapeuticClass() ? 1 : 0);

    return subjects === 1 && this.title().trim().length > 0;
  }

  protected saveLeaflet(): void {
    if (!this.canSaveLeaflet()) {
      return;
    }

    this.dialogError.set(null);

    this.pickupService
      .saveLeaflet({
        language: this.language(),
        title: this.title(),
        medicationConceptId: this.medication()?.id ?? null,
        therapeuticClassItemId: this.therapeuticClass()?.id ?? null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('leaflets.savedToast'));
          this.leafletDialog.set(false);
          this.load();
        },
        error: (error: { message?: string }) =>
          this.dialogError.set(error?.message || this.translate.instant('leaflets.saveError')),
      });
  }

  protected openVersion(leaflet: PatientLeaflet): void {
    this.dialogError.set(null);
    this.summary.set('');
    this.versionDialog.set(leaflet);
  }

  protected saveVersion(): void {
    const leaflet = this.versionDialog();

    if (!leaflet) {
      return;
    }

    this.dialogError.set(null);

    this.pickupService.saveLeafletVersion({ patientLeafletId: leaflet.id, summary: this.summary() || null }).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('leaflets.versionSavedToast'));
        this.versionDialog.set(null);
        this.load();
      },
      error: (error: { message?: string }) =>
        this.dialogError.set(error?.message || this.translate.instant('leaflets.saveError')),
    });
  }

  protected pickFile(version: PatientLeafletVersion): void {
    this.attaching.set(version);
    document.querySelector<HTMLInputElement>('.leaflets__file')?.click();
  }

  protected upload(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    const version = this.attaching();

    if (!file || !version) {
      return;
    }

    // The document is an ordinary HIS-092 attachment: the bytes, the hash and the scan are that
    // machinery's business, and the classification is what decides who may read it.
    this.attachmentService
      .upload('PatientLeafletVersion', version.id, 'CounselingMaterial', file)
      .subscribe({
        next: (attachment) =>
          this.pickupService
            .saveLeafletVersion({
              patientLeafletId: this.leafletOf(version),
              versionId: version.id,
              pharmacyAttachmentId: attachment.id,
            })
            .subscribe({
              next: () => {
                this.toastService.success(this.translate.instant('leaflets.attachedToast'));
                this.load();
              },
              error: (error: { message?: string }) =>
                this.error.set(error?.message || this.translate.instant('leaflets.saveError')),
            }),
        error: (error: { message?: string }) =>
          this.error.set(error?.message || this.translate.instant('leaflets.uploadError')),
      });

    input.value = '';
    this.attaching.set(null);
  }

  protected publish(version: PatientLeafletVersion): void {
    this.pickupService.publishLeafletVersion(version.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('leaflets.publishedToast'));
        this.load();
      },
      error: (error: { message?: string }) =>
        this.error.set(error?.message || this.translate.instant('leaflets.saveError')),
    });
  }

  protected retire(version: PatientLeafletVersion): void {
    this.pickupService.retireLeafletVersion(version.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('leaflets.retiredToast'));
        this.load();
      },
      error: (error: { message?: string }) =>
        this.error.set(error?.message || this.translate.instant('leaflets.saveError')),
    });
  }

  private leafletOf(version: PatientLeafletVersion): string {
    return this.leaflets().find((l) => l.versions.some((v) => v.id === version.id))?.id ?? '';
  }
}
