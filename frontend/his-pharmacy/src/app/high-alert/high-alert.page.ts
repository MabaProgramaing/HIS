import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  ConfirmDialogService,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  localDateKey,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DatePickerModule } from 'primeng/datepicker';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { MedicationConceptLookup } from '../medications/medication.models';
import { MedicationPickerComponent } from '../shared/medication-picker.component';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { HighAlertControl, HighAlertOverride, HighAlertPolicy, LasaGroup } from './high-alert.models';
import { HighAlertService } from './high-alert.service';

/**
 * High-alert and look-alike governance (spec §21; HIS-086).
 *
 * Three things on one screen because they are one decision: which medicines are confusable, how
 * they are written, and what has to happen before a risky one leaves the counter. Splitting them
 * would let a pharmacy approve a tall-man spelling and forget to ask for the confirmation that makes
 * it useful.
 */
@Component({
  selector: 'his-pharmacy-high-alert-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DatePickerModule,
    DatePipe,
    DialogModule,
    FormsModule,
    InputTextModule,
    MedicationPickerComponent,
    MessageModule,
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

      <div class="high-alert">
        <header class="high-alert__header">
          <div>
            <h1>{{ 'highAlert.title' | translate }}</h1>
            <p class="high-alert__subtitle">{{ 'highAlert.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <section class="high-alert__section">
          <h2>{{ 'highAlert.controls' | translate }}</h2>
          <p class="high-alert__meta">{{ 'highAlert.controlsHint' | translate }}</p>

          <gl-data-table [items]="policies()" [columns]="policyColumns()" [lazy]="false" [rowKey]="'medicationClass'">
            <ng-template glCell="class" let-row>{{ 'highAlert.classes.' + row.medicationClass | translate }}</ng-template>
            <ng-template glCell="control" let-row>
              <p-select
                [options]="controlsFor(row.medicationClass)"
                [ngModel]="row.control"
                (ngModelChange)="onControlChange(row, $event)"
                [disabled]="!canGovern()"
                optionLabel="label"
                optionValue="value"
              />
            </ng-template>
            <ng-template glCell="allowOverride" let-row>
              <p-checkbox
                [binary]="true"
                [ngModel]="row.allowOverride"
                (ngModelChange)="onAllowOverrideChange(row, $event)"
                [disabled]="!canGovern()"
                [inputId]="'override-' + row.medicationClass"
                [ariaLabel]="'highAlert.allowOverride' | translate"
              />
            </ng-template>
            <ng-template glCell="source" let-row>
              <p-tag severity="secondary" [value]="row.source" />
            </ng-template>
          </gl-data-table>
        </section>

        <section class="high-alert__section">
          <div class="high-alert__section-head">
            <h2>{{ 'highAlert.lasaGroups' | translate }}</h2>
            @if (canGovern()) {
              <p-button icon="pi pi-plus" size="small" [label]="'highAlert.newGroup' | translate" (onClick)="openEditor(null)" />
            }
          </div>
          <p class="high-alert__meta">{{ 'highAlert.lasaHint' | translate }}</p>

          @if (groups().length === 0) {
            <p-message severity="info" [closable]="false">{{ 'highAlert.noGroups' | translate }}</p-message>
          }

          @for (group of groups(); track group.id) {
            <article class="high-alert__group">
              <div class="high-alert__group-top">
                <div>
                  <h3>{{ group.nameEn }} <span class="high-alert__meta">{{ group.code }}</span></h3>
                  <p class="high-alert__meta">
                    {{ 'outpatient.validity' | translate }}: <span dir="ltr">{{ group.effectiveFrom }}</span>
                    @if (group.effectiveTo) {
                      → <span dir="ltr">{{ group.effectiveTo }}</span>
                    }
                  </p>
                  @if (group.notes) {
                    <p class="high-alert__meta">{{ group.notes }}</p>
                  }
                </div>
                <div class="high-alert__tags">
                  @if (!group.isActive) {
                    <p-tag severity="secondary" [value]="'highAlert.retired' | translate" />
                  }
                  @if (group.isApproved) {
                    <p-tag severity="success" [value]="'highAlert.approved' | translate" />
                    <span class="high-alert__meta">
                      {{ group.approvedByName }} · {{ group.approvedOn }}
                    </span>
                  } @else {
                    <p-tag severity="warn" [value]="'highAlert.draft' | translate" />
                    @if (canGovern() && group.isActive) {
                      <p-button
                        icon="pi pi-check"
                        [text]="true"
                        size="small"
                        [label]="'highAlert.approve' | translate"
                        (onClick)="approve(group)"
                      />
                    }
                  }
                  @if (canGovern() && group.isActive) {
                    <p-button
                      icon="pi pi-pencil"
                      [text]="true"
                      size="small"
                      [label]="'highAlert.edit' | translate"
                      (onClick)="openEditor(group)"
                    />
                    <p-button
                      icon="pi pi-ban"
                      [text]="true"
                      size="small"
                      severity="danger"
                      [label]="'highAlert.retire' | translate"
                      (onClick)="retire(group)"
                    />
                  }
                </div>
              </div>

              <ul class="high-alert__members">
                @for (member of group.members; track member.medicationConceptId) {
                  <li>
                    <strong>{{ member.displayName }}</strong>
                    @if (member.tallManName && !group.isApproved) {
                      <span class="high-alert__meta">{{ 'highAlert.pendingTallMan' | translate }}: {{ member.tallManName }}</span>
                    }
                    <span class="high-alert__meta">{{ member.medicationCode }}</span>
                  </li>
                }
              </ul>
            </article>
          }
        </section>

        <section class="high-alert__section">
          <h2>{{ 'highAlert.overrides' | translate }}</h2>
          <p class="high-alert__meta">{{ 'highAlert.overridesHint' | translate }}</p>

          <gl-data-table [items]="overrides()" [columns]="overrideColumns()" [lazy]="false" [rowKey]="'id'">
            <ng-template glCell="overriddenAt" let-row>{{ row.overriddenAt | date: 'short' }}</ng-template>
            <ng-template glCell="medicationClass" let-row>{{ 'highAlert.classes.' + row.medicationClass | translate }}</ng-template>
            <ng-template glCell="control" let-row>{{ 'highAlert.controls_.' + row.control | translate }}</ng-template>
            <ng-template glCell="reason" let-row>
              {{ row.reasonName || '—' }}
              @if (row.comment) {
                <span class="high-alert__meta">{{ row.comment }}</span>
              }
            </ng-template>
          </gl-data-table>
        </section>
      </div>

      <p-dialog
        [visible]="editorOpen()"
        (visibleChange)="editorOpen.set($event)"
        [modal]="true"
        [style]="{ width: '44rem' }"
        [breakpoints]="{ '640px': '96vw' }"
        [header]="(editingId() ? 'highAlert.editGroup' : 'highAlert.newGroup') | translate"
      >
        <div class="high-alert__form">
          @if (editingWasApproved()) {
            <p-message severity="warn" [closable]="false">{{ 'highAlert.reviseReturnsToDraft' | translate }}</p-message>
          }

          <div class="high-alert__grid">
            <label class="high-alert__field" for="lasa-code">
              <span>{{ 'highAlert.code' | translate }} <span aria-hidden="true">*</span></span>
              <input id="lasa-code" pInputText dir="ltr" maxlength="32" [disabled]="!!editingId()" [ngModel]="code()" (ngModelChange)="code.set($event)" />
            </label>
            <label class="high-alert__field" for="lasa-name-en">
              <span>{{ 'highAlert.nameEn' | translate }} <span aria-hidden="true">*</span></span>
              <input id="lasa-name-en" pInputText maxlength="200" [ngModel]="nameEn()" (ngModelChange)="nameEn.set($event)" />
            </label>
            <label class="high-alert__field" for="lasa-name-ar">
              <span>{{ 'highAlert.nameAr' | translate }}</span>
              <input id="lasa-name-ar" pInputText class="gl-rtl-field" maxlength="200" [ngModel]="nameAr()" (ngModelChange)="nameAr.set($event)" />
            </label>
            <label class="high-alert__field" for="lasa-from">
              <span>{{ 'highAlert.effectiveFrom' | translate }} <span aria-hidden="true">*</span></span>
              <p-datepicker inputId="lasa-from" dateFormat="yy-mm-dd" appendTo="body" [ngModel]="effectiveFrom()" (ngModelChange)="effectiveFrom.set($event)" />
            </label>
            <label class="high-alert__field" for="lasa-to">
              <span>{{ 'highAlert.effectiveTo' | translate }}</span>
              <p-datepicker
                inputId="lasa-to"
                dateFormat="yy-mm-dd"
                appendTo="body"
                [showClear]="true"
                [minDate]="effectiveFrom()"
                [ngModel]="effectiveTo()"
                (ngModelChange)="effectiveTo.set($event)"
              />
            </label>
          </div>

          <fieldset class="high-alert__members-edit">
            <legend>{{ 'highAlert.members' | translate }} <span aria-hidden="true">*</span></legend>
            <p class="high-alert__meta">{{ 'highAlert.membersHint' | translate }}</p>
            @for (member of members(); track member.medicationConceptId; let i = $index; let last = $last) {
              <div class="high-alert__member-row">
                <span class="high-alert__member-name">
                  <strong>{{ member.genericNameEn }}</strong>
                  <span class="high-alert__meta">{{ member.medicationCode }}</span>
                </span>
                <input
                  pInputText
                  dir="ltr"
                  maxlength="200"
                  [attr.aria-label]="'highAlert.tallManFor' | translate: { name: member.genericNameEn }"
                  [placeholder]="'highAlert.tallManPlaceholder' | translate"
                  [ngModel]="member.tallManName"
                  (ngModelChange)="setTallMan(i, $event)"
                />
                <span class="high-alert__member-actions">
                  <p-button icon="pi pi-arrow-up" [text]="true" size="small" [disabled]="i === 0" [ariaLabel]="'highAlert.moveUp' | translate" (onClick)="move(i, -1)" />
                  <p-button icon="pi pi-arrow-down" [text]="true" size="small" [disabled]="last" [ariaLabel]="'highAlert.moveDown' | translate" (onClick)="move(i, 1)" />
                  <p-button icon="pi pi-times" [text]="true" size="small" severity="danger" [ariaLabel]="'highAlert.removeMember' | translate" (onClick)="removeMember(i)" />
                </span>
              </div>
            }
            <!-- Keyed on a revision so the picker is a fresh, empty one after every pick. -->
            @for (revision of [pickerRevision()]; track revision) {
              <his-pharmacy-medication-picker [label]="'highAlert.addMember' | translate" (selected)="addMember($event)" />
            }
          </fieldset>

          <label class="high-alert__field" for="lasa-notes">
            <span>{{ 'highAlert.notes' | translate }}</span>
            <textarea id="lasa-notes" pTextarea rows="3" maxlength="2000" [ngModel]="notes()" (ngModelChange)="notes.set($event)"></textarea>
          </label>

          @if (editorError(); as message) {
            <p-message severity="error" [closable]="false">{{ message }}</p-message>
          }

          <div class="high-alert__actions">
            <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="editorOpen.set(false)" />
            <p-button [label]="'common.save' | translate" [loading]="saving()" [disabled]="!canSaveGroup() || saving()" (onClick)="saveGroup()" />
          </div>
        </div>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './high-alert.page.scss',
})
export class HighAlertPage {
  private readonly highAlertService = inject(HighAlertService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly confirmDialogService = inject(ConfirmDialogService);

  protected readonly policies = signal<HighAlertPolicy[]>([]);
  protected readonly groups = signal<LasaGroup[]>([]);
  protected readonly overrides = signal<HighAlertOverride[]>([]);
  protected readonly error = signal<string | null>(null);

  protected readonly canGovern = computed(() => this.permissions.hasPermission('pharmacy:high-alert:govern'));

  // ---- Look-alike group editor ----
  protected readonly editorOpen = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly editingWasApproved = signal(false);
  protected readonly code = signal('');
  protected readonly nameEn = signal('');
  protected readonly nameAr = signal('');
  protected readonly effectiveFrom = signal<Date | null>(null);
  protected readonly effectiveTo = signal<Date | null>(null);
  protected readonly notes = signal('');
  protected readonly members = signal<EditableMember[]>([]);
  protected readonly pickerRevision = signal(0);
  protected readonly editorError = signal<string | null>(null);
  protected readonly saving = signal(false);

  /** The server's rules, mirrored so the button says so before a round trip does. */
  protected readonly canSaveGroup = computed(() => {
    const from = this.effectiveFrom();
    const to = this.effectiveTo();

    return (
      this.code().trim().length > 0 &&
      this.nameEn().trim().length > 0 &&
      from !== null &&
      (to === null || to >= from) &&
      this.members().length >= 2
    );
  });

  private readonly allControls: { label: string; value: HighAlertControl }[] = [
    { label: 'None', value: 'None' },
    { label: 'Independent double check', value: 'IndependentDoubleCheck' },
    { label: 'Barcode confirmation', value: 'BarcodeConfirmation' },
    { label: 'Workflow approval', value: 'WorkflowApproval' },
    { label: 'Explicit confirmation', value: 'ExplicitConfirmation' },
  ];

  protected readonly policyColumns = computed<DataTableColumn<HighAlertPolicy>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'class', header: this.translate.instant('highAlert.class'), alwaysVisible: true },
      { key: 'control', header: this.translate.instant('highAlert.control') },
      { key: 'allowOverride', header: this.translate.instant('highAlert.allowOverride') },
      { key: 'source', header: this.translate.instant('highAlert.source') },
    ];
  });

  protected readonly overrideColumns = computed<DataTableColumn<HighAlertOverride>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'overriddenAt', header: this.translate.instant('highAlert.when'), alwaysVisible: true },
      { key: 'medicationGenericName', header: this.translate.instant('queue.medication') },
      { key: 'medicationClass', header: this.translate.instant('highAlert.class') },
      { key: 'control', header: this.translate.instant('highAlert.control') },
      { key: 'reason', header: this.translate.instant('pickup.reason') },
      { key: 'overriddenByName', header: this.translate.instant('highAlert.by') },
      { key: 'pharmacyLocationName', header: this.translate.instant('locations.title') },
    ];
  });

  constructor() {
    this.load();
  }

  /**
   * An explicit confirmation is the look-alike control and nothing else's, so the other classes are
   * never offered it — the server refuses it, and a dropdown that offers a refused option is a trap.
   */
  protected controlsFor(medicationClass: HighAlertPolicy['medicationClass']): { label: string; value: HighAlertControl }[] {
    return medicationClass === 'LookAlikeSoundAlike'
      ? this.allControls
      : this.allControls.filter((option) => option.value !== 'ExplicitConfirmation');
  }

  protected load(): void {
    this.error.set(null);

    this.highAlertService.policies().subscribe({
      next: (rows) => this.policies.set(rows),
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('highAlert.loadError')),
    });

    this.highAlertService.lasaGroups().subscribe({
      next: (rows) => this.groups.set(rows),
      error: () => this.groups.set([]),
    });

    this.highAlertService.overrides().subscribe({
      next: (rows) => this.overrides.set(rows),
      error: () => this.overrides.set([]),
    });
  }

  protected onControlChange(row: HighAlertPolicy, control: HighAlertControl): void {
    this.save({ ...row, control });
  }

  protected onAllowOverrideChange(row: HighAlertPolicy, allowOverride: boolean): void {
    this.save({ ...row, allowOverride });
  }

  private save(policy: HighAlertPolicy): void {
    this.highAlertService
      .savePolicy({
        facilityId: policy.facilityId,
        medicationClass: policy.medicationClass,
        control: policy.control,
        allowOverride: policy.allowOverride,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('highAlert.policySaved'));
          this.load();
        },
        error: (error: { message?: string }) => {
          this.error.set(error?.message || this.translate.instant('highAlert.policyError'));
          this.load();
        },
      });
  }

  protected openEditor(group: LasaGroup | null): void {
    this.editingId.set(group?.id ?? null);
    this.editingWasApproved.set(group?.isApproved ?? false);
    this.code.set(group?.code ?? '');
    this.nameEn.set(group?.nameEn ?? '');
    this.nameAr.set(group?.nameAr ?? '');
    this.effectiveFrom.set(group ? fromIsoDate(group.effectiveFrom) : new Date());
    this.effectiveTo.set(group?.effectiveTo ? fromIsoDate(group.effectiveTo) : null);
    this.notes.set(group?.notes ?? '');
    this.members.set(
      [...(group?.members ?? [])]
        .sort((a, b) => a.displayOrder - b.displayOrder)
        .map((m) => ({
          medicationConceptId: m.medicationConceptId,
          medicationCode: m.medicationCode,
          genericNameEn: m.genericNameEn,
          tallManName: m.tallManName ?? '',
        })),
    );
    this.editorError.set(null);
    this.editorOpen.set(true);
  }

  protected addMember(concept: MedicationConceptLookup | null): void {
    if (!concept) {
      return;
    }

    this.pickerRevision.update((n) => n + 1);

    if (this.members().some((m) => m.medicationConceptId === concept.id)) {
      return;
    }

    this.members.update((rows) => [
      ...rows,
      { medicationConceptId: concept.id, medicationCode: concept.code, genericNameEn: concept.genericNameEn, tallManName: '' },
    ]);
  }

  protected setTallMan(index: number, value: string): void {
    this.members.update((rows) => rows.map((row, i) => (i === index ? { ...row, tallManName: value } : row)));
  }

  protected move(index: number, delta: number): void {
    this.members.update((rows) => {
      const next = [...rows];
      const [row] = next.splice(index, 1);
      next.splice(index + delta, 0, row);
      return next;
    });
  }

  protected removeMember(index: number): void {
    this.members.update((rows) => rows.filter((_, i) => i !== index));
  }

  protected saveGroup(): void {
    const from = this.effectiveFrom();

    if (!this.canSaveGroup() || !from) {
      return;
    }

    const to = this.effectiveTo();
    this.saving.set(true);
    this.editorError.set(null);

    this.highAlertService
      .saveLasaGroup({
        id: this.editingId(),
        code: this.code().trim(),
        nameEn: this.nameEn().trim(),
        nameAr: this.nameAr().trim() || null,
        effectiveFrom: localDateKey(from),
        effectiveTo: to ? localDateKey(to) : null,
        notes: this.notes().trim() || null,
        members: this.members().map((m, i) => ({
          medicationConceptId: m.medicationConceptId,
          tallManName: m.tallManName.trim() || null,
          displayOrder: i + 1,
        })),
      })
      .subscribe({
        next: () => {
          this.saving.set(false);
          this.editorOpen.set(false);
          this.toastService.success(
            this.translate.instant(this.editingWasApproved() ? 'highAlert.groupRevised' : 'highAlert.groupSaved'),
          );
          this.load();
        },
        error: (error: { message?: string }) => {
          this.saving.set(false);
          this.editorError.set(error?.message || this.translate.instant('highAlert.groupSaveError'));
        },
      });
  }

  protected async retire(group: LasaGroup): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('highAlert.retireConfirmTitle'),
      message: this.translate.instant('highAlert.retireConfirmMessage', { name: group.nameEn }),
      confirmLabel: this.translate.instant('highAlert.retire'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.highAlertService.retireLasaGroup(group.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('highAlert.groupRetired'));
        this.load();
      },
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('highAlert.retireError')),
    });
  }

  protected approve(group: LasaGroup): void {
    this.highAlertService.approveLasaGroup(group.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('highAlert.groupApproved'));
        this.load();
      },
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('highAlert.approveError')),
    });
  }
}

interface EditableMember {
  medicationConceptId: string;
  medicationCode: string;
  genericNameEn: string;
  tallManName: string;
}

/** A plain calendar date from the API as a local Date for the picker -- never through UTC. */
function fromIsoDate(value: string): Date {
  const [year, month, day] = value.split('-').map(Number);
  return new Date(year, month - 1, day);
}
