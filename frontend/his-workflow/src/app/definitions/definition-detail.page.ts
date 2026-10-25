import { ChangeDetectionStrategy, Component, ViewChild, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, PermissionService,
  ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { WorkflowNavComponent } from '../shared/workflow-nav.component';
import { WorkflowApiService } from '../shared/workflow-api.service';
import { WorkflowDefinitionDetail, WorkflowDefinitionVersion } from '../shared/workflow.models';
import { StepsBuilderComponent } from './steps-builder.component';

/**
 * One definition: version history, the draft steps editor, validation feedback and publishing.
 * Published versions are immutable — editing after publish creates a new draft (SWF-VER-001).
 */
@Component({
  selector: 'his-workflow-definition-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, FormsModule,
    DataTableCellDirective, DataTableComponent, TagModule, TextareaModule, WorkflowNavComponent, StepsBuilderComponent, TranslatePipe,
  ],
  // DatePipe is used from a `versionColumns()` cell callback now (not the template).
  providers: [DatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-workflow-nav />
      </div>

      <div class="definition-detail">
        @if (definition(); as definition) {
          <header class="definition-detail__header">
            <h1>{{ definition.name }}</h1>
            <span class="definition-detail__code">{{ definition.code }}</span>
          </header>

          <p class="definition-detail__meta">
            {{ moduleLabel(definition.sourceModule) }} / {{ definition.entityType }}
            @if (definition.description) { — {{ definition.description }} }
          </p>

          @if (canManage) {
            <section class="definition-detail__editor">
              <div class="definition-detail__editor-header">
                <h2 class="definition-detail__section-title">{{ 'definitions.detail.draftSteps' | translate }}</h2>
                <gl-button variant="ghost" (click)="toggleAdvanced()">
                  {{ (advancedMode() ? 'definitions.backToBuilder' : 'definitions.advancedJson') | translate }}
                </gl-button>
              </div>
              @if (advancedMode()) {
                <textarea
                  pTextarea
                  rows="18"
                  class="definition-detail__steps-input"
                  [ngModel]="draftSteps()"
                  (ngModelChange)="draftSteps.set($event)"
                ></textarea>
              } @else {
                <his-workflow-steps-builder
                  [stepsJson]="builderSeed()"
                  (jsonChange)="draftSteps.set($event)"
                  (loadFailed)="advancedMode.set(true)"
                />
              }
              <div class="definition-detail__editor-actions">
                <gl-button variant="secondary" [loading]="working()" (click)="saveDraft()">{{ 'definitions.detail.saveDraft' | translate }}</gl-button>
                <gl-button variant="ghost" [loading]="working()" (click)="validate()">{{ 'definitions.detail.validate' | translate }}</gl-button>
                @if (canPublish) {
                  <gl-button [loading]="working()" (click)="publish()">{{ 'definitions.detail.publish' | translate }}</gl-button>
                }
              </div>
              @if (validationErrors(); as errors) {
                @if (errors.length === 0) {
                  <p class="definition-detail__valid">{{ 'definitions.detail.valid' | translate }}</p>
                } @else {
                  <ul class="definition-detail__errors">
                    @for (error of errors; track $index) {
                      <li>{{ error }}</li>
                    }
                  </ul>
                }
              }
            </section>
          }

          <section class="definition-detail__versions">
            <gl-data-table
              [items]="definition.versions"
              [columns]="versionColumns()"
              [lazy]="false"
              [rowKey]="'id'"
              [title]="'definitions.detail.versions' | translate"
            >
              <ng-template glCell="status" let-version>
                <p-tag
                  [severity]="version.status === 'Published' ? 'success'
                    : version.status === 'Draft' ? 'info'
                    : version.status === 'Invalid' ? 'danger' : 'secondary'"
                  [value]="versionStatusLabel(version.status)"
                />
              </ng-template>
            </gl-data-table>
          </section>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class DefinitionDetailPage {
  private readonly workflowApi = inject(WorkflowApiService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly permissionService = inject(PermissionService);
  private readonly translate = inject(TranslateService);
  private readonly datePipe = inject(DatePipe);

  @ViewChild(StepsBuilderComponent) private stepsBuilder?: StepsBuilderComponent;

  protected readonly definition = signal<WorkflowDefinitionDetail | null>(null);
  protected readonly draftSteps = signal('');
  protected readonly builderSeed = signal('');
  protected readonly advancedMode = signal(false);
  protected readonly validationErrors = signal<string[] | null>(null);
  protected readonly working = signal(false);

  protected readonly versionColumns = computed<DataTableColumn<WorkflowDefinitionVersion>[]>(() => {
    this.translate.currentLang();
    return [
      {
        key: 'version',
        header: this.translate.instant('definitions.detail.version'),
        alwaysVisible: true,
        cell: (row) => this.translate.instant('definitions.versionLabel', { version: row.versionNumber }),
      },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'changeReason', header: this.translate.instant('definitions.detail.changeReason'), cell: (row) => row.changeReason ?? this.translate.instant('common.none') },
      {
        key: 'publishedAt',
        header: this.translate.instant('definitions.detail.publishedAt'),
        cell: (row) => (row.publishedAt ? (this.datePipe.transform(row.publishedAt, 'MMM d, y HH:mm') ?? '') : this.translate.instant('common.none')),
      },
      {
        key: 'createdAt',
        header: this.translate.instant('definitions.detail.createdAt'),
        cell: (row) => this.datePipe.transform(row.createdAt, 'MMM d, y HH:mm') ?? '',
      },
    ];
  });

  protected toggleAdvanced(): void {
    if (this.advancedMode()) {
      this.builderSeed.set(this.draftSteps());
      this.advancedMode.set(false);
      setTimeout(() => {
        if (this.stepsBuilder && !this.stepsBuilder.tryLoad(this.draftSteps())) {
          this.advancedMode.set(true);
          this.toastService.warning(this.translate.instant('definitions.advancedGraphWarning'));
        }
      });
    } else {
      this.advancedMode.set(true);
    }
  }

  private readonly definitionId: string = this.route.snapshot.paramMap.get('id')!;

  protected get canManage(): boolean {
    return this.permissionService.hasPermission('workflow:definitions:manage');
  }

  protected get canPublish(): boolean {
    return this.permissionService.hasPermission('workflow:definitions:publish');
  }

  constructor() {
    this.load();
  }

  /** Translated module name; falls back to the raw code for a module without a catalog entry. */
  protected moduleLabel(module: string): string {
    const key = `enums.module.${module}`;
    const label = this.translate.instant(key);
    return label === key ? module : label;
  }

  /** Translated version status; falls back to the raw value for an unknown status. */
  protected versionStatusLabel(status: string): string {
    const key = `definitions.enums.versionStatus.${status}`;
    const label = this.translate.instant(key);
    return label === key ? status : label;
  }

  private load(): void {
    this.workflowApi.getDefinition(this.definitionId).subscribe({
      next: (definition) => {
        this.definition.set(definition);
        const editable =
          definition.versions.find((v) => v.status === 'Draft' || v.status === 'Invalid')
          ?? definition.versions[0];
        this.draftSteps.set(editable?.stepsJson ?? '');
        this.builderSeed.set(editable?.stepsJson ?? '');
      },
      error: () => this.toastService.error(this.translate.instant('definitions.detail.loadFailed')),
    });
  }

  protected saveDraft(): void {
    this.working.set(true);
    this.workflowApi.updateDraft(this.definitionId, this.draftSteps(), null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('definitions.detail.draftSaved'));
        this.working.set(false);
        this.validationErrors.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('definitions.detail.saveFailed'));
        this.working.set(false);
      },
    });
  }

  protected validate(): void {
    this.working.set(true);
    this.workflowApi.validateDraft(this.definitionId).subscribe({
      next: (errors) => {
        this.validationErrors.set(errors);
        this.working.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('definitions.detail.validateFailed'));
        this.working.set(false);
      },
    });
  }

  protected publish(): void {
    this.working.set(true);
    this.workflowApi.publishDefinition(this.definitionId).subscribe({
      next: (versionNumber) => {
        this.toastService.success(this.translate.instant('definitions.detail.published', { version: versionNumber }));
        this.working.set(false);
        this.validationErrors.set(null);
        this.load();
      },
      error: (error) => {
        const detail: string | undefined = error?.error?.detail;
        this.validationErrors.set(detail ? [detail] : null);
        this.toastService.error(this.translate.instant('definitions.detail.publishFailed'));
        this.working.set(false);
      },
    });
  }
}
