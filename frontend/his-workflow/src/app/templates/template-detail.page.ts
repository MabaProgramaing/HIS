import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, InputComponent,
  PermissionService, ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { WorkflowNavComponent } from '../shared/workflow-nav.component';
import { WorkflowApiService } from '../shared/workflow-api.service';
import { WorkflowTemplateDetail, WorkflowTemplateVersion } from '../shared/workflow.models';
import { parseVariables, placeholdersIn, templateStatusSeverity } from './template-options';

/**
 * One notification template: its versions and the draft editor. Saving edits the open draft, or opens
 * the next version when the latest one is published; publishing promotes the draft and deprecates the
 * version it replaces. Older versions can be loaded into the editor to roll back by republishing.
 */
@Component({
  selector: 'his-workflow-template-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, RouterLink,
    DataTableCellDirective, DataTableComponent, TagModule, TextareaModule, WorkflowNavComponent, TranslatePipe,
  ],
  // DatePipe is used from a `versionColumns()` cell callback now (not the template).
  providers: [DatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-workflow-nav />
      </div>

      <div class="template-detail">
        <a routerLink="/templates" class="template-detail__back">{{ 'templates.detail.back' | translate }}</a>
        @if (template(); as template) {
          <header class="template-detail__header">
            <h1 class="template-detail__code">{{ template.code }}</h1>
            <p-tag severity="info" [value]="'templates.channel.' + template.channel | translate" />
            <p-tag severity="secondary" [value]="'templates.locale.' + template.locale | translate" />
          </header>
          @if (template.description) {
            <p class="template-detail__description">{{ template.description }}</p>
          }

          @if (canManage) {
            <section class="template-detail__editor">
              <h2 class="template-detail__section-title">
                {{ (latest()?.status === 'Draft' ? 'templates.detail.editDraft' : 'templates.detail.newVersion') | translate:
                  { version: nextVersionNumber() } }}
              </h2>
              <gl-input [label]="'templates.fields.subject' | translate" [ngModel]="subject()" (ngModelChange)="subject.set($event)" />
              <label class="template-detail__field" for="templateBody">
                <span class="template-detail__field-label">{{ 'templates.fields.body' | translate }}</span>
                <textarea pTextarea id="templateBody" rows="7" class="template-detail__body"
                  [ngModel]="bodyText()" (ngModelChange)="bodyText.set($event)"></textarea>
              </label>
              <gl-input [label]="'templates.fields.variables' | translate" [ngModel]="variables()" (ngModelChange)="variables.set($event)" />
              <p class="template-detail__hint">{{ 'templates.fields.variablesHint' | translate }} <code>{{ placeholderExample }}</code></p>
              @if (undeclared().length > 0) {
                <p class="template-detail__warning" role="alert">
                  {{ 'templates.detail.undeclared' | translate: { names: undeclared().join(', ') } }}
                </p>
              }
              <div class="template-detail__actions">
                <gl-button variant="secondary" [loading]="working()" [disabled]="!dirty() || !subject().trim() || !bodyText().trim()"
                  (click)="saveDraft()">
                  {{ 'templates.detail.saveDraft' | translate }}
                </gl-button>
                <gl-button [loading]="working()" [disabled]="dirty() || latest()?.status !== 'Draft'" (click)="publish()">
                  {{ 'templates.detail.publish' | translate }}
                </gl-button>
              </div>
              @if (dirty() && latest()?.status === 'Draft') {
                <p class="template-detail__hint">{{ 'templates.detail.saveBeforePublish' | translate }}</p>
              }
            </section>
          }

          <section class="template-detail__versions">
            <gl-data-table
              [items]="template.versions"
              [columns]="versionColumns()"
              [lazy]="false"
              [rowKey]="'id'"
              [title]="'templates.detail.versions' | translate"
              [rowActions]="canManage ? versionRowActions() : []"
            >
              <ng-template glCell="status" let-version>
                <p-tag [severity]="statusSeverity(version.status)" [value]="'templates.status.' + version.status | translate" />
              </ng-template>
            </gl-data-table>
          </section>
        } @else if (loading()) {
          <p class="template-detail__hint">{{ 'common.loading' | translate }}</p>
        } @else {
          <p class="template-detail__hint">{{ 'templates.detail.loadFailed' | translate }}</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class TemplateDetailPage {
  private readonly workflowApi = inject(WorkflowApiService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly translate = inject(TranslateService);
  private readonly datePipe = inject(DatePipe);
  private readonly templateId = inject(ActivatedRoute).snapshot.paramMap.get('id') ?? '';

  protected readonly template = signal<WorkflowTemplateDetail | null>(null);
  protected readonly loading = signal(true);
  protected readonly working = signal(false);

  protected readonly subject = signal('');
  protected readonly bodyText = signal('');
  protected readonly variables = signal('');

  protected readonly statusSeverity = templateStatusSeverity;
  // Outside the catalogue: ngx-translate would treat the braces as its own interpolation.
  protected readonly placeholderExample = '{{employeeName}}';

  protected readonly latest = computed<WorkflowTemplateVersion | null>(() =>
    [...(this.template()?.versions ?? [])].sort((a, b) => b.versionNumber - a.versionNumber)[0] ?? null);

  protected readonly nextVersionNumber = computed(() => {
    const latest = this.latest();
    if (!latest) return 1;
    return latest.status === 'Draft' ? latest.versionNumber : latest.versionNumber + 1;
  });

  protected readonly versionColumns = computed<DataTableColumn<WorkflowTemplateVersion>[]>(() => {
    this.translate.currentLang();
    return [
      {
        key: 'version',
        header: this.translate.instant('templates.detail.version'),
        alwaysVisible: true,
        cell: (row) => this.translate.instant('templates.versionLabel', { version: row.versionNumber }),
      },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'subject', header: this.translate.instant('templates.fields.subject'), cell: (row) => row.subject },
      {
        key: 'publishedAt',
        header: this.translate.instant('templates.detail.publishedAt'),
        cell: (row) => (row.publishedAt ? (this.datePipe.transform(row.publishedAt, 'MMM d, y HH:mm') ?? '') : this.translate.instant('common.none')),
      },
      {
        key: 'createdAt',
        header: this.translate.instant('templates.detail.createdAt'),
        cell: (row) => this.datePipe.transform(row.createdAt, 'MMM d, y HH:mm') ?? '',
      },
    ];
  });

  protected readonly versionRowActions = computed<DataTableRowAction<WorkflowTemplateVersion>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-pencil',
        label: this.translate.instant('templates.detail.loadIntoEditor'),
        visible: (row) => row.id !== this.latest()?.id,
        onClick: (row) => this.loadIntoEditor(row),
      },
    ];
  });

  /** The editor differs from the latest saved version. */
  protected readonly dirty = computed(() => {
    const latest = this.latest();
    return !latest
      || latest.subject !== this.subject()
      || latest.body !== this.bodyText()
      || latest.allowedVariablesCsv !== this.variables().trim();
  });

  /** Placeholders the engine would leave literal, because only declared variables substitute. */
  protected readonly undeclared = computed(() => {
    const declared = new Set(parseVariables(this.variables()));
    return placeholdersIn(this.subject(), this.bodyText()).filter((name) => !declared.has(name));
  });

  protected get canManage(): boolean {
    return this.permissionService.hasPermission('workflow:templates:manage');
  }

  constructor() {
    this.reload();
  }

  private reload(): void {
    this.workflowApi.getTemplate(this.templateId).subscribe({
      next: (template) => {
        this.template.set(template);
        this.loading.set(false);
        const latest = this.latest();
        if (latest) this.loadIntoEditor(latest);
      },
      error: () => {
        this.toastService.error(this.translate.instant('templates.detail.loadFailed'));
        this.loading.set(false);
      },
    });
  }

  protected loadIntoEditor(version: WorkflowTemplateVersion): void {
    this.subject.set(version.subject);
    this.bodyText.set(version.body);
    this.variables.set(version.allowedVariablesCsv);
  }

  protected saveDraft(): void {
    this.working.set(true);
    this.workflowApi
      .updateTemplateDraft(this.templateId, this.subject().trim(), this.bodyText().trim(), this.variables().trim())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('templates.detail.draftSaved'));
          this.working.set(false);
          this.reload();
        },
        error: (error: { message?: string }) => {
          this.toastService.error(error?.message || this.translate.instant('templates.detail.saveFailed'));
          this.working.set(false);
        },
      });
  }

  protected publish(): void {
    this.working.set(true);
    this.workflowApi.publishTemplate(this.templateId).subscribe({
      next: (version) => {
        this.toastService.success(this.translate.instant('templates.detail.published', { version }));
        this.working.set(false);
        this.reload();
      },
      error: (error: { message?: string }) => {
        this.toastService.error(error?.message || this.translate.instant('templates.detail.publishFailed'));
        this.working.set(false);
      },
    });
  }
}
