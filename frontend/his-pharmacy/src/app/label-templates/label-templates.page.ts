import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  LABEL_BLOCKS,
  LABEL_CLASSES,
  LabelBlock,
  LabelLanguageOrder,
  PharmacyLabelClass,
  PharmacyLabelTemplate,
} from './label-templates.models';
import { LabelTemplateService } from './label-templates.service';

/**
 * Label layouts per class (spec §26; HIS-081).
 *
 * The editor locks the blocks a class cannot drop and shows why: a compounded label without its
 * beyond-use date, or a hazardous one without its warning, is not a formatting preference, and the
 * server refuses it anyway. The preview is a arrangement of the blocks in reading order rather than
 * a rendered label — what goes to the printer is the driver's business, and a picture here would
 * promise a fidelity this screen cannot keep.
 */
@Component({
  selector: 'his-pharmacy-label-templates-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DialogModule,
    FormsModule,
    InputNumberModule,
    InputTextModule,
    MessageModule,
    PharmacyNavComponent,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="label-templates">
        <header class="label-templates__header">
          <div>
            <h1>{{ 'labelTemplates.title' | translate }}</h1>
            <p class="label-templates__subtitle">{{ 'labelTemplates.subtitle' | translate }}</p>
          </div>
          @if (canGovern()) {
            <p-button icon="pi pi-plus" [label]="'labelTemplates.add' | translate" (onClick)="openNew()" />
          }
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <p-table [value]="templates()" dataKey="id" [rowHover]="true" [loading]="loading()" styleClass="pharmacy-table">
          <ng-template #header>
            <tr>
              <th>{{ 'labelTemplates.template' | translate }}</th>
              <th>{{ 'labelTemplates.class' | translate }}</th>
              <th>{{ 'labelTemplates.size' | translate }}</th>
              <th>{{ 'labelTemplates.language' | translate }}</th>
              <th>{{ 'labelTemplates.blocks' | translate }}</th>
              <th>{{ 'common.actions' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-template>
            <tr>
              <td>
                {{ template.nameEn }}
                <div class="label-templates__meta">{{ template.code }}</div>
                @if (template.isDefault) {
                  <p-tag severity="success" [value]="'labelTemplates.default' | translate" />
                }
              </td>
              <td>{{ 'labelTemplates.classes.' + template.labelClass | translate }}</td>
              <td>{{ template.widthMm }} × {{ template.heightMm }} mm</td>
              <td>{{ 'labelTemplates.languages.' + template.languageOrder | translate }}</td>
              <td>
                <div class="label-templates__blocks">
                  @for (block of template.blocks; track block) {
                    <p-tag
                      [severity]="template.mandatoryBlocks.includes(block) ? 'info' : 'secondary'"
                      [value]="'labelTemplates.blockNames.' + block | translate"
                    />
                  }
                </div>
              </td>
              <td>
                @if (canGovern()) {
                  <p-button [text]="true" [label]="'common.edit' | translate" (onClick)="openEdit(template)" />
                }
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="6" class="label-templates__empty">{{ 'labelTemplates.none' | translate }}</td>
            </tr>
          </ng-template>
        </p-table>
      </div>

      <p-dialog
        [visible]="editing()"
        (visibleChange)="$event ? null : close()"
        [modal]="true"
        [style]="{ width: '46rem' }"
        [header]="'labelTemplates.editorTitle' | translate"
      >
        <div class="label-templates__dialog">
          <div class="label-templates__row">
            <label class="label-templates__field" for="label-code">
              {{ 'labelTemplates.code' | translate }}
              <input pInputText id="label-code" [ngModel]="code()" (ngModelChange)="code.set($event)" [disabled]="!!editingId()" />
            </label>
            <label class="label-templates__field" for="label-class">
              {{ 'labelTemplates.class' | translate }}
              <p-select
                inputId="label-class"
                [ngModel]="labelClass()"
                (ngModelChange)="onClassChange($event)"
                [options]="classOptions"
                optionLabel="label"
                optionValue="value"
                [disabled]="!!editingId()"
                appendTo="body"
              />
            </label>
          </div>

          <div class="label-templates__row">
            <label class="label-templates__field" for="label-name-en">
              {{ 'labelTemplates.nameEn' | translate }}
              <input pInputText id="label-name-en" [ngModel]="nameEn()" (ngModelChange)="nameEn.set($event)" />
            </label>
            <label class="label-templates__field" for="label-name-ar">
              {{ 'labelTemplates.nameAr' | translate }}
              <input pInputText id="label-name-ar" [ngModel]="nameAr()" (ngModelChange)="nameAr.set($event)" dir="rtl" />
            </label>
          </div>

          <div class="label-templates__row">
            <label class="label-templates__field" for="label-width">
              {{ 'labelTemplates.widthMm' | translate }}
              <p-inputnumber inputId="label-width" [ngModel]="widthMm()" (ngModelChange)="widthMm.set($event)" [min]="10" [max]="300" />
            </label>
            <label class="label-templates__field" for="label-height">
              {{ 'labelTemplates.heightMm' | translate }}
              <p-inputnumber inputId="label-height" [ngModel]="heightMm()" (ngModelChange)="heightMm.set($event)" [min]="10" [max]="300" />
            </label>
            <label class="label-templates__field" for="label-language">
              {{ 'labelTemplates.language' | translate }}
              <p-select
                inputId="label-language"
                [ngModel]="languageOrder()"
                (ngModelChange)="languageOrder.set($event)"
                [options]="languageOptions"
                optionLabel="label"
                optionValue="value"
                appendTo="body"
              />
            </label>
          </div>

          <div class="label-templates__blocks-editor">
            <h2 class="label-templates__section">{{ 'labelTemplates.blocks' | translate }}</h2>
            @for (block of allBlocks; track block) {
              <label class="label-templates__check" [for]="'label-block-' + block">
                <p-checkbox
                  [inputId]="'label-block-' + block"
                  [binary]="true"
                  [ngModel]="hasBlock(block)"
                  (ngModelChange)="toggleBlock(block, $event)"
                  [disabled]="isMandatory(block)"
                />
                {{ 'labelTemplates.blockNames.' + block | translate }}
                @if (isMandatory(block)) {
                  <span class="label-templates__locked">{{ 'labelTemplates.mandatory' | translate }}</span>
                }
              </label>
            }
          </div>

          <div class="label-templates__preview">
            <h2 class="label-templates__section">{{ 'labelTemplates.preview' | translate }}</h2>
            <p class="label-templates__meta">{{ 'labelTemplates.previewHint' | translate }}</p>
            <ol class="label-templates__preview-list">
              @for (block of selectedBlocks(); track block) {
                <li>{{ 'labelTemplates.blockNames.' + block | translate }}</li>
              }
            </ol>
          </div>

          <label class="label-templates__check" for="label-default">
            <p-checkbox inputId="label-default" [binary]="true" [ngModel]="isDefault()" (ngModelChange)="isDefault.set($event)" />
            {{ 'labelTemplates.makeDefault' | translate }}
          </label>

          @if (dialogError(); as message) {
            <p-message severity="error" [closable]="false">{{ message }}</p-message>
          }
        </div>

        <ng-template #footer>
          <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="close()" />
          <p-button [label]="'common.save' | translate" [disabled]="submitting() || !code() || !nameEn()" (onClick)="save()" />
        </ng-template>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './label-templates.page.scss',
})
export class LabelTemplatesPage {
  private readonly labelTemplateService = inject(LabelTemplateService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly allBlocks = LABEL_BLOCKS;
  protected readonly templates = signal<PharmacyLabelTemplate[]>([]);
  protected readonly loading = signal(false);
  protected readonly submitting = signal(false);
  protected readonly editing = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly dialogError = signal<string | null>(null);

  protected readonly code = signal<string | null>(null);
  protected readonly nameEn = signal<string | null>(null);
  protected readonly nameAr = signal<string | null>(null);
  protected readonly labelClass = signal<PharmacyLabelClass>('InpatientUnitDose');
  protected readonly widthMm = signal(50);
  protected readonly heightMm = signal(25);
  protected readonly languageOrder = signal<LabelLanguageOrder>('EnglishFirst');
  protected readonly selectedBlocks = signal<LabelBlock[]>([]);
  protected readonly isDefault = signal(false);

  protected readonly canGovern = computed(() => this.permissionService.hasPermission('pharmacy:label-templates:govern'));

  protected readonly classOptions = LABEL_CLASSES.map((value) => ({
    value,
    label: this.translate.instant(`labelTemplates.classes.${value}`),
  }));

  protected readonly languageOptions: { value: LabelLanguageOrder; label: string }[] = [
    { value: 'EnglishFirst', label: this.translate.instant('labelTemplates.languages.EnglishFirst') },
    { value: 'ArabicFirst', label: this.translate.instant('labelTemplates.languages.ArabicFirst') },
  ];

  constructor() {
    this.load();
  }

  protected hasBlock(block: LabelBlock): boolean {
    return this.selectedBlocks().includes(block);
  }

  /**
   * The mandatory set comes from a saved template of the same class when one exists; for a new
   * class it is whatever the server sends back on the first save. Locking what we know beats
   * duplicating the rule table here and letting the two drift.
   */
  protected isMandatory(block: LabelBlock): boolean {
    const known = this.templates().find((t) => t.labelClass === this.labelClass());

    return known?.mandatoryBlocks.includes(block) ?? false;
  }

  protected toggleBlock(block: LabelBlock, on: boolean): void {
    this.selectedBlocks.update((blocks) => (on ? [...new Set([...blocks, block])] : blocks.filter((b) => b !== block)));
  }

  protected onClassChange(labelClass: PharmacyLabelClass): void {
    this.labelClass.set(labelClass);

    const known = this.templates().find((t) => t.labelClass === labelClass);

    if (known) {
      this.selectedBlocks.set([...known.mandatoryBlocks]);
    }
  }

  protected openNew(): void {
    this.editingId.set(null);
    this.code.set(null);
    this.nameEn.set(null);
    this.nameAr.set(null);
    this.labelClass.set('InpatientUnitDose');
    this.widthMm.set(50);
    this.heightMm.set(25);
    this.languageOrder.set('EnglishFirst');
    this.selectedBlocks.set([]);
    this.isDefault.set(false);
    this.dialogError.set(null);
    this.onClassChange('InpatientUnitDose');
    this.editing.set(true);
  }

  protected openEdit(template: PharmacyLabelTemplate): void {
    this.editingId.set(template.id);
    this.code.set(template.code);
    this.nameEn.set(template.nameEn);
    this.nameAr.set(template.nameAr);
    this.labelClass.set(template.labelClass);
    this.widthMm.set(template.widthMm);
    this.heightMm.set(template.heightMm);
    this.languageOrder.set(template.languageOrder);
    this.selectedBlocks.set([...template.blocks]);
    this.isDefault.set(template.isDefault);
    this.dialogError.set(null);
    this.editing.set(true);
  }

  protected close(): void {
    this.editing.set(false);
    this.dialogError.set(null);
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.labelTemplateService.templates({ activeOnly: true }).subscribe({
      next: (templates) => {
        this.templates.set(templates);
        this.loading.set(false);
      },
      error: (error: { message?: string }) => {
        this.error.set(error?.message || this.translate.instant('labelTemplates.loadError'));
        this.loading.set(false);
      },
    });
  }

  protected save(): void {
    const code = this.code();
    const nameEn = this.nameEn();

    if (!code || !nameEn) {
      return;
    }

    this.submitting.set(true);
    this.dialogError.set(null);

    this.labelTemplateService
      .save({
        id: this.editingId(),
        code,
        nameEn,
        nameAr: this.nameAr(),
        labelClass: this.labelClass(),
        widthMm: this.widthMm(),
        heightMm: this.heightMm(),
        languageOrder: this.languageOrder(),
        blocks: this.selectedBlocks(),
        isDefault: this.isDefault(),
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('labelTemplates.savedToast'));
          this.submitting.set(false);
          this.close();
          this.load();
        },
        error: (error: { message?: string }) => {
          // The server names the missing mandatory block, which is more use than a generic failure.
          this.dialogError.set(error?.message || this.translate.instant('labelTemplates.saveError'));
          this.submitting.set(false);
        },
      });
  }
}
