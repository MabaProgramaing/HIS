import { ChangeDetectionStrategy, Component, ViewChild, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, PermissionService, ToastService,
} from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { WorkflowNavComponent } from '../shared/workflow-nav.component';
import { WorkflowApiService } from '../shared/workflow-api.service';
import { WorkflowDefinitionDetail } from '../shared/workflow.models';
import { StepsBuilderComponent } from './steps-builder.component';

/**
 * One definition: version history, the draft steps editor, validation feedback and publishing.
 * Published versions are immutable — editing after publish creates a new draft (SWF-VER-001).
 */
@Component({
  selector: 'his-workflow-definition-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, DatePipe, FormsModule,
    TableModule, TagModule, TextareaModule, WorkflowNavComponent, StepsBuilderComponent,
  ],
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
            {{ definition.sourceModule }} / {{ definition.entityType }}
            @if (definition.description) { — {{ definition.description }} }
          </p>

          @if (canManage) {
            <section class="definition-detail__editor">
              <div class="definition-detail__editor-header">
                <h2 class="definition-detail__section-title">Draft steps</h2>
                <gl-button variant="ghost" (click)="toggleAdvanced()">
                  {{ advancedMode() ? 'Back to the simple builder' : 'Advanced (JSON)' }}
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
                <gl-button variant="secondary" [loading]="working()" (click)="saveDraft()">Save draft</gl-button>
                <gl-button variant="ghost" [loading]="working()" (click)="validate()">Validate</gl-button>
                @if (canPublish) {
                  <gl-button [loading]="working()" (click)="publish()">Publish</gl-button>
                }
              </div>
              @if (validationErrors(); as errors) {
                @if (errors.length === 0) {
                  <p class="definition-detail__valid">The draft graph is valid and publishable.</p>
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
            <h2 class="definition-detail__section-title">Versions</h2>
            <p-table [value]="definition.versions">
              <ng-template #header>
                <tr><th>Version</th><th>Status</th><th>Change reason</th><th>Published</th><th>Created</th></tr>
              </ng-template>
              <ng-template #body let-version>
                <tr>
                  <td>v{{ version.versionNumber }}</td>
                  <td>
                    <p-tag
                      [severity]="version.status === 'Published' ? 'success'
                        : version.status === 'Draft' ? 'info'
                        : version.status === 'Invalid' ? 'danger' : 'secondary'"
                      [value]="version.status"
                    />
                  </td>
                  <td>{{ version.changeReason ?? '—' }}</td>
                  <td>{{ version.publishedAt ? (version.publishedAt | date: 'MMM d, y HH:mm') : '—' }}</td>
                  <td>{{ version.createdAt | date: 'MMM d, y HH:mm' }}</td>
                </tr>
              </ng-template>
            </p-table>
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

  @ViewChild(StepsBuilderComponent) private stepsBuilder?: StepsBuilderComponent;

  protected readonly definition = signal<WorkflowDefinitionDetail | null>(null);
  protected readonly draftSteps = signal('');
  protected readonly builderSeed = signal('');
  protected readonly advancedMode = signal(false);
  protected readonly validationErrors = signal<string[] | null>(null);
  protected readonly working = signal(false);

  protected toggleAdvanced(): void {
    if (this.advancedMode()) {
      this.builderSeed.set(this.draftSteps());
      this.advancedMode.set(false);
      setTimeout(() => {
        if (this.stepsBuilder && !this.stepsBuilder.tryLoad(this.draftSteps())) {
          this.advancedMode.set(true);
          this.toastService.warning('That graph uses advanced features — keep editing it as JSON.');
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
      error: () => this.toastService.error('Failed to load the definition.'),
    });
  }

  protected saveDraft(): void {
    this.working.set(true);
    this.workflowApi.updateDraft(this.definitionId, this.draftSteps(), null).subscribe({
      next: () => {
        this.toastService.success('Draft saved.');
        this.working.set(false);
        this.validationErrors.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to save the draft.');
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
        this.toastService.error('Validation failed — save the draft first.');
        this.working.set(false);
      },
    });
  }

  protected publish(): void {
    this.working.set(true);
    this.workflowApi.publishDefinition(this.definitionId).subscribe({
      next: (versionNumber) => {
        this.toastService.success(`Version ${versionNumber} published.`);
        this.working.set(false);
        this.validationErrors.set(null);
        this.load();
      },
      error: (error) => {
        const detail: string | undefined = error?.error?.detail;
        this.validationErrors.set(detail ? [detail] : null);
        this.toastService.error('Publishing failed — fix the validation errors.');
        this.working.set(false);
      },
    });
  }
}
