import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, InputComponent, PermissionService, ToastService,
} from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { WorkflowNavComponent } from '../shared/workflow-nav.component';
import { WorkflowApiService } from '../shared/workflow-api.service';
import { WorkflowDefinitionSummary } from '../shared/workflow.models';
import { STARTER_STEPS_JSON } from './starter-steps';

/** Workflow definitions admin: list with version state, plus a create form for a new draft definition. */
@Component({
  selector: 'his-workflow-definition-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule,
    TableModule, TagModule, TextareaModule, WorkflowNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-workflow-nav />
      </div>

      <div class="definition-list">
        <header class="definition-list__header">
          <h1>Workflow Definitions</h1>
          @if (canManage) {
            <gl-button variant="secondary" (click)="creating.set(!creating())">
              {{ creating() ? 'Close' : 'New definition' }}
            </gl-button>
          }
        </header>

        @if (creating()) {
          <section class="definition-list__create">
            <div class="definition-list__create-grid">
              <gl-input label="Code (e.g. hr-leave-approval)" [(ngModel)]="code" />
              <gl-input label="Name" [(ngModel)]="name" />
              <gl-input label="Source module (e.g. hr)" [(ngModel)]="sourceModule" />
              <gl-input label="Entity type (e.g. LeaveRequest)" [(ngModel)]="entityType" />
            </div>
            <label class="definition-list__steps-label" for="newStepsJson">
              <span>Steps JSON</span>
              <textarea
                pTextarea
                id="newStepsJson"
                rows="14"
                class="definition-list__steps-input"
                [(ngModel)]="stepsJson"
              ></textarea>
            </label>
            <div class="definition-list__create-actions">
              <gl-button [loading]="saving()" [disabled]="!code || !name || !sourceModule || !entityType" (click)="create()">
                Create draft
              </gl-button>
            </div>
          </section>
        }

        <p-table [value]="definitions()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>Code</th>
              <th>Name</th>
              <th>Module</th>
              <th>Entity</th>
              <th>Published</th>
              <th>Latest</th>
            </tr>
          </ng-template>
          <ng-template #body let-definition>
            <tr (click)="openDefinition(definition)" class="definition-list__row">
              <td class="definition-list__code">{{ definition.code }}</td>
              <td>{{ definition.name }}</td>
              <td>{{ definition.sourceModule }}</td>
              <td>{{ definition.entityType }}</td>
              <td>
                @if (definition.publishedVersionNumber !== null) {
                  <p-tag severity="success" [value]="'v' + definition.publishedVersionNumber" />
                } @else {
                  <p-tag severity="secondary" value="none" />
                }
              </td>
              <td>v{{ definition.latestVersionNumber }} — {{ definition.latestVersionStatus }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="6" class="definition-list__empty">No workflow definitions yet.</td></tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
})
export class DefinitionListPage {
  private readonly workflowApi = inject(WorkflowApiService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly permissionService = inject(PermissionService);

  protected readonly definitions = signal<WorkflowDefinitionSummary[]>([]);
  protected readonly loading = signal(true);
  protected readonly creating = signal(false);
  protected readonly saving = signal(false);

  protected code = '';
  protected name = '';
  protected sourceModule = '';
  protected entityType = '';
  protected stepsJson = STARTER_STEPS_JSON;

  protected get canManage(): boolean {
    return this.permissionService.hasPermission('workflow:definitions:manage');
  }

  constructor() {
    this.reload();
  }

  private reload(): void {
    this.workflowApi.listDefinitions(false).subscribe({
      next: (definitions) => {
        this.definitions.set(definitions);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load workflow definitions.');
        this.loading.set(false);
      },
    });
  }

  protected create(): void {
    this.saving.set(true);
    this.workflowApi
      .createDefinition({
        code: this.code.trim(),
        name: this.name.trim(),
        sourceModule: this.sourceModule.trim(),
        entityType: this.entityType.trim(),
        description: null,
        stepsJson: this.stepsJson,
      })
      .subscribe({
        next: (created) => {
          this.toastService.success('Draft definition created.');
          this.router.navigate(['/definitions', created.id]);
        },
        error: () => {
          this.toastService.error('Failed to create the definition — check the code is unique.');
          this.saving.set(false);
        },
      });
  }

  protected openDefinition(definition: WorkflowDefinitionSummary): void {
    this.router.navigate(['/definitions', definition.id]);
  }
}
