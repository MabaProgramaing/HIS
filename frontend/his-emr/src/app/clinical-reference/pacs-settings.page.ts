import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { CheckboxModule } from 'primeng/checkbox';
import {
  ApiClient,
  AppShellLayoutComponent,
  ButtonComponent,
  InputComponent,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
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
    ReactiveFormsModule,
    CheckboxModule,
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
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
          The viewer URL template, with {{ '{' }}reference{{ '}' }} standing for the study's external image
          reference (e.g. an accession number). Example:
          https://pacs.example.org/viewer?accession={{ '{' }}reference{{ '}' }}. Until a PACS is configured and
          enabled here, imaging shows report links only.
        </p>

        <his-emr-section [heading]="'emr.s.configuration' | translate" [subtitle]="configured() ? null : 'no PACS configured'">
          <form [formGroup]="form" (ngSubmit)="save()">
            <gl-input [label]="'emr.s.viewerUrlTemplate' | translate" formControlName="urlTemplate" />
            <gl-input [label]="'emr.s.displayNameEGThePacsProductName' | translate" formControlName="displayName" />

            <label class="pacs-settings__field pacs-settings__field--inline" for="pacs-enabled">
              <p-checkbox inputId="pacs-enabled" formControlName="isEnabled" [binary]="true" />
              {{ 'emr.s.enabledImagingTabsRenderTheViewerLink' | translate }}
            </label>

            @if (canManage()) {
              <div class="pacs-settings__actions">
                <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">{{ 'emr.s.save' | translate }}</gl-button>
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
  private readonly formBuilder = inject(FormBuilder);

  protected readonly saving = signal(false);
  protected readonly configured = signal(false);

  protected readonly canManage = computed(() => this.permissionService.hasPermission('emr:reference-data:manage'));

  protected readonly form = this.formBuilder.nonNullable.group({
    urlTemplate: ['', Validators.required],
    displayName: [''],
    isEnabled: [false],
  });

  constructor() {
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
          this.toastService.success('PACS configuration saved.');
          this.saving.set(false);
          this.configured.set(true);
        },
        error: () => {
          this.toastService.error('Failed to save — the template must be an http(s) URL containing {reference}.');
          this.saving.set(false);
        },
      });
  }
}
