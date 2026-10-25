import { ChangeDetectionStrategy, Component, ViewChild, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, InputComponent,
  PermissionService, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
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
    DataTableCellDirective, DataTableComponent, TagModule, SelectModule, TextareaModule, WorkflowNavComponent, StepsBuilderComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-workflow-nav />
      </div>

      <div class="definition-list">
        @if (creating()) {
          <section class="definition-list__create">
            <div class="definition-list__create-grid">
              <gl-input [label]="'definitions.list.codeLabel' | translate" [(ngModel)]="code" />
              <gl-input [label]="'definitions.list.name' | translate" [(ngModel)]="name" />
              <label class="definition-list__field" for="newModule">
                <span class="definition-list__field-label">{{ 'definitions.list.module' | translate }}</span>
                <p-select
                  inputId="newModule"
                  [options]="moduleOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [filter]="true"
                  [placeholder]="'definitions.list.chooseModule' | translate"
                  [ngModel]="sourceModule()"
                  (ngModelChange)="sourceModule.set($event); entityType.set(null)"
                  fluid
                />
              </label>
              <label class="definition-list__field" for="newEntityType">
                <span class="definition-list__field-label">{{ 'definitions.list.entityType' | translate }}</span>
                <p-select
                  inputId="newEntityType"
                  [options]="entityOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [filter]="true"
                  [disabled]="!sourceModule()"
                  [placeholder]="'definitions.list.chooseEntityType' | translate"
                  [ngModel]="entityType()"
                  (ngModelChange)="entityType.set($event)"
                  fluid
                />
              </label>
            </div>

            <div class="definition-list__steps-editor">
              <div class="definition-list__steps-header">
                <span class="definition-list__field-label">{{ 'definitions.list.steps' | translate }}</span>
                <gl-button variant="ghost" (click)="toggleAdvanced()">
                  {{ (advancedMode() ? 'definitions.backToBuilder' : 'definitions.advancedJson') | translate }}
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
                {{ 'definitions.list.createDraft' | translate }}
              </gl-button>
            </div>
          </section>

          @if (canManage) {
            <section class="definition-list__entity-admin">
              <h2 class="definition-list__section-title">{{ 'definitions.list.entityCatalogTitle' | translate }}</h2>
              <p class="definition-list__hint">
                {{ 'definitions.list.entityCatalogHint' | translate }}
              </p>
              <div class="definition-list__entity-row">
                <label class="definition-list__field" for="etModule">
                  <span class="definition-list__field-label">{{ 'definitions.list.module' | translate }}</span>
                  <p-select
                    inputId="etModule"
                    [options]="knownModuleOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [ngModel]="newEntityModule()"
                    (ngModelChange)="newEntityModule.set($event)"
                    [placeholder]="'definitions.list.module' | translate"
                    fluid
                  />
                </label>
                <gl-input [label]="'definitions.list.technicalCodeLabel' | translate" [(ngModel)]="newEntityCode" />
                <gl-input [label]="'definitions.list.displayName' | translate" [(ngModel)]="newEntityName" />
                <gl-button
                  variant="secondary"
                  [disabled]="!newEntityModule() || !newEntityCode || !newEntityName"
                  (click)="addEntityType()"
                >
                  {{ 'definitions.list.addEntityType' | translate }}
                </gl-button>
              </div>
            </section>
          }
        }

        <gl-data-table
          [items]="definitions()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'definitions.list.title' | translate"
          (rowClick)="openDefinition($event)"
        >
          @if (canManage) {
            <gl-button toolbar-actions variant="secondary" (click)="creating.set(!creating())">
              {{ (creating() ? 'definitions.list.close' : 'definitions.list.newDefinition') | translate }}
            </gl-button>
          }
          <ng-template glCell="published" let-definition>
            @if (definition.publishedVersionNumber !== null) {
              <p-tag severity="success" [value]="'definitions.versionLabel' | translate: { version: definition.publishedVersionNumber }" />
            } @else {
              <p-tag severity="secondary" [value]="'definitions.list.notPublished' | translate" />
            }
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
})
export class DefinitionListPage {
  private readonly workflowApi = inject(WorkflowApiService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly permissionService = inject(PermissionService);
  private readonly translate = inject(TranslateService);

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

  protected readonly moduleOptions = computed(() => {
    // Reading currentLang() makes the labels re-render on a language switch.
    this.translate.currentLang();
    return [...new Set(this.entityTypes().map((t) => t.sourceModule))]
      .sort()
      .map((module) => ({ label: this.moduleLabel(module), value: module }));
  });

  protected readonly knownModuleOptions = computed(() => {
    this.translate.currentLang();
    return this.knownModules.map((module) => ({ label: this.moduleLabel(module), value: module }));
  });

  protected readonly entityOptions = computed(() =>
    this.entityTypes()
      .filter((t) => t.sourceModule === this.sourceModule())
      .map((t) => ({ label: t.displayName, value: t.code })));

  // A plain field would freeze the header text in whatever language was active at construction --
  // reading currentLang() here re-derives it on every language switch, same as the other option lists.
  protected readonly columns = computed<DataTableColumn<WorkflowDefinitionSummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('definitions.list.code'), alwaysVisible: true },
      { key: 'name', header: this.translate.instant('definitions.list.name') },
      { key: 'module', header: this.translate.instant('definitions.list.module'), cell: (row) => this.moduleLabel(row.sourceModule) },
      { key: 'entity', header: this.translate.instant('definitions.list.entity'), cell: (row) => this.entityDisplayName(row) },
      { key: 'published', header: this.translate.instant('definitions.list.published'), exportable: false },
      {
        key: 'latest',
        header: this.translate.instant('definitions.list.latest'),
        cell: (row) =>
          `${this.translate.instant('definitions.versionLabel', { version: row.latestVersionNumber })} — ${this.versionStatusLabel(row.latestVersionStatus)}`,
      },
    ];
  });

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
        this.toastService.error(this.translate.instant('definitions.list.loadFailed'));
        this.loading.set(false);
      },
    });
  }

  private reloadEntityTypes(): void {
    this.workflowApi.listEntityTypes().subscribe({
      next: (entityTypes) => this.entityTypes.set(entityTypes),
      error: () => this.toastService.error(this.translate.instant('definitions.list.entityTypesLoadFailed')),
    });
  }

  protected toggleAdvanced(): void {
    if (this.advancedMode()) {
      // Returning to the builder only works when the edited JSON is still a simple chain.
      this.advancedMode.set(false);
      setTimeout(() => {
        if (this.stepsBuilder && !this.stepsBuilder.tryLoad(this.stepsJson())) {
          this.advancedMode.set(true);
          this.toastService.warning(this.translate.instant('definitions.advancedGraphWarning'));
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
          this.toastService.success(this.translate.instant('definitions.list.created'));
          this.router.navigate(['/definitions', created.id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('definitions.list.createFailed'));
          this.saving.set(false);
        },
      });
  }

  protected addEntityType(): void {
    this.workflowApi
      .createEntityType(this.newEntityModule()!, this.newEntityCode.trim(), this.newEntityName.trim())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('definitions.list.entityTypeAdded'));
          this.newEntityCode = '';
          this.newEntityName = '';
          this.reloadEntityTypes();
        },
        error: () => this.toastService.error(this.translate.instant('definitions.list.entityTypeAddFailed')),
      });
  }

  protected entityDisplayName(definition: WorkflowDefinitionSummary): string {
    return this.entityTypes()
      .find((t) => t.sourceModule === definition.sourceModule && t.code === definition.entityType)
      ?.displayName ?? definition.entityType;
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

  protected openDefinition(definition: WorkflowDefinitionSummary): void {
    this.router.navigate(['/definitions', definition.id]);
  }
}
