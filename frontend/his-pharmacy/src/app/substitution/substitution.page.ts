import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  AuthService,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  localDateKey,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { MedicationAlternativeType } from '../formulary/formulary.models';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  SUBSTITUTION_DECISIONS,
  SUBSTITUTION_SCOPES,
  SubstitutionAcknowledgement,
  SubstitutionDecision,
  SubstitutionRule,
  SubstitutionRuleScope,
  decisionTone,
  scopeNeedsTarget,
  specificity,
} from './substitution.models';
import { SubstitutionService } from './substitution.service';

const ALTERNATIVE_TYPES: MedicationAlternativeType[] = ['Generic', 'Brand', 'TherapeuticInterchange', 'ShortageSubstitute'];

/**
 * Substitution rules and the swaps waiting on a prescriber (spec §40; HIS-097).
 *
 * The position most hospitals actually hold — "generics freely, therapeutic interchange never" —
 * could not be written down before this screen: it lived as one boolean per alternative
 * relationship. Here it is a rule, scoped as narrowly as the hospital wants, with the person who
 * approved it on the row, because a substitution policy nobody owns is not a policy.
 */
@Component({
  selector: 'his-pharmacy-substitution-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    DatePickerModule,
    DatePipe,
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

      <div class="substitution">
        <header class="substitution__header">
          <div>
            <h1>{{ 'substitution.title' | translate }}</h1>
            <p class="substitution__subtitle">{{ 'substitution.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <p-message severity="info" [closable]="false">{{ 'substitution.notice' | translate }}</p-message>

        @if (canGovern()) {
          <section class="substitution__new">
            <h2>{{ 'substitution.addRule' | translate }}</h2>

            <div class="substitution__form">
              <label for="scope">{{ 'substitution.scope' | translate }}</label>
              <p-select
                inputId="scope"
                [options]="scopes"
                [ngModel]="draftScope()"
                (ngModelChange)="draftScope.set($event)"
                optionLabel="label"
                optionValue="value"
                appendTo="body"
              />

              <label for="kind">{{ 'substitution.kind' | translate }}</label>
              <p-select
                inputId="kind"
                [options]="kinds"
                [ngModel]="draftKind()"
                (ngModelChange)="draftKind.set($event)"
                [showClear]="true"
                [placeholder]="'substitution.anyKind' | translate"
                optionLabel="label"
                optionValue="value"
                appendTo="body"
              />

              <label for="decision">{{ 'substitution.decision' | translate }}</label>
              <p-select
                inputId="decision"
                [options]="decisions"
                [ngModel]="draftDecision()"
                (ngModelChange)="draftDecision.set($event)"
                optionLabel="label"
                optionValue="value"
                appendTo="body"
              />

              <label for="from">{{ 'substitution.effectiveFrom' | translate }}</label>
              <p-datepicker
                inputId="from"
                [ngModel]="draftFrom()"
                (ngModelChange)="draftFrom.set($event)"
                dateFormat="yy-mm-dd"
                [showIcon]="true"
                appendTo="body"
              />

              <p-button
                [label]="'substitution.save' | translate"
                [disabled]="!canSaveDraft()"
                (onClick)="saveRule()"
              />
            </div>

            @if (needsTarget()) {
              <p-message severity="warn" [closable]="false">{{ 'substitution.targetNeeded' | translate }}</p-message>
            }
          </section>
        }

        <h2>{{ 'substitution.rules' | translate }}</h2>

        <gl-data-table
          [items]="rules()"
          [columns]="ruleColumns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [rowActions]="ruleActions()"
        >
          <ng-template glCell="scope" let-rule>
            {{ 'substitution.scopes.' + rule.scope | translate }}
            @if (rule.scopeName) {
              <div class="substitution__meta">{{ rule.scopeName }}</div>
            }
            @if (rule.facilityId) {
              <p-tag severity="secondary" [value]="'substitution.facilityRule' | translate" />
            }
          </ng-template>
          <ng-template glCell="kind" let-rule>
            {{ rule.alternativeType ? ('alternatives.types.' + rule.alternativeType | translate) : ('substitution.anyKind' | translate) }}
          </ng-template>
          <ng-template glCell="decision" let-rule>
            <p-tag [severity]="toneOf(rule.decision)" [value]="'substitution.decisions.' + rule.decision | translate" />
          </ng-template>
          <ng-template glCell="effective" let-rule>
            {{ rule.effectiveFrom }}
            @if (rule.effectiveTo) {
              → {{ rule.effectiveTo }}
            }
          </ng-template>
          <ng-template glCell="approvedBy" let-rule>
            {{ rule.approvedByName ?? '—' }}
            @if (rule.approvedAt) {
              <div class="substitution__meta">{{ rule.approvedAt | date: 'short' }}</div>
            }
          </ng-template>
        </gl-data-table>

        <h2>{{ 'substitution.waiting' | translate }}</h2>

        <gl-data-table [items]="acknowledgements()" [columns]="acknowledgementColumns()" [lazy]="false" [rowKey]="'id'">
          <ng-template glCell="proposed" let-item>
            {{ item.proposedName }}
            <div class="substitution__meta">{{ 'alternatives.types.' + item.alternativeType | translate }}</div>
          </ng-template>
          <ng-template glCell="status" let-item>
            <p-tag
              [severity]="item.status === 'Acknowledged' ? 'success' : item.status === 'Declined' ? 'danger' : 'warn'"
              [value]="'substitution.statuses.' + item.status | translate"
            />
            @if (item.decisionNote) {
              <div class="substitution__meta">{{ item.decisionNote }}</div>
            }
          </ng-template>
          <ng-template glCell="prescriberAnswer" let-item>
            @if (item.status === 'Pending') {
              @if (isOwnRequest(item)) {
                <span class="substitution__meta">{{ 'substitution.ownRequest' | translate }}</span>
              } @else if (decliningId() === item.id) {
                <div class="substitution__decline">
                  <textarea
                    pTextarea
                    rows="2"
                    maxlength="1000"
                    [attr.aria-label]="'substitution.declineReason' | translate"
                    [placeholder]="'substitution.declineReason' | translate"
                    [ngModel]="declineNote()"
                    (ngModelChange)="declineNote.set($event)"
                  ></textarea>
                  <div class="substitution__decline-actions">
                    <p-button size="small" [text]="true" [label]="'common.cancel' | translate" (onClick)="decliningId.set(null)" />
                    <p-button
                      size="small"
                      severity="danger"
                      [label]="'substitution.decline' | translate"
                      [disabled]="!declineNote().trim() || deciding()"
                      (onClick)="decide(item, false)"
                    />
                  </div>
                </div>
              } @else {
                <p-button size="small" icon="pi pi-check" [label]="'substitution.acknowledge' | translate" [disabled]="deciding()" (onClick)="decide(item, true)" />
                <p-button size="small" icon="pi pi-times" severity="danger" [text]="true" [label]="'substitution.decline' | translate" (onClick)="startDecline(item)" />
              }
            }
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './substitution.page.scss',
})
export class SubstitutionPage {
  private readonly substitution = inject(SubstitutionService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly auth = inject(AuthService);

  /** The prescriber's side (spec §40): who may answer a request -- never the pharmacist who asked it. */
  protected readonly canAcknowledge = computed(() => this.permissions.hasPermission('pharmacy:substitution:acknowledge'));
  protected readonly decliningId = signal<string | null>(null);
  protected readonly declineNote = signal('');
  protected readonly deciding = signal(false);

  protected readonly rules = signal<SubstitutionRule[]>([]);
  protected readonly acknowledgements = signal<SubstitutionAcknowledgement[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly draftScope = signal<SubstitutionRuleScope>('Enterprise');
  protected readonly draftKind = signal<MedicationAlternativeType | null>(null);
  protected readonly draftDecision = signal<SubstitutionDecision>('Allowed');
  protected readonly draftFrom = signal<Date>(new Date());

  protected readonly canGovern = computed(() => this.permissions.hasPermission('pharmacy:substitution:govern'));

  protected readonly toneOf = decisionTone;

  /** A rule about a concept, group or class has to name one, and this screen only writes the wide ones. */
  protected readonly needsTarget = computed(() => scopeNeedsTarget(this.draftScope()));

  protected readonly scopes = SUBSTITUTION_SCOPES.map((value) => ({
    label: this.translate.instant('substitution.scopes.' + value),
    value,
  }));

  protected readonly decisions = SUBSTITUTION_DECISIONS.map((value) => ({
    label: this.translate.instant('substitution.decisions.' + value),
    value,
  }));

  protected readonly kinds = ALTERNATIVE_TYPES.map((value) => ({
    label: this.translate.instant('alternatives.types.' + value),
    value,
  }));

  protected readonly ruleColumns = computed<DataTableColumn<SubstitutionRule>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'scope', header: this.translate.instant('substitution.scope'), alwaysVisible: true },
      { key: 'kind', header: this.translate.instant('substitution.kind') },
      { key: 'decision', header: this.translate.instant('substitution.decision') },
      { key: 'effective', header: this.translate.instant('substitution.effective') },
      { key: 'approvedBy', header: this.translate.instant('substitution.approvedBy') },
    ];
  });

  protected readonly ruleActions = computed<DataTableRowAction<SubstitutionRule>[]>(() => [
    {
      icon: 'pi pi-times',
      label: this.translate.instant('substitution.withdraw'),
      severity: 'danger',
      visible: () => this.canGovern(),
      onClick: (rule) => this.withdraw(rule),
    },
  ]);

  protected readonly acknowledgementColumns = computed<DataTableColumn<SubstitutionAcknowledgement>[]>(() => {
    this.translate.currentLang();
    const columns: DataTableColumn<SubstitutionAcknowledgement>[] = [
      { key: 'patientName', header: this.translate.instant('queue.patient'), alwaysVisible: true },
      { key: 'orderedName', header: this.translate.instant('substitution.ordered') },
      { key: 'proposed', header: this.translate.instant('substitution.proposed') },
      { key: 'status', header: this.translate.instant('common.status') },
    ];

    if (this.canAcknowledge()) {
      columns.push({ key: 'prescriberAnswer', header: this.translate.instant('substitution.prescriberAnswer'), exportable: false });
    }

    return columns;
  });

  constructor() {
    this.load();
  }

  protected canSaveDraft(): boolean {
    return !this.needsTarget();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.substitution.rules().subscribe({
      next: (rows) => {
        // Most specific first, the same order the server resolves them in: the rule at the top is
        // the one that actually decides a given swap.
        this.rules.set([...rows].sort((a, b) => specificity(b) - specificity(a)));
        this.loading.set(false);
      },
      error: () => {
        this.error.set(this.translate.instant('substitution.loadFailed'));
        this.loading.set(false);
      },
    });

    this.substitution.acknowledgements(null, false).subscribe({
      next: (rows) => this.acknowledgements.set(rows),
      error: () => this.acknowledgements.set([]),
    });
  }

  protected saveRule(): void {
    if (!this.canSaveDraft()) {
      return;
    }

    const from = this.draftFrom();

    this.substitution
      .saveRule({
        scope: this.draftScope(),
        decision: this.draftDecision(),
        alternativeType: this.draftKind(),
        effectiveFrom: localDateKey(from),
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('substitution.saved'));
          this.load();
        },
        error: (err: { message?: string }) =>
          this.toastService.error(err?.message || this.translate.instant('substitution.saveFailed')),
      });
  }

  protected isOwnRequest(item: SubstitutionAcknowledgement): boolean {
    return item.requestedByUserId === this.auth.currentUser()?.userId;
  }

  protected startDecline(item: SubstitutionAcknowledgement): void {
    this.declineNote.set('');
    this.decliningId.set(item.id);
  }

  /** Declining needs a reason (the server refuses one without); agreeing does not. */
  protected decide(item: SubstitutionAcknowledgement, acknowledged: boolean): void {
    const note = acknowledged ? null : this.declineNote().trim();

    if (!acknowledged && !note) {
      return;
    }

    this.deciding.set(true);
    this.substitution.decide(item.id, acknowledged, note).subscribe({
      next: () => {
        this.deciding.set(false);
        this.decliningId.set(null);
        this.toastService.success(this.translate.instant(acknowledged ? 'substitution.acknowledged' : 'substitution.declined'));
        this.load();
      },
      error: (err: { message?: string }) => {
        this.deciding.set(false);
        this.toastService.error(err?.message || this.translate.instant('substitution.saveFailed'));
      },
    });
  }

  protected withdraw(rule: SubstitutionRule): void {
    this.substitution.withdrawRule(rule.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('substitution.withdrawn'));
        this.load();
      },
      error: (err: { message?: string }) =>
        this.toastService.error(err?.message || this.translate.instant('substitution.saveFailed')),
    });
  }
}
