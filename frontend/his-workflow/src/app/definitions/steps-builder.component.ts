import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonComponent, InputComponent } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { CheckboxModule } from 'primeng/checkbox';
import { TextareaModule } from 'primeng/textarea';
import { WorkflowApiService } from '../shared/workflow-api.service';

type BuilderStepType = 'Approval' | 'HumanTask' | 'Notification' | 'Timer';
type BuilderResolver = 'DirectManager' | 'SpecificUser' | 'Role' | 'Initiator' | 'ContextUser';

interface BuilderStep {
  type: BuilderStepType;
  title: string;
  resolver: BuilderResolver;
  userId: string | null;
  roleName: string;
  contextKey: string;
  policy: 'Any' | 'All' | 'Quorum';
  quorumCount: number | null;
  disallowSelfApproval: boolean;
  slaHours: number | null;
  notificationBody: string;
  /** Notification steps only: render a published template instead of the inline title/message. */
  templateCode: string | null;
  delayMinutes: number | null;
}

/**
 * A no-JSON authoring surface for the common case: an ordered chain of steps that always ends in
 * an approved terminal, with rejection ending the workflow (the engine's default). Branching or
 * conditional graphs stay in the advanced JSON editor — this builder detects graphs it cannot
 * represent and tells the parent to fall back.
 */
@Component({
  selector: 'his-workflow-steps-builder',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonComponent, InputComponent, FormsModule, SelectModule, CheckboxModule, TextareaModule, TranslatePipe],
  template: `
    <div class="steps-builder">
      @if (steps().length === 0) {
        <p class="steps-builder__empty">{{ 'definitions.builder.empty' | translate }}</p>
      }

      @for (step of steps(); track $index; let index = $index; let last = $last) {
        <div class="steps-builder__step">
          <div class="steps-builder__step-header">
            <span class="steps-builder__step-number">{{ index + 1 }}</span>
            <strong>{{ typeLabelKey(step.type) | translate }}</strong>
            <span class="steps-builder__step-actions">
              <gl-button variant="ghost" [disabled]="index === 0" (click)="move(index, -1)">↑</gl-button>
              <gl-button variant="ghost" [disabled]="last" (click)="move(index, 1)">↓</gl-button>
              <gl-button variant="danger" (click)="remove(index)">{{ 'definitions.builder.remove' | translate }}</gl-button>
            </span>
          </div>

          <div class="steps-builder__step-grid">
            @if (step.type === 'Notification') {
              <label class="steps-builder__field" [for]="'content-' + index">
                <span class="steps-builder__field-label">{{ 'definitions.builder.content' | translate }}</span>
                <p-select
                  [inputId]="'content-' + index"
                  [options]="contentOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [ngModel]="step.templateCode"
                  (ngModelChange)="patch(index, { templateCode: $event })"
                  fluid
                />
              </label>
            }

            @if (step.type !== 'Timer' && !step.templateCode) {
              <gl-input
                [label]="(step.type === 'Notification' ? 'definitions.builder.notificationTitle' : 'definitions.builder.taskTitle') | translate"
                [ngModel]="step.title"
                (ngModelChange)="patch(index, { title: $event })"
              />
            }

            @if (step.type === 'Approval' || step.type === 'HumanTask' || step.type === 'Notification') {
              <label class="steps-builder__field" [for]="'resolver-' + index">
                <span class="steps-builder__field-label">
                  {{ (step.type === 'Notification' ? 'definitions.builder.recipient' : 'definitions.builder.assignee') | translate }}
                </span>
                <p-select
                  [inputId]="'resolver-' + index"
                  [options]="resolverOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [ngModel]="step.resolver"
                  (ngModelChange)="patch(index, { resolver: $event })"
                  fluid
                />
              </label>

              @if (step.resolver === 'SpecificUser') {
                <label class="steps-builder__field" [for]="'user-' + index">
                  <span class="steps-builder__field-label">{{ 'definitions.builder.user' | translate }}</span>
                  <p-select
                    [inputId]="'user-' + index"
                    [options]="userOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [filter]="true"
                    [placeholder]="'definitions.builder.chooseUser' | translate"
                    [ngModel]="step.userId"
                    (ngModelChange)="patch(index, { userId: $event })"
                    fluid
                  />
                </label>
              }
              @if (step.resolver === 'Role') {
                <gl-input
                  [label]="'definitions.builder.roleName' | translate"
                  [ngModel]="step.roleName"
                  (ngModelChange)="patch(index, { roleName: $event })"
                />
              }
              @if (step.resolver === 'ContextUser') {
                <gl-input
                  [label]="'definitions.builder.contextKey' | translate"
                  [ngModel]="step.contextKey"
                  (ngModelChange)="patch(index, { contextKey: $event })"
                />
              }
            }

            @if (step.type === 'Approval') {
              <label class="steps-builder__field" [for]="'policy-' + index">
                <span class="steps-builder__field-label">{{ 'definitions.builder.approvalRule' | translate }}</span>
                <p-select
                  [inputId]="'policy-' + index"
                  [options]="policyOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [ngModel]="step.policy"
                  (ngModelChange)="patch(index, { policy: $event })"
                  fluid
                />
              </label>
              @if (step.policy === 'Quorum') {
                <gl-input
                  [label]="'definitions.builder.quorumCount' | translate"
                  type="number"
                  [ngModel]="step.quorumCount"
                  (ngModelChange)="patch(index, { quorumCount: toNumber($event) })"
                />
              }
              <label class="steps-builder__checkbox" [for]="'sod-' + index">
                <p-checkbox
                  [inputId]="'sod-' + index"
                  [binary]="true"
                  [ngModel]="step.disallowSelfApproval"
                  (ngModelChange)="patch(index, { disallowSelfApproval: $event })"
                />
                <span>{{ 'definitions.builder.disallowSelfApproval' | translate }}</span>
              </label>
            }

            @if (step.type === 'Approval' || step.type === 'HumanTask') {
              <gl-input
                [label]="'definitions.builder.slaHours' | translate"
                type="number"
                [ngModel]="step.slaHours"
                (ngModelChange)="patch(index, { slaHours: toNumber($event) })"
              />
            }

            @if (step.type === 'Notification' && !step.templateCode) {
              <label class="steps-builder__field steps-builder__field--wide" [for]="'body-' + index">
                <span class="steps-builder__field-label">{{ 'definitions.builder.message' | translate }}</span>
                <textarea
                  pTextarea
                  [id]="'body-' + index"
                  rows="2"
                  [ngModel]="step.notificationBody"
                  (ngModelChange)="patch(index, { notificationBody: $event })"
                ></textarea>
              </label>
            }

            @if (step.type === 'Timer') {
              <gl-input
                [label]="'definitions.builder.delayMinutes' | translate"
                type="number"
                [ngModel]="step.delayMinutes"
                (ngModelChange)="patch(index, { delayMinutes: toNumber($event) })"
              />
            }
          </div>
        </div>
      }

      <div class="steps-builder__add">
        <span class="steps-builder__add-label">{{ 'definitions.builder.addStep' | translate }}</span>
        <gl-button variant="secondary" (click)="add('Approval')">{{ typeLabelKey('Approval') | translate }}</gl-button>
        <gl-button variant="secondary" (click)="add('HumanTask')">{{ typeLabelKey('HumanTask') | translate }}</gl-button>
        <gl-button variant="secondary" (click)="add('Notification')">{{ typeLabelKey('Notification') | translate }}</gl-button>
        <gl-button variant="secondary" (click)="add('Timer')">{{ typeLabelKey('Timer') | translate }}</gl-button>
      </div>

      <p class="steps-builder__hint">
        {{ 'definitions.builder.hint' | translate }}
        <code>{{ '{' }}{{ '{' }}employeeName{{ '}' }}{{ '}' }}</code>.
      </p>
    </div>
  `,
})
export class StepsBuilderComponent {
  private readonly workflowApi = inject(WorkflowApiService);
  private readonly translate = inject(TranslateService);

  protected readonly steps = signal<BuilderStep[]>([]);
  protected readonly userOptions = signal<{ label: string; value: string }[]>([]);
  /** Codes with a published in-app English version -- English is the engine's fallback, so these always render. */
  private readonly publishedTemplateCodes = signal<string[]>([]);

  // null = inline title and message. A code already in the graph stays selectable even if this user
  // cannot list templates (workflow:templates:manage), so loading a definition never drops it.
  protected readonly contentOptions = computed(() => {
    this.translate.currentLang();
    const codes = new Set([
      ...this.publishedTemplateCodes(),
      ...this.steps().map((s) => s.templateCode).filter((c): c is string => !!c),
    ]);
    return [
      { label: this.translate.instant('definitions.builder.inlineMessage'), value: null as string | null },
      ...[...codes].sort().map((code) => ({
        label: this.translate.instant('definitions.builder.templateOption', { code }),
        value: code as string | null,
      })),
    ];
  });

  @Output() readonly jsonChange = new EventEmitter<string>();

  /** Emitted when an existing graph cannot be represented as a simple chain — the parent should fall back to the JSON editor. */
  @Output() readonly loadFailed = new EventEmitter<void>();

  private readonly resolverValues: BuilderResolver[] = ['DirectManager', 'SpecificUser', 'Role', 'Initiator', 'ContextUser'];
  private readonly policyValues: BuilderStep['policy'][] = ['Any', 'All', 'Quorum'];

  // Labels are translated; the values written into the steps JSON stay the raw enum strings.
  protected readonly resolverOptions = computed(() => {
    // Reading currentLang() makes the labels re-render on a language switch.
    this.translate.currentLang();
    return this.resolverValues.map((value) => ({
      label: this.translate.instant(`definitions.enums.resolver.${value}`),
      value,
    }));
  });

  protected readonly policyOptions = computed(() => {
    this.translate.currentLang();
    return this.policyValues.map((value) => ({
      label: this.translate.instant(`definitions.enums.approvalPolicy.${value}`),
      value,
    }));
  });

  constructor() {
    this.workflowApi.listAssignableUsers().subscribe({
      next: (users) => this.userOptions.set(users.map((u) => ({ label: u.username, value: u.id }))),
      error: () => undefined,
    });
    this.workflowApi.listTemplates().subscribe({
      next: (templates) => this.publishedTemplateCodes.set(
        templates
          .filter((t) => t.channel === 'InApp' && t.locale === 'en' && t.publishedVersionNumber !== null)
          .map((t) => t.code)),
      // Without workflow:templates:manage the list is refused; inline messages still work.
      error: () => undefined,
    });
  }

  /** Loads an existing graph. Returns false when the graph is not a simple chain this builder can represent. */
  @Input()
  set stepsJson(json: string) {
    this.tryLoad(json);
  }

  tryLoad(json: string): boolean {
    try {
      const parsed = JSON.parse(json) as {
        start?: string;
        steps?: {
          key?: string; type?: string; taskTitle?: string; notificationTitle?: string;
          notificationBody?: string; assignee?: { resolver?: string; userId?: string; roleName?: string; contextKey?: string };
          recipient?: { resolver?: string; userId?: string; roleName?: string; contextKey?: string };
          policy?: string; quorumCount?: number; disallowSelfApproval?: boolean; slaHours?: number;
          delayMinutes?: number; next?: string; onReject?: string; outcome?: string;
          condition?: unknown; whenTrue?: string; whenFalse?: string; templateCode?: string;
        }[];
      };
      if (!parsed.start || !Array.isArray(parsed.steps)) return this.markLoadFailed();

      const byKey = new Map(parsed.steps.map((s) => [s.key, s]));
      const chain: BuilderStep[] = [];
      let currentKey: string | undefined = parsed.start;
      const visited = new Set<string>();

      while (currentKey) {
        if (visited.has(currentKey)) return this.markLoadFailed();
        visited.add(currentKey);
        const step = byKey.get(currentKey);
        if (!step) return this.markLoadFailed();

        if (step.type === 'Terminal') {
          if (step.outcome !== 'Completed' || byKey.size !== visited.size) return this.markLoadFailed();
          break;
        }
        if (step.condition || step.whenTrue || step.whenFalse || step.onReject)
          return this.markLoadFailed();
        if (step.templateCode && step.type !== 'Notification') return this.markLoadFailed();
        if (step.type !== 'Approval' && step.type !== 'HumanTask' && step.type !== 'Notification' && step.type !== 'Timer')
          return this.markLoadFailed();

        const spec = step.type === 'Notification' ? step.recipient : step.assignee;
        chain.push({
          type: step.type,
          title: (step.type === 'Notification' ? step.notificationTitle : step.taskTitle) ?? '',
          resolver: (spec?.resolver as BuilderResolver) ?? 'DirectManager',
          userId: spec?.userId ?? null,
          roleName: spec?.roleName ?? '',
          contextKey: spec?.contextKey ?? '',
          policy: (step.policy as BuilderStep['policy']) ?? 'Any',
          quorumCount: step.quorumCount ?? null,
          disallowSelfApproval: step.disallowSelfApproval ?? false,
          slaHours: step.slaHours ?? null,
          notificationBody: step.notificationBody ?? '',
          templateCode: step.templateCode ?? null,
          delayMinutes: step.delayMinutes ?? null,
        });
        currentKey = step.next;
      }

      this.steps.set(chain);
      return true;
    } catch {
      return this.markLoadFailed();
    }
  }

  private markLoadFailed(): boolean {
    this.steps.set([]);
    this.loadFailed.emit();
    return false;
  }

  protected add(type: BuilderStepType): void {
    this.steps.update((steps) => [
      ...steps,
      {
        type,
        title: type === 'Approval' ? 'Approve the request' : type === 'HumanTask' ? 'Review the request' : type === 'Notification' ? 'Request update' : '',
        resolver: 'DirectManager',
        userId: null,
        roleName: '',
        contextKey: type === 'Notification' ? '' : '',
        policy: 'Any',
        quorumCount: null,
        disallowSelfApproval: true,
        slaHours: null,
        notificationBody: '',
        templateCode: null,
        delayMinutes: 60,
      },
    ]);
    this.emit();
  }

  protected remove(index: number): void {
    this.steps.update((steps) => steps.filter((_, i) => i !== index));
    this.emit();
  }

  protected move(index: number, delta: number): void {
    this.steps.update((steps) => {
      const next = [...steps];
      const [step] = next.splice(index, 1);
      next.splice(index + delta, 0, step);
      return next;
    });
    this.emit();
  }

  protected patch(index: number, changes: Partial<BuilderStep>): void {
    this.steps.update((steps) => steps.map((s, i) => (i === index ? { ...s, ...changes } : s)));
    this.emit();
  }

  protected toNumber(value: unknown): number | null {
    const parsed = Number(value);
    return Number.isFinite(parsed) && parsed > 0 ? parsed : null;
  }

  /** Translation key for a step type's label; the builder calls a Timer step "Wait". */
  protected typeLabelKey(type: BuilderStepType): string {
    switch (type) {
      case 'Approval': return 'enums.stepType.Approval';
      case 'HumanTask': return 'enums.stepType.HumanTask';
      case 'Notification': return 'enums.stepType.Notification';
      case 'Timer': return 'definitions.builder.wait';
    }
  }

  private emit(): void {
    this.jsonChange.emit(this.buildJson());
  }

  buildJson(): string {
    const steps = this.steps();
    const graphSteps: Record<string, unknown>[] = steps.map((step, index) => {
      const key = `step${index + 1}`;
      const next = index + 1 < steps.length ? `step${index + 2}` : 'done';
      const spec: Record<string, unknown> = { resolver: step.resolver };
      if (step.resolver === 'SpecificUser') spec['userId'] = step.userId;
      if (step.resolver === 'Role') spec['roleName'] = step.roleName || null;
      if (step.resolver === 'ContextUser') spec['contextKey'] = step.contextKey || null;
      if (step.resolver === 'DirectManager' && step.contextKey) spec['contextKey'] = step.contextKey;

      switch (step.type) {
        case 'Approval':
          return {
            key, type: 'Approval', taskTitle: step.title, assignee: spec, next,
            policy: step.policy,
            ...(step.policy === 'Quorum' ? { quorumCount: step.quorumCount } : {}),
            ...(step.disallowSelfApproval ? { disallowSelfApproval: true } : {}),
            ...(step.slaHours ? { slaHours: step.slaHours } : {}),
          };
        case 'HumanTask':
          return {
            key, type: 'HumanTask', taskTitle: step.title, assignee: spec, next,
            ...(step.slaHours ? { slaHours: step.slaHours } : {}),
          };
        case 'Notification':
          // templateCode and inline text are mutually exclusive (WorkflowGraphValidator).
          return step.templateCode
            ? { key, type: 'Notification', recipient: spec, next, templateCode: step.templateCode }
            : {
              key, type: 'Notification', recipient: spec, next,
              notificationTitle: step.title, notificationBody: step.notificationBody || step.title,
            };
        case 'Timer':
          return { key, type: 'Timer', delayMinutes: step.delayMinutes ?? 60, next };
      }
    });

    return JSON.stringify(
      {
        start: steps.length > 0 ? 'step1' : 'done',
        steps: [...graphSteps, { key: 'done', type: 'Terminal', outcome: 'Completed' }],
      },
      null,
      2,
    );
  }
}
