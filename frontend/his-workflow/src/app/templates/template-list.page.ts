import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import {
  AppShellLayoutComponent, ButtonComponent, InputComponent, PermissionService, ToastService,
} from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { SelectModule } from 'primeng/select';
import { TextareaModule } from 'primeng/textarea';
import { WorkflowNavComponent } from '../shared/workflow-nav.component';
import { WorkflowApiService } from '../shared/workflow-api.service';
import { WorkflowTemplateChannel, WorkflowTemplateSummary } from '../shared/workflow.models';
import { TEMPLATE_CHANNELS, TEMPLATE_LOCALES, templateStatusSeverity } from './template-options';

/**
 * Notification templates admin. A notification step that names a `templateCode` renders the published
 * in-app version for the recipient's locale (falling back to English), so a code is created once per
 * locale. Channel and locale are fixed lists; the code is the identifier steps refer to.
 */
@Component({
  selector: 'his-workflow-template-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule,
    TableModule, TagModule, SelectModule, TextareaModule, WorkflowNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-workflow-nav />
      </div>

      <div class="template-list">
        <header class="template-list__header">
          <h1>{{ 'templates.list.title' | translate }}</h1>
          @if (canManage) {
            <gl-button variant="secondary" (click)="creating.set(!creating())">
              {{ (creating() ? 'templates.list.close' : 'templates.list.newTemplate') | translate }}
            </gl-button>
          }
        </header>
        <p class="template-list__hint">{{ 'templates.list.hint' | translate }}</p>

        @if (creating()) {
          <section class="template-list__create">
            <div class="template-list__create-grid">
              <gl-input [label]="'templates.fields.code' | translate" [(ngModel)]="code" />
              <label class="template-list__field" for="newChannel">
                <span class="template-list__field-label">{{ 'templates.fields.channel' | translate }}</span>
                <p-select inputId="newChannel" [options]="channelOptions()" optionLabel="label" optionValue="value"
                  [ngModel]="channel()" (ngModelChange)="channel.set($event)" fluid />
              </label>
              <label class="template-list__field" for="newLocale">
                <span class="template-list__field-label">{{ 'templates.fields.locale' | translate }}</span>
                <p-select inputId="newLocale" [options]="localeOptions()" optionLabel="label" optionValue="value"
                  [ngModel]="locale()" (ngModelChange)="locale.set($event)" fluid />
              </label>
              <gl-input [label]="'templates.fields.description' | translate" [(ngModel)]="description" />
            </div>
            <gl-input [label]="'templates.fields.subject' | translate" [(ngModel)]="subject" />
            <label class="template-list__field" for="newBody">
              <span class="template-list__field-label">{{ 'templates.fields.body' | translate }}</span>
              <textarea pTextarea id="newBody" rows="5" class="template-list__body" [(ngModel)]="bodyText"></textarea>
            </label>
            <gl-input [label]="'templates.fields.variables' | translate" [(ngModel)]="variables" />
            <p class="template-list__hint">{{ 'templates.fields.variablesHint' | translate }} <code>{{ placeholderExample }}</code></p>
            <div class="template-list__create-actions">
              <gl-button [loading]="saving()" [disabled]="!code.trim() || !subject.trim() || !bodyText.trim()" (click)="create()">
                {{ 'templates.list.createDraft' | translate }}
              </gl-button>
            </div>
          </section>
        }

        <p-table [value]="templates()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'templates.fields.code' | translate }}</th>
              <th>{{ 'templates.fields.channel' | translate }}</th>
              <th>{{ 'templates.fields.locale' | translate }}</th>
              <th>{{ 'templates.fields.description' | translate }}</th>
              <th>{{ 'templates.list.published' | translate }}</th>
              <th>{{ 'templates.list.latest' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-template>
            <tr (click)="open(template)" class="template-list__row">
              <td class="template-list__code">{{ template.code }}</td>
              <td>{{ 'templates.channel.' + template.channel | translate }}</td>
              <td>{{ 'templates.locale.' + template.locale | translate }}</td>
              <td>{{ template.description ?? ('common.none' | translate) }}</td>
              <td>
                @if (template.publishedVersionNumber !== null) {
                  <p-tag severity="success" [value]="'templates.versionLabel' | translate: { version: template.publishedVersionNumber }" />
                } @else {
                  <p-tag severity="secondary" [value]="'templates.list.notPublished' | translate" />
                }
              </td>
              <td>
                {{ 'templates.versionLabel' | translate: { version: template.latestVersionNumber } }}
                <p-tag [severity]="statusSeverity(template.latestVersionStatus)"
                  [value]="'templates.status.' + template.latestVersionStatus | translate" />
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="6" class="template-list__empty">{{ 'templates.list.empty' | translate }}</td></tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
})
export class TemplateListPage {
  private readonly workflowApi = inject(WorkflowApiService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly permissionService = inject(PermissionService);
  private readonly translate = inject(TranslateService);

  protected readonly templates = signal<WorkflowTemplateSummary[]>([]);
  protected readonly loading = signal(true);
  protected readonly creating = signal(false);
  protected readonly saving = signal(false);

  protected code = '';
  protected readonly channel = signal<WorkflowTemplateChannel>('InApp');
  protected readonly locale = signal<string>('en');
  protected description = '';
  protected subject = '';
  protected bodyText = '';
  protected variables = '';

  protected readonly statusSeverity = templateStatusSeverity;
  // Outside the catalogue: ngx-translate would treat the braces as its own interpolation.
  protected readonly placeholderExample = '{{employeeName}}';

  protected readonly channelOptions = computed(() => {
    // Reading currentLang() makes the labels re-render on a language switch.
    this.translate.currentLang();
    return TEMPLATE_CHANNELS.map((value) => ({ label: this.translate.instant('templates.channel.' + value), value }));
  });

  protected readonly localeOptions = computed(() => {
    this.translate.currentLang();
    return TEMPLATE_LOCALES.map((value) => ({ label: this.translate.instant('templates.locale.' + value), value }));
  });

  protected get canManage(): boolean {
    return this.permissionService.hasPermission('workflow:templates:manage');
  }

  constructor() {
    this.reload();
  }

  private reload(): void {
    this.workflowApi.listTemplates().subscribe({
      next: (templates) => {
        this.templates.set(templates);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('templates.list.loadFailed'));
        this.loading.set(false);
      },
    });
  }

  protected create(): void {
    this.saving.set(true);
    this.workflowApi
      .createTemplate({
        code: this.code.trim(),
        channel: this.channel(),
        locale: this.locale(),
        description: this.description.trim() || null,
        subject: this.subject.trim(),
        body: this.bodyText.trim(),
        allowedVariablesCsv: this.variables.trim(),
      })
      .subscribe({
        next: (created) => {
          this.toastService.success(this.translate.instant('templates.list.created'));
          this.saving.set(false);
          this.router.navigate(['/templates', created.id]);
        },
        error: (error: { message?: string }) => {
          this.toastService.error(error?.message || this.translate.instant('templates.list.createFailed'));
          this.saving.set(false);
        },
      });
  }

  protected open(template: WorkflowTemplateSummary): void {
    this.router.navigate(['/templates', template.id]);
  }
}
