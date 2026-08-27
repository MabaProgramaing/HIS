import { ChangeDetectionStrategy, Component, ViewChild, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, InputComponent, PermissionService, ToastService,
} from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { SelectModule } from 'primeng/select';
import { TextareaModule } from 'primeng/textarea';
import { WorkflowNavComponent } from '../shared/workflow-nav.component';
import { WorkflowApiService } from '../shared/workflow-api.service';
import { WorkflowDefinitionSummary } from '../shared/workflow.models';
import { StepsBuilderComponent } from './steps-builder.component';
import { STARTER_STEPS_JSON } from './starter-steps';

interface EntityTypeOption {
  id: string;
  sourceModule: string;
  code: string;
  displayName: string;
}

/**
 * Workflow definitions admin. Module and entity type come from the curated entity-type catalog
 * (autocomplete, never free text), and steps are authored in the visual builder — the JSON editor
 * is an explicit advanced mode.
 */
@Component({
  selector: 'his-workflow-definition-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule,
    TableModule, TagModule, SelectModule, TextareaModule, WorkflowNavComponent, StepsBuilderComponent,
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
              <label class="definition-list__field" for="newModule">
                <span class="definition-list__field-label">Module</span>
                <p-select
                  inputId="newModule"
                  [options]="moduleOptions()"
                  [filter]="true"
                  placeholder="Choose a module"
                  [ngModel]="sourceModule()"
                  (ngModelChange)="sourceModule.set($event); entityType.set(null)"
                  fluid
                />
              </label>
              <label class="definition-list__field" for="newEntityType">
                <span class="definition-list__field-label">Entity type</span>
                <p-select
                  inputId="newEntityType"
                  [options]="entityOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [filter]="true"
                  [disabled]="!sourceModule()"
                  placeholder="Choose what this workflow approves"
                  [ngModel]="entityType()"
                  (ngModelChange)="entityType.set($event)"
                  fluid
                />
              </label>
            </div>

            <div class="definition-list__steps-editor">
              <div class="definition-list__steps-header">
                <span class="definition-list__field-label">Steps</span>
                <gl-button variant="ghost" (click)="toggleAdvanced()">
                  {{ advancedMode() ? 'Back to the simple builder' : 'Advanced (JSON)' }}
                </gl-button>
              </div>
              @if (advancedMode()) {
                <textarea
                  pTextarea
                  id="newStepsJson"
                  rows="14"
                  class="definition-list__steps-input"
                  [ngModel]="stepsJson()"
                  (ngModelChange)="stepsJson.set($event)"
                ></textarea>
              } @else {
                <his-workflow-steps-builder
                  [stepsJson]="builderSeed"
                  (jsonChange)="stepsJson.set($event)"
                  (loadFailed)="advancedMode.set(true)"
                />
              }
            </div>

            <div class="definition-list__create-actions">
              <gl-button [loading]="saving()" [disabled]="!code || !name || !sourceModule() || !entityType()" (click)="create()">
                Create draft
              </gl-button>
            </div>
          </section>

          @if (canManage) {
            <section class="definition-list__entity-admin">
              <h2 class="definition-list__section-title">Entity type catalog</h2>
              <p class="definition-list__hint">
                The list the "Entity type" picker offers. Add one when a module gains a new request
                type that needs approvals.
              </p>
              <div class="definition-list__entity-row">
                <label class="definition-list__field" for="etModule">
                  <span class="definition-list__field-label">Module</span>
                  <p-select
                    inputId="etModule"
                    [options]="knownModules"
                    [ngModel]="newEntityModule()"
                    (ngModelChange)="newEntityModule.set($event)"
                    placeholder="Module"
                    fluid
                  />
                </label>
                <gl-input label="Technical code (e.g. ExpenseClaim)" [(ngModel)]="newEntityCode" />
                <gl-input label="Display name" [(ngModel)]="newEntityName" />
                <gl-button
                  variant="secondary"
                  [disabled]="!newEntityModule() || !newEntityCode || !newEntityName"
                  (click)="addEntityType()"
                >
                  Add entity type
                </gl-button>
              </div>
            </section>
          }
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
              <td>{{ entityDisplayName(definition) }}</td>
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

  @ViewChild(StepsBuilderComponent) private stepsBuilder?: StepsBuilderComponent;

  protected readonly definitions = signal<WorkflowDefinitionSummary[]>([]);
  protected readonly entityTypes = signal<EntityTypeOption[]>([]);
  protected readonly loading = signal(true);
  protected readonly creating = signal(false);
  protected readonly saving = signal(false);
  protected readonly advancedMode = signal(false);

  protected code = '';
  protected name = '';
  protected readonly sourceModule = signal<string | null>(null);
  protected readonly entityType = signal<string | null>(null);
  protected readonly stepsJson = signal(STARTER_STEPS_JSON);
  protected readonly builderSeed = STARTER_STEPS_JSON;

  protected readonly knownModules = ['hr', 'inventory', 'emr', 'billing', 'pharmacy', 'lab'];
  protected readonly newEntityModule = signal<string | null>(null);
  protected newEntityCode = '';
  protected newEntityName = '';

  protected readonly moduleOptions = computed(() =>
    [...new Set(this.entityTypes().map((t) => t.sourceModule))].sort());

  protected readonly entityOptions = computed(() =>
    this.entityTypes()
      .filter((t) => t.sourceModule === this.sourceModule())
      .map((t) => ({ label: t.displayName, value: t.code })));

  protected get canManage(): boolean {
    return this.permissionService.hasPermission('workflow:definitions:manage');
  }

  constructor() {
    this.reload();
    this.reloadEntityTypes();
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

  private reloadEntityTypes(): void {
    this.workflowApi.listEntityTypes().subscribe({
      next: (entityTypes) => this.entityTypes.set(entityTypes),
      error: () => this.toastService.error('Failed to load the entity type catalog.'),
    });
  }

  protected toggleAdvanced(): void {
    if (this.advancedMode()) {
      // Returning to the builder only works when the edited JSON is still a simple chain.
      this.advancedMode.set(false);
      setTimeout(() => {
        if (this.stepsBuilder && !this.stepsBuilder.tryLoad(this.stepsJson())) {
          this.advancedMode.set(true);
          this.toastService.warning('That graph uses advanced features — keep editing it as JSON.');
        }
      });
    } else {
      this.advancedMode.set(true);
    }
  }

  protected create(): void {
    this.saving.set(true);
    this.workflowApi
      .createDefinition({
        code: this.code.trim(),
        name: this.name.trim(),
        sourceModule: this.sourceModule()!,
        entityType: this.entityType()!,
        description: null,
        stepsJson: this.stepsJson(),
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

  protected addEntityType(): void {
    this.workflowApi
      .createEntityType(this.newEntityModule()!, this.newEntityCode.trim(), this.newEntityName.trim())
      .subscribe({
        next: () => {
          this.toastService.success('Entity type added.');
          this.newEntityCode = '';
          this.newEntityName = '';
          this.reloadEntityTypes();
        },
        error: () => this.toastService.error('Failed to add the entity type — it may already exist.'),
      });
  }

  protected entityDisplayName(definition: WorkflowDefinitionSummary): string {
    return this.entityTypes()
      .find((t) => t.sourceModule === definition.sourceModule && t.code === definition.entityType)
      ?.displayName ?? definition.entityType;
  }

  protected openDefinition(definition: WorkflowDefinitionSummary): void {
    this.router.navigate(['/definitions', definition.id]);
  }
}
