import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import {
  ApiClient,
  AppShellLayoutComponent,
  ButtonComponent,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import type { FieldDefinition, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { SectionCardComponent } from '../shared/section-card.component';

interface PacsConfiguration {
  urlTemplate: string;
  displayName: string | null;
  isEnabled: boolean;
}

/**
 * The PACS viewer seam (spec §41). There is no PACS in this deployment, so this page configures the
 * seam and nothing more: a URL template that turns a study's external reference into a viewer link.
 * When a PACS is procured, one row here lights up "Open in PACS" on every imaging tab. An embedded
 * DICOM viewer stays out of scope until there is a PACS to talk to — that is a deferral, not an
 * omission.
 */
@Component({
  selector: 'his-emr-pacs-settings-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe,
    DynamicFormComponent,
    AppShellLayoutComponent,
    ButtonComponent,
    EmrNavComponent,
    SectionCardComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="pacs-settings">
        <header class="pacs-settings__header">
          <h1>{{ 'emr.s.pacsViewer' | translate }}</h1>
        </header>
        <p class="pacs-settings__hint">
          {{ 'emr.s.pacsViewerUrlTemplateHint' | translate }}
        </p>

        <his-emr-section [heading]="'emr.s.configuration' | translate" [subtitle]="configured() ? null : ('emr.s.noPacsConfigured' | translate)">
          <form (ngSubmit)="save()">
            <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

            @if (canManage()) {
              <div class="pacs-settings__actions">
                <gl-button [loading]="saving()" [disabled]="!formState.valid()" (pressed)="save()">{{ 'emr.s.save' | translate }}</gl-button>
              </div>
            }
          </form>
        </his-emr-section>
      </div>
    </gl-app-shell-layout>
  `,
})
export class PacsSettingsPage {
  private readonly apiClient = inject(ApiClient);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly translate = inject(TranslateService);

  protected readonly saving = signal(false);
  protected readonly configured = signal(false);

  protected readonly canManage = computed(() => this.permissionService.hasPermission('emr:reference-data:manage'));

  private static readonly FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'urlTemplate', fieldType: 'text', required: true },
    { key: 'displayName', fieldType: 'text' },
    { key: 'isEnabled', fieldType: 'checkbox' },
  ];

  protected readonly form = buildFormGroup({ id: 'pacs-settings', fields: PacsSettingsPage.FORM_FIELDS }, { isEnabled: false });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'pacs-settings',
      fields: [
        { ...PacsSettingsPage.FORM_FIELDS[0], label: this.translate.instant('emr.s.viewerUrlTemplate') },
        { ...PacsSettingsPage.FORM_FIELDS[1], label: this.translate.instant('emr.s.displayNameEGThePacsProductName') },
        { ...PacsSettingsPage.FORM_FIELDS[2], label: this.translate.instant('emr.s.enabledImagingTabsRenderTheViewerLink') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.apiClient.get<PacsConfiguration | null>('/emr/imaging-studies/pacs-configuration').subscribe({
      next: (configuration) => {
        if (configuration) {
          this.configured.set(true);
          this.form.reset({
            urlTemplate: configuration.urlTemplate,
            displayName: configuration.displayName ?? '',
            isEnabled: configuration.isEnabled,
          });
        }
      },
      error: () => this.configured.set(false),
    });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);

    this.apiClient
      .put<void>('/emr/imaging-studies/pacs-configuration', {
        urlTemplate: value.urlTemplate,
        displayName: value.displayName || null,
        isEnabled: value.isEnabled,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.pacsConfigurationSaved'));
          this.saving.set(false);
          this.configured.set(true);
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToSavePacsTemplate'));
          this.saving.set(false);
        },
      });
  }
}
