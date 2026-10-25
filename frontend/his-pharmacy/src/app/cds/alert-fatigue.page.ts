import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  AuthService,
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
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { VerificationIssueSeverity } from '../queue/queue.models';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  AlertFatigueReport,
  CdsDemotionProposal,
  CdsDemotionProposalStatus,
  RuleFatigueRow,
  SEVERITY_ORDER,
  isQuieter,
} from './cds.models';
import { CdsService } from './cds.service';

/**
 * Alert fatigue and the demotion proposals raised from it (spec §17; HIS-123 built the endpoints,
 * HIS-168 the screen).
 *
 * <p>
 * Three things on one page because they are one argument: <b>the rollup</b> says which alerts pharmacists
 * are overriding, <b>a proposal</b> says what should be done about one, and <b>a decision</b> settles it.
 * Splitting them would mean reading the evidence in one place and acting on it in another, which is how a
 * governance record ends up with proposals nobody can trace back to numbers.
 * </p>
 *
 * <p>
 * <b>A kind with no data is not a kind with an override rate of zero.</b> The backend returns
 * <code>hasData: false</code> and refuses to propose a demotion for it, and this page shows "no data"
 * rather than a nought — a rule nobody has triggered is not a rule nobody minds.
 * </p>
 */
@Component({
  selector: 'his-pharmacy-alert-fatigue-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DatePickerModule,
    DecimalPipe,
    DialogModule,
    FormsModule,
    InputNumberModule,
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

      <div class="fatigue">
        <header class="fatigue__header">
          <div>
            <h1>{{ 'fatigue.title' | translate }}</h1>
            <p class="fatigue__subtitle">{{ 'fatigue.subtitle' | translate }}</p>
          </div>
          <div class="fatigue__header-actions">
            <label class="fatigue__field" for="fatigue-from">
              {{ 'waste.from' | translate }}
              <p-datepicker
                inputId="fatigue-from"
                [ngModel]="fromDate()"
                (ngModelChange)="fromDate.set($event)"
                dateFormat="yy-mm-dd"
                [showIcon]="true"
              />
            </label>
            <label class="fatigue__field" for="fatigue-to">
              {{ 'waste.to' | translate }}
              <p-datepicker
                inputId="fatigue-to"
                [ngModel]="toDate()"
                (ngModelChange)="toDate.set($event)"
                dateFormat="yy-mm-dd"
                [showIcon]="true"
              />
            </label>
            <label class="fatigue__field" for="fatigue-threshold">
              {{ 'fatigue.threshold' | translate }}
              <p-inputnumber
                inputId="fatigue-threshold"
                [ngModel]="threshold()"
                (ngModelChange)="threshold.set($event)"
                [min]="0"
                [max]="100"
                suffix=" %"
              />
            </label>
            <label class="fatigue__field" for="fatigue-minimum">
              {{ 'fatigue.minimumFires' | translate }}
              <p-inputnumber
                inputId="fatigue-minimum"
                [ngModel]="minimumFires()"
                (ngModelChange)="minimumFires.set($event)"
                [min]="1"
              />
            </label>
            <p-button icon="pi pi-search" [label]="'waste.run' | translate" (onClick)="load()" />
          </div>
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        @if (report(); as report) {
          <!-- Kinds with data and kinds WITHOUT are stated separately and never summed: a rule nobody
               has triggered is not a rule nobody minds, and the contrast that matters most is in the
               override-rate column, where rows are actually compared. -->
          <p class="fatigue__summary">
            {{ 'fatigue.rulesWithData' | translate }} <strong>{{ report.rulesWithData }}</strong> ·
            {{ 'fatigue.rulesWithoutData' | translate }} <strong>{{ report.rulesWithoutData }}</strong> ·
            {{ 'fatigue.candidates' | translate }} <strong>{{ report.demotionCandidates }}</strong>
          </p>

          <p class="fatigue__meta">
            {{ 'waste.period' | translate }} {{ report.fromDate }} – {{ report.toDate }} ·
            {{ 'fatigue.measuredAt' | translate }} {{ report.overrideRateThreshold | number: '1.0-1' }} % /
            {{ report.minimumFires }}
          </p>

          <gl-data-table
            [items]="report.rows"
            [columns]="rowColumns()"
            [loading]="loading()"
            [lazy]="false"
            [rowKey]="'kind'"
            [rowActions]="proposeActions()"
          >
            <ng-template glCell="shownAs" let-row>
              <p-tag [severity]="severityTone(row.severity)" [value]="'review.severities.' + row.severity | translate" />
              @if (row.isInterruptive) {
                <div class="fatigue__meta">{{ 'fatigue.interruptive' | translate }}</div>
              }
            </ng-template>
            <ng-template glCell="overrideRate" let-row>
              <!-- A measured zero and no data are different answers and must not print the same. -->
              @if (row.overrideRate === null) {
                <span class="fatigue__meta">{{ 'fatigue.noData' | translate }}</span>
              } @else {
                <span [class.fatigue__alert]="row.proposesDemotion">{{ row.overrideRate | number: '1.0-1' }} %</span>
              }
            </ng-template>
            <ng-template glCell="commonestReason" let-row>
              @if (row.overrideReasons.length > 0) {
                {{ row.overrideReasons[0].reasonName }}
                <div class="fatigue__meta">{{ row.overrideReasons[0].share | number: '1.0-1' }} %</div>
              } @else {
                —
              }
            </ng-template>
          </gl-data-table>
        }

        <section class="fatigue__proposals">
          <header class="fatigue__proposals-header">
            <h2>{{ 'fatigue.proposals' | translate }}</h2>
            <label class="fatigue__check" for="fatigue-open-only">
              <p-checkbox
                inputId="fatigue-open-only"
                [binary]="true"
                [ngModel]="openOnly()"
                (ngModelChange)="onOpenOnlyChange($event)"
              />
              {{ 'fatigue.openOnly' | translate }}
            </label>
          </header>

          <gl-data-table
            [items]="proposals()"
            [columns]="proposalColumns()"
            [lazy]="false"
            [rowKey]="'id'"
            [rowActions]="decideActions()"
          >
            <ng-template glCell="change" let-proposal>
              {{ 'review.severities.' + proposal.observedSeverity | translate }} →
              {{ 'review.severities.' + proposal.proposedSeverity | translate }}
              <div class="fatigue__meta">
                {{ (proposal.observedInterruptive ? 'fatigue.interruptive' : 'fatigue.quiet') | translate }}
                → {{ (proposal.proposedInterruptive ? 'fatigue.interruptive' : 'fatigue.quiet') | translate }}
              </div>
            </ng-template>
            <ng-template glCell="evidence" let-proposal>
              {{ proposal.overrideRate | number: '1.0-1' }} %
              <div class="fatigue__meta">{{ proposal.overriddenCount }} / {{ proposal.fireCount }}</div>
            </ng-template>
            <!-- The maker. Named in the row and again in the decision dialog, because a decision made
                 without knowing who proposed it is not a check on anything. -->
            <ng-template glCell="proposedBy" let-proposal>
              {{ proposal.proposedByName }}
              <div class="fatigue__meta">{{ proposal.proposedAt.slice(0, 10) }}</div>
            </ng-template>
            <ng-template glCell="status" let-proposal>
              <p-tag [severity]="statusTone(proposal.status)" [value]="'fatigue.statuses.' + proposal.status | translate" />
            </ng-template>
            <ng-template glCell="decidedBy" let-proposal>
              @if (proposal.decidedByName) {
                {{ proposal.decidedByName }}
                <div class="fatigue__meta">{{ proposal.decisionNotes }}</div>
              } @else {
                —
              }
            </ng-template>
          </gl-data-table>
        </section>
      </div>

      <!-- Proposing: the numbers are not in this form on purpose. -->
      <p-dialog
        [visible]="!!proposing()"
        (visibleChange)="$event ? null : closePropose()"
        [modal]="true"
        [style]="{ width: '38rem' }"
        [header]="'fatigue.propose' | translate"
      >
        @if (proposing(); as row) {
          <div class="fatigue__dialog">
            <p class="fatigue__meta">
              {{ 'cds.kinds.' + row.kind | translate }} ·
              {{ 'fatigue.shownAs' | translate }} {{ 'review.severities.' + row.severity | translate }}
              @if (row.isInterruptive) {
                · {{ 'fatigue.interruptive' | translate }}
              }
            </p>

            <p class="fatigue__hint">{{ 'fatigue.evidenceRemeasured' | translate }}</p>

            <label class="fatigue__field" for="fatigue-severity">
              {{ 'fatigue.proposedSeverity' | translate }}
              <p-select
                inputId="fatigue-severity"
                [ngModel]="proposedSeverity()"
                (ngModelChange)="proposedSeverity.set($event)"
                [options]="severityOptions"
                optionLabel="label"
                optionValue="value"
                fluid
              />
            </label>

            <label class="fatigue__check" for="fatigue-interruptive">
              <p-checkbox
                inputId="fatigue-interruptive"
                [binary]="true"
                [ngModel]="proposedInterruptive()"
                (ngModelChange)="proposedInterruptive.set($event)"
              />
              {{ 'fatigue.stillInterruptive' | translate }}
            </label>

            @if (!proposalIsQuieter()) {
              <!-- Mirrors the aggregate's own rule so the page does not offer a proposal that cannot
                   succeed. The server still decides. -->
              <p-message severity="warn" [closable]="false">{{ 'fatigue.notQuieter' | translate }}</p-message>
            }

            @if (dialogError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }
          </div>
        }

        <ng-template #footer>
          <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="closePropose()" />
          <p-button
            [label]="'fatigue.propose' | translate"
            [disabled]="submitting() || !proposalIsQuieter()"
            (onClick)="propose()"
          />
        </ng-template>
      </p-dialog>

      <!-- Deciding: the proposer is named here, not only in the table behind the dialog. -->
      <p-dialog
        [visible]="!!deciding()"
        (visibleChange)="$event ? null : closeDecide()"
        [modal]="true"
        [style]="{ width: '40rem' }"
        [header]="'fatigue.decide' | translate"
      >
        @if (deciding(); as proposal) {
          <div class="fatigue__dialog">
            <p class="fatigue__meta">
              {{ 'cds.kinds.' + proposal.kind | translate }} ·
              {{ 'review.severities.' + proposal.observedSeverity | translate }} →
              {{ 'review.severities.' + proposal.proposedSeverity | translate }}
            </p>

            <p class="fatigue__evidence">
              {{ 'fatigue.evidence' | translate }}: {{ proposal.overrideRate | number: '1.0-1' }} %
              ({{ proposal.overriddenCount }} / {{ proposal.fireCount }}) ·
              {{ proposal.fromDate }} – {{ proposal.toDate }}
            </p>

            <!-- THE maker-checker surface. Always shown, so the second pair of eyes knows whose work it
                 is looking at. -->
            <p class="fatigue__proposer">
              {{ 'fatigue.proposedBy' | translate }}: <strong>{{ proposal.proposedByName }}</strong>
              · {{ proposal.proposedAt.slice(0, 16).replace('T', ' ') }}
            </p>

            @if (decidingOwnProposal()) {
              <!-- A warning, not a block. The server permits it, and a client-side refusal would be a
                   rule this page invented. See the LOG. -->
              <p-message severity="warn" [closable]="false">{{ 'fatigue.decidingOwn' | translate }}</p-message>
            }

            <label class="fatigue__field" for="fatigue-notes">
              {{ 'fatigue.decisionNotes' | translate }} <span aria-hidden="true">*</span>
              <textarea
                pTextarea
                id="fatigue-notes"
                rows="3"
                [ngModel]="decisionNotes()"
                (ngModelChange)="decisionNotes.set($event)"
                [placeholder]="'fatigue.decisionNotesHint' | translate"
              ></textarea>
            </label>

            @if (dialogError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }
          </div>
        }

        <ng-template #footer>
          <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="closeDecide()" />
          <p-button
            severity="secondary"
            [label]="'fatigue.decline' | translate"
            [disabled]="submitting() || !decisionNotes()"
            (onClick)="decide(false)"
          />
          <p-button
            [label]="'fatigue.accept' | translate"
            [disabled]="submitting() || !decisionNotes()"
            (onClick)="decide(true)"
          />
        </ng-template>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './alert-fatigue.page.scss',
})
export class AlertFatiguePage {
  private readonly cdsService = inject(CdsService);
  private readonly authService = inject(AuthService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly report = signal<AlertFatigueReport | null>(null);
  protected readonly proposals = signal<CdsDemotionProposal[]>([]);
  protected readonly proposing = signal<RuleFatigueRow | null>(null);
  protected readonly deciding = signal<CdsDemotionProposal | null>(null);

  protected readonly loading = signal(false);
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly dialogError = signal<string | null>(null);

  protected readonly fromDate = signal<Date | null>(null);
  protected readonly toDate = signal<Date | null>(null);
  protected readonly threshold = signal<number | null>(null);
  protected readonly minimumFires = signal<number | null>(null);
  protected readonly openOnly = signal(true);

  protected readonly proposedSeverity = signal<VerificationIssueSeverity>('Informational');
  protected readonly proposedInterruptive = signal(false);
  protected readonly decisionNotes = signal<string | null>(null);

  protected readonly canGovern = computed(() => this.permissionService.hasPermission('pharmacy:cds:govern'));

  /** Only ever quieter, which is what "demotion" means and what the aggregate enforces. */
  protected readonly proposalIsQuieter = computed(() => {
    const row = this.proposing();

    if (!row) {
      return false;
    }

    return isQuieter(row.severity, row.isInterruptive, this.proposedSeverity(), this.proposedInterruptive());
  });

  /**
   * Whether the person about to decide is the person who proposed.
   *
   * <b>Surfaced, not enforced.</b> The backend records the two separately — the proposal carries both
   * `proposedByUserId` and `decidedByUserId` — but `CdsDemotionProposal.Decide` checks only that the
   * proposal is open, that a decider is named and that notes were given: <b>it does not refuse a
   * self-decision.</b> Blocking it here would be a rule this page invented, invisible to every other
   * caller of the same endpoint; warning makes the situation legible without pretending to be the gate.
   */
  protected readonly decidingOwnProposal = computed(() => {
    const proposal = this.deciding();
    const userId = this.authService.currentUser()?.userId ?? null;

    return !!proposal && !!userId && proposal.proposedByUserId === userId;
  });

  protected readonly severityOptions: { label: string; value: VerificationIssueSeverity }[] = SEVERITY_ORDER.map(
    (value) => ({ label: `review.severities.${value}`, value }),
  );

  protected readonly rowColumns = computed<DataTableColumn<RuleFatigueRow>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'kind', header: this.translate.instant('fatigue.kind'), alwaysVisible: true, cell: (row) => this.translate.instant('cds.kinds.' + row.kind) },
      { key: 'shownAs', header: this.translate.instant('fatigue.shownAs'), exportable: false },
      { key: 'fires', header: this.translate.instant('fatigue.fires'), cell: (row) => `${row.fireCount}` },
      { key: 'overridden', header: this.translate.instant('fatigue.overridden'), cell: (row) => `${row.overriddenCount}` },
      { key: 'overrideRate', header: this.translate.instant('fatigue.overrideRate'), exportable: false },
      { key: 'commonestReason', header: this.translate.instant('fatigue.commonestReason'), exportable: false },
      { key: 'reading', header: this.translate.instant('fatigue.reading'), cell: (row) => row.explanation },
    ];
  });

  protected readonly proposeActions = computed<DataTableRowAction<RuleFatigueRow>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-megaphone',
        label: this.translate.instant('fatigue.propose'),
        visible: (row) => row.hasData && this.canGovern(),
        onClick: (row) => this.openPropose(row),
      },
    ];
  });

  protected readonly proposalColumns = computed<DataTableColumn<CdsDemotionProposal>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'kind', header: this.translate.instant('fatigue.kind'), alwaysVisible: true, cell: (row) => this.translate.instant('cds.kinds.' + row.kind) },
      { key: 'change', header: this.translate.instant('fatigue.change'), exportable: false },
      { key: 'evidence', header: this.translate.instant('fatigue.evidence'), exportable: false },
      { key: 'proposedBy', header: this.translate.instant('fatigue.proposedBy'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'decidedBy', header: this.translate.instant('fatigue.decidedBy'), exportable: false },
    ];
  });

  protected readonly decideActions = computed<DataTableRowAction<CdsDemotionProposal>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-check-square',
        label: this.translate.instant('fatigue.decide'),
        visible: (proposal) => proposal.status === 'Proposed' && this.canGovern(),
        onClick: (proposal) => this.openDecide(proposal),
      },
    ];
  });

  constructor() {
    this.load();
    this.loadProposals();
  }

  protected severityTone(severity: VerificationIssueSeverity): 'success' | 'danger' | 'warn' | 'secondary' {
    switch (severity) {
      case 'Contraindicated':
        return 'danger';
      case 'Significant':
        return 'warn';
      case 'Monitor':
        return 'secondary';
      default:
        return 'success';
    }
  }

  protected statusTone(status: CdsDemotionProposalStatus): 'success' | 'danger' | 'warn' | 'secondary' {
    switch (status) {
      case 'Accepted':
        return 'success';
      case 'Declined':
        return 'danger';
      case 'Withdrawn':
        return 'secondary';
      default:
        return 'warn';
    }
  }

  protected onOpenOnlyChange(value: boolean): void {
    this.openOnly.set(value);
    this.loadProposals();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.cdsService
      .alertFatigue({
        fromDate: isoDate(this.fromDate()),
        toDate: isoDate(this.toDate()),
        overrideRateThreshold: this.threshold(),
        minimumFires: this.minimumFires(),
      })
      .subscribe({
        next: (report) => {
          this.report.set(report);
          this.loading.set(false);
        },
        error: (error: { message?: string }) => {
          this.error.set(error?.message || this.translate.instant('fatigue.loadError'));
          this.loading.set(false);
        },
      });
  }

  protected loadProposals(): void {
    this.cdsService.demotions(this.openOnly()).subscribe({
      next: (proposals) => this.proposals.set(proposals),
      error: (error: { message?: string }) =>
        this.error.set(error?.message || this.translate.instant('fatigue.loadError')),
    });
  }

  protected openPropose(row: RuleFatigueRow): void {
    this.proposing.set(row);
    this.dialogError.set(null);

    // Opens on the quietest option that is actually quieter than what is in force, rather than on the
    // current setting, which would offer a proposal the server must refuse.
    this.proposedSeverity.set('Informational');
    this.proposedInterruptive.set(false);
  }

  protected closePropose(): void {
    this.proposing.set(null);
    this.dialogError.set(null);
  }

  protected openDecide(proposal: CdsDemotionProposal): void {
    this.deciding.set(proposal);
    this.decisionNotes.set(null);
    this.dialogError.set(null);
  }

  protected closeDecide(): void {
    this.deciding.set(null);
    this.dialogError.set(null);
  }

  protected propose(): void {
    const row = this.proposing();

    if (!row) {
      return;
    }

    this.submitting.set(true);
    this.dialogError.set(null);

    this.cdsService
      .proposeDemotion({
        kind: row.kind,
        proposedSeverity: this.proposedSeverity(),
        proposedInterruptive: this.proposedInterruptive(),
        // The same window the rollup was read over, so the proposal's evidence matches what was on
        // screen when somebody decided to raise it.
        fromDate: isoDate(this.fromDate()),
        toDate: isoDate(this.toDate()),
        facilityId: null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('fatigue.proposedToast'));
          this.submitting.set(false);
          this.closePropose();
          this.loadProposals();
        },
        error: (error: { message?: string }) => this.fail(error),
      });
  }

  protected decide(accept: boolean): void {
    const proposal = this.deciding();
    const notes = this.decisionNotes()?.trim();

    if (!proposal || !notes) {
      return;
    }

    this.submitting.set(true);
    this.dialogError.set(null);

    this.cdsService.decideDemotion(proposal.id, accept, notes).subscribe({
      next: () => {
        this.toastService.success(
          this.translate.instant(accept ? 'fatigue.acceptedToast' : 'fatigue.declinedToast'),
        );
        this.submitting.set(false);
        this.closeDecide();
        this.loadProposals();

        // Accepting cuts a new rule version, so the rollup's "shown as" column is now stale.
        if (accept) {
          this.load();
        }
      },
      error: (error: { message?: string }) => this.fail(error),
    });
  }

  private fail(error: { message?: string }): void {
    this.dialogError.set(error?.message || this.translate.instant('fatigue.actionError'));
    this.submitting.set(false);
  }
}

/**
 * The picker gives a local `Date`; the endpoint takes a `DateOnly`.
 *
 * `toISOString()` converts to UTC first, so a date chosen in a zone ahead of UTC becomes the previous
 * day — and an override rate read over "this month" would quietly start on the last day of the last one.
 */
export function isoDate(value: Date | null): string | null {
  if (!value) {
    return null;
  }

  const month = `${value.getMonth() + 1}`.padStart(2, '0');
  const day = `${value.getDate()}`.padStart(2, '0');

  return `${value.getFullYear()}-${month}-${day}`;
}
