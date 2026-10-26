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
import { DatePickerModule } from 'primeng/datepicker';
import { DialogModule } from 'primeng/dialog';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { FormularyStatus } from '../medications/medication.models';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  CommitteeAgendaItemStatus,
  CommitteeDecisionOutcome,
  FormularyAgendaItem,
  FormularyCommitteeMeeting,
} from './formulary.models';
import { FormularyService } from './formulary.service';

const OUTCOMES: CommitteeDecisionOutcome[] = ['Approved', 'ConditionallyApproved', 'Rejected', 'Deferred'];

const STATUSES: FormularyStatus[] = ['Formulary', 'Restricted', 'NonFormulary', 'TemporarilyUnavailable', 'Retired'];

/**
 * The formulary committee cycle (spec §6; HIS-117).
 *
 * The committee itself is the **shared** model — a Pharmacy & Therapeutics committee is a
 * `Committee` row and its meetings are `CommitteeMeeting` rows, the same ones a credentialing
 * committee uses. What this screen adds is the pharmacy half: an agenda built from the formulary
 * requests HIS-085 routes, and a decision that **writes the formulary entry** rather than producing
 * minutes nobody acted on.
 */
@Component({
  selector: 'his-pharmacy-committee-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DatePickerModule,
    DialogModule,
    FormsModule,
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

      <div class="committee">
        <header class="committee__header">
          <div>
            <h1>{{ 'committee.title' | translate }}</h1>
            <p class="committee__subtitle">{{ 'committee.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        @for (meeting of meetings(); track meeting.id) {
          <section class="committee__card">
            <header class="committee__row">
              <div>
                <h2>{{ meeting.committeeName }}</h2>
                <p class="committee__meta">
                  {{ meeting.scheduledAt.slice(0, 16).replace('T', ' ') }} ·
                  {{ 'committee.quorum' | translate }} {{ meeting.quorumRequired }} ·
                  {{ meeting.agendaItemCount }} {{ 'committee.items' | translate }}
                  @if (meeting.openAgendaItemCount > 0) {
                    · {{ meeting.openAgendaItemCount }} {{ 'committee.open' | translate }}
                  }
                </p>
              </div>
              <div class="committee__row">
                <p-tag [severity]="meetingTone(meeting)" [value]="'committee.statuses.' + meeting.status | translate" />
                @if (meeting.hasMinutes) {
                  <p-tag severity="success" [value]="'committee.minutesAttached' | translate" />
                } @else {
                  <p-tag severity="warn" [value]="'committee.noMinutes' | translate" />
                }
                @if (canGovern() && meeting.status === 'Scheduled') {
                  <p-button [text]="true" [label]="'committee.buildAgenda' | translate" (onClick)="buildAgenda(meeting)" />
                }
              </div>
            </header>

            <gl-data-table
              [items]="meeting.agenda"
              [columns]="agendaColumns()"
              [lazy]="false"
              [rowKey]="'id'"
              [rowActions]="agendaActions()"
            >
              <ng-template glCell="item" let-item>
                {{ item.title }}
                @if (item.rationaleNote) {
                  <div class="committee__meta">{{ item.rationaleNote }}</div>
                }
              </ng-template>
              <ng-template glCell="requested" let-item>
                @if (item.requestedFormularyStatus) {
                  {{ 'formulary.statuses.' + item.requestedFormularyStatus | translate }}
                } @else {
                  —
                }
              </ng-template>
              <ng-template glCell="status" let-item>
                <p-tag [severity]="itemTone(item.status)" [value]="'committee.itemStatuses.' + item.status | translate" />
              </ng-template>
              <ng-template glCell="decision" let-item>
                @if (item.decisionOutcome) {
                  <p-tag [severity]="outcomeTone(item.decisionOutcome)" [value]="'committee.outcomes.' + item.decisionOutcome | translate" />
                  <div class="committee__meta">{{ item.decisionSummary }}</div>
                } @else {
                  —
                }
              </ng-template>
            </gl-data-table>
          </section>
        } @empty {
          <p class="committee__empty">{{ 'committee.none' | translate }}</p>
        }
      </div>

      <p-dialog
        [visible]="!!selected()"
        (visibleChange)="$event ? null : close()"
        [modal]="true"
        [style]="{ width: '40rem' }"
        [header]="'committee.decide' | translate"
      >
        @if (selected(); as item) {
          <div class="committee__form">
            <p class="committee__meta">{{ item.title }}</p>
            <p-message severity="info" [closable]="false">{{ 'committee.decideHint' | translate }}</p-message>

            <label class="committee__field" for="decision-outcome">
              {{ 'committee.outcome' | translate }} <span aria-hidden="true">*</span>
              <p-select
                inputId="decision-outcome"
                [options]="outcomes"
                [ngModel]="outcome()"
                (ngModelChange)="outcome.set($event)"
                optionLabel="label"
                optionValue="value"
                appendTo="body"
              />
            </label>

            <label class="committee__field" for="decision-summary">
              {{ 'committee.summary' | translate }} <span aria-hidden="true">*</span>
              <textarea pTextarea id="decision-summary" rows="3" [ngModel]="summary()" (ngModelChange)="summary.set($event)"></textarea>
            </label>

            @if (writesFormulary()) {
              <label class="committee__field" for="decision-status">
                {{ 'committee.newStatus' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="decision-status"
                  [options]="statuses"
                  [ngModel]="status()"
                  (ngModelChange)="status.set($event)"
                  optionLabel="label"
                  optionValue="value"
                  appendTo="body"
                />
              </label>

              <label class="committee__field" for="decision-effective">
                {{ 'committee.effectiveFrom' | translate }} <span aria-hidden="true">*</span>
                <p-datepicker inputId="decision-effective" [ngModel]="effectiveFrom()" (ngModelChange)="effectiveFrom.set($event)" dateFormat="yy-mm-dd" appendTo="body" />
              </label>
              <p class="committee__hint">{{ 'committee.effectiveFromHint' | translate }}</p>

              <label class="committee__field" for="decision-requires-approval">
                <p-checkbox inputId="decision-requires-approval" [binary]="true" [ngModel]="requiresApproval()" (ngModelChange)="requiresApproval.set($event)" />
                {{ 'committee.requiresApproval' | translate }}
              </label>

              <label class="committee__field" for="decision-review">
                {{ 'committee.reviewDate' | translate }}
                <p-datepicker inputId="decision-review" [ngModel]="reviewDate()" (ngModelChange)="reviewDate.set($event)" dateFormat="yy-mm-dd" appendTo="body" [showClear]="true" />
              </label>

              <label class="committee__field" for="decision-rationale">
                {{ 'committee.rationale' | translate }}
                <textarea pTextarea id="decision-rationale" rows="2" [ngModel]="rationale()" (ngModelChange)="rationale.set($event)"></textarea>
              </label>
            }

            @if (dialogError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="committee__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="close()" />
              <p-button [label]="'common.save' | translate" [disabled]="!canSave()" (onClick)="save()" />
            </div>
          </div>
        }
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './committee.page.scss',
})
export class FormularyCommitteePage {
  private readonly formularyService = inject(FormularyService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly meetings = signal<FormularyCommitteeMeeting[]>([]);
  protected readonly selected = signal<FormularyAgendaItem | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly dialogError = signal<string | null>(null);

  protected readonly outcome = signal<CommitteeDecisionOutcome>('Approved');
  protected readonly summary = signal('');
  protected readonly status = signal<FormularyStatus | null>(null);
  protected readonly effectiveFrom = signal<Date | null>(null);
  protected readonly requiresApproval = signal(false);
  protected readonly reviewDate = signal<Date | null>(null);
  protected readonly rationale = signal('');

  protected readonly outcomes = OUTCOMES.map((value) => ({
    value,
    label: this.translate.instant('committee.outcomes.' + value),
  }));

  protected readonly statuses = STATUSES.map((value) => ({
    value,
    label: this.translate.instant('formulary.statuses.' + value),
  }));

  protected readonly canGovern = computed(() => this.permissionService.hasPermission('pharmacy:formulary:govern'));

  /** Only an approval changes the formulary; a rejection or a deferral leaves it alone. */
  protected readonly writesFormulary = computed(() =>
    this.outcome() === 'Approved' || this.outcome() === 'ConditionallyApproved',
  );

  protected readonly agendaColumns = computed<DataTableColumn<FormularyAgendaItem>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('committee.item'), alwaysVisible: true },
      { key: 'requested', header: this.translate.instant('committee.requested') },
      { key: 'status', header: this.translate.instant('common.status') },
      { key: 'decision', header: this.translate.instant('committee.decision') },
    ];
  });

  protected readonly agendaActions = computed<DataTableRowAction<FormularyAgendaItem>[]>(() => [
    {
      icon: 'pi pi-gavel',
      label: this.translate.instant('committee.decide'),
      visible: (item) => item.status === 'Pending' && this.canGovern(),
      onClick: (item) => this.openDecision(item),
    },
    {
      icon: 'pi pi-times',
      label: this.translate.instant('committee.withdraw'),
      severity: 'secondary',
      visible: (item) => item.status === 'Pending' && this.canGovern(),
      onClick: (item) => this.withdraw(item),
    },
  ]);

  constructor() {
    this.load();
  }

  protected meetingTone(meeting: FormularyCommitteeMeeting): 'success' | 'warn' | 'secondary' {
    if (meeting.status === 'Held') {
      return 'success';
    }

    return meeting.status === 'Scheduled' ? 'warn' : 'secondary';
  }

  protected itemTone(status: CommitteeAgendaItemStatus): 'success' | 'warn' | 'secondary' {
    if (status === 'Decided') {
      return 'success';
    }

    return status === 'Pending' ? 'warn' : 'secondary';
  }

  protected outcomeTone(outcome: CommitteeDecisionOutcome): 'success' | 'danger' | 'warn' {
    switch (outcome) {
      case 'Approved':
      case 'ConditionallyApproved':
        return 'success';
      case 'Rejected':
        return 'danger';
      default:
        return 'warn';
    }
  }

  protected load(): void {
    this.error.set(null);

    this.formularyService.committeeMeetings().subscribe({
      next: (rows) => this.meetings.set(rows),
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('committee.loadError')),
    });
  }

  protected buildAgenda(meeting: FormularyCommitteeMeeting): void {
    this.formularyService.buildAgenda(meeting.id).subscribe({
      next: (added) => {
        // The count is what a chair wants to know: an agenda that added nothing means every open
        // request is already tabled, which is a different thing from a failure.
        this.toastService.success(this.translate.instant('committee.agendaBuilt', { count: added }));
        this.load();
      },
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('committee.agendaError')),
    });
  }

  protected openDecision(item: FormularyAgendaItem): void {
    this.selected.set(item);
    this.dialogError.set(null);
    this.outcome.set('Approved');
    this.summary.set('');
    this.status.set(item.requestedFormularyStatus);
    this.effectiveFrom.set(null);
    this.requiresApproval.set(false);
    this.reviewDate.set(null);
    this.rationale.set('');
  }

  protected close(): void {
    this.selected.set(null);
    this.dialogError.set(null);
  }

  protected canSave(): boolean {
    if (this.summary().trim().length === 0) {
      return false;
    }

    // Mirrors the server rule: an approval that does not say what the formulary becomes, and from
    // when, is not a decision anybody can act on.
    return !this.writesFormulary() || (this.status() !== null && this.effectiveFrom() !== null);
  }

  protected save(): void {
    const item = this.selected();

    if (!item || !this.canSave()) {
      return;
    }

    this.dialogError.set(null);

    this.formularyService
      .decideAgendaItem(item.id, {
        outcome: this.outcome(),
        decisionSummary: this.summary(),
        status: this.writesFormulary() ? this.status() : null,
        effectiveFrom: this.writesFormulary() ? this.toDateOnly(this.effectiveFrom()) : null,
        requiresApproval: this.requiresApproval(),
        reviewDate: this.toDateOnly(this.reviewDate()),
        rationaleNotes: this.rationale() || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('committee.decidedToast'));
          this.close();
          this.load();
        },
        error: (error: { message?: string }) =>
          this.dialogError.set(error?.message || this.translate.instant('committee.decisionError')),
      });
  }

  protected withdraw(item: FormularyAgendaItem): void {
    this.formularyService.setAgendaItemStatus(item.id, true, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('committee.withdrawnToast'));
        this.load();
      },
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('committee.decisionError')),
    });
  }

  /** The API takes a date, not an instant: a formulary decision takes effect on a day. */
  private toDateOnly(value: Date | null): string | null {
    if (!value) {
      return null;
    }

    const month = `${value.getMonth() + 1}`.padStart(2, '0');
    const day = `${value.getDate()}`.padStart(2, '0');

    return `${value.getFullYear()}-${month}-${day}`;
  }
}
