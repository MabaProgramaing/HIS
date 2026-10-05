import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { CheckboxModule } from 'primeng/checkbox';
import { InputNumberModule } from 'primeng/inputnumber';
import { ClinicalReferenceService, DefinitionRow } from './clinical-reference.service';

export interface DefinitionFieldConfig {
  key: string;
  label: string;
  type: 'text' | 'checkbox' | 'number';
  required?: boolean;
  showInTable?: boolean;
}

/**
 * Config-driven administration for one definition master (policy §5): search, paged table with
 * inactive rows visible, add/edit form built from the field config, and activate/deactivate —
 * never delete.
 */
@Component({
  selector: 'his-emr-definition-admin',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, 
    ButtonComponent, InputComponent, FormsModule, TableModule, TagModule,
    CheckboxModule, InputNumberModule,
  ],
  template: `
    <div class="definition-admin">
      <div class="definition-admin__toolbar">
        <gl-input
          [label]="'emr.s.searchTitle' | translate: { title: title.toLowerCase() }"
          [ngModel]="search()"
          (ngModelChange)="search.set($event); reload(1)"
        />
        <gl-button variant="secondary" (click)="startAdd()">
          {{ editing() ? ('emr.s.newEntry' | translate) : formOpen() ? ('emr.s.close' | translate) : ('emr.s.addSingular' | translate: { item: singular }) }}
        </gl-button>
      </div>

      @if (formOpen()) {
        <div class="definition-admin__form">
          <div class="definition-admin__form-grid">
            @if (!editing()) {
              <gl-input [label]="'emr.s.code' | translate" [(ngModel)]="draftCode" />
            }
            @for (field of fields; track field.key) {
              @if (field.type === 'text') {
                <gl-input [label]="field.label" [ngModel]="draft()[field.key] ?? ''" (ngModelChange)="setDraft(field.key, $event)" />
              } @else if (field.type === 'number') {
                <label class="definition-admin__field" [for]="idFor(field.key)">
                  <span class="definition-admin__field-label">{{ field.label }}</span>
                  <p-inputnumber
                    [inputId]="idFor(field.key)"
                    [ngModel]="asNumber(draft()[field.key])"
                    (ngModelChange)="setDraft(field.key, $event)"
                    fluid
                  />
                </label>
              } @else {
                <label class="definition-admin__checkbox" [for]="idFor(field.key)">
                  <p-checkbox
                    [inputId]="idFor(field.key)"
                    [binary]="true"
                    [ngModel]="!!draft()[field.key]"
                    (ngModelChange)="setDraft(field.key, $event)"
                  />
                  <span>{{ field.label }}</span>
                </label>
              }
            }
          </div>
          <div class="definition-admin__form-actions">
            <gl-button [loading]="saving()" [disabled]="!isDraftValid()" (click)="save()">
              {{ editing() ? ('emr.s.saveChanges' | translate) : ('emr.s.create' | translate) }}
            </gl-button>
          </div>
        </div>
      }

      <p-table [value]="rows()" [loading]="loading()" [rowHover]="true">
        <ng-template #header>
          <tr>
            <th>{{ 'emr.s.code' | translate }}</th>
            <th>{{ 'emr.s.nameEn' | translate }}</th>
            <th>{{ 'emr.s.nameAr' | translate }}</th>
            @for (field of tableFields; track field.key) {
              <th>{{ field.label }}</th>
            }
            <th>{{ 'emr.s.status' | translate }}</th>
            <th></th>
          </tr>
        </ng-template>
        <ng-template #body let-row>
          <tr (click)="startEdit(row)" class="definition-admin__row">
            <td class="definition-admin__code">{{ row.code }}</td>
            <td>{{ row.nameEn }}</td>
            <td dir="rtl">{{ row.nameAr ?? '—' }}</td>
            @for (field of tableFields; track field.key) {
              <td>{{ formatCell(row[field.key]) }}</td>
            }
            <td>
              <p-tag [severity]="row.isActive ? 'success' : 'secondary'" [value]="row.isActive ? ('emr.s.active' | translate) : ('emr.s.inactive' | translate)" />
            </td>
            <td class="definition-admin__actions">
              <gl-button variant="ghost" (click)="toggleActive(row); $event.stopPropagation()">
                {{ row.isActive ? ('emr.s.deactivate' | translate) : ('emr.s.activate' | translate) }}
              </gl-button>
            </td>
          </tr>
        </ng-template>
        <ng-template #emptymessage>
          <tr><td [attr.colspan]="tableFields.length + 5" class="definition-admin__empty">{{ 'emr.s.noEntries' | translate }}</td></tr>
        </ng-template>
      </p-table>

      <footer class="definition-admin__pager">
        <gl-button variant="ghost" [disabled]="pageNumber() <= 1" (click)="reload(pageNumber() - 1)">{{ 'emr.s.previous' | translate }}</gl-button>
        <span>{{ 'emr.s.pageOfTotal' | translate: { page: pageNumber(), total: totalPages() } }}</span>
        <gl-button variant="ghost" [disabled]="pageNumber() >= totalPages()" (click)="reload(pageNumber() + 1)">{{ 'emr.s.next' | translate }}</gl-button>
      </footer>
    </div>
  `,
})
export class DefinitionAdminComponent implements OnInit {
  private readonly referenceService = inject(ClinicalReferenceService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  /** REST path segment, e.g. "medications". */
  @Input({ required: true }) kindPath = '';
  /** Toggle-endpoint kind, e.g. "Medication". */
  @Input({ required: true }) kind = '';
  @Input({ required: true }) title = '';
  @Input({ required: true }) singular = '';
  /** Extra fields beyond Code/NameEn/NameAr (which are always present). */
  @Input() extraFields: DefinitionFieldConfig[] = [];

  protected fields: DefinitionFieldConfig[] = [];
  protected tableFields: DefinitionFieldConfig[] = [];

  protected readonly rows = signal<DefinitionRow[]>([]);
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly editing = signal<DefinitionRow | null>(null);
  protected readonly search = signal('');
  protected readonly pageNumber = signal(1);
  protected readonly totalPages = signal(1);
  protected readonly draft = signal<Record<string, unknown>>({});
  protected draftCode = '';

  ngOnInit(): void {
    this.fields = [
      { key: 'nameEn', label: this.translate.instant('emr.s.nameEnglish'), type: 'text', required: true },
      { key: 'nameAr', label: this.translate.instant('emr.s.nameArabic'), type: 'text' },
      ...this.extraFields,
      { key: 'synonymsCsv', label: this.translate.instant('emr.s.synonymsCommaSeparated'), type: 'text' },
    ];
    this.tableFields = this.extraFields.filter((f) => f.showInTable);
    this.reload(1);
  }

  protected reload(page: number): void {
    this.loading.set(true);
    this.referenceService
      .listDefinitions(this.kindPath, this.search().trim() || null, page, 25)
      .subscribe({
        next: (result) => {
          this.rows.set([...result.items]);
          this.pageNumber.set(result.pageNumber);
          this.totalPages.set(Math.max(result.totalPages, 1));
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToLoadTitle', { title: this.title.toLowerCase() }));
          this.loading.set(false);
        },
      });
  }

  protected startAdd(): void {
    if (this.formOpen() && !this.editing()) {
      this.formOpen.set(false);
      return;
    }
    this.editing.set(null);
    this.draftCode = '';
    this.draft.set({});
    this.formOpen.set(true);
  }

  protected startEdit(row: DefinitionRow): void {
    this.editing.set(row);
    this.draft.set({ ...row });
    this.formOpen.set(true);
  }

  protected setDraft(key: string, value: unknown): void {
    this.draft.update((d) => ({ ...d, [key]: value }));
  }

  protected asNumber(value: unknown): number | null {
    return typeof value === 'number' ? value : null;
  }

  protected isDraftValid(): boolean {
    if (!this.editing() && !this.draftCode.trim()) return false;
    return this.fields
      .filter((f) => f.required)
      .every((f) => `${this.draft()[f.key] ?? ''}`.trim().length > 0);
  }

  protected save(): void {
    this.saving.set(true);
    const body = { ...this.draft() };
    const editing = this.editing();
    const request = editing
      ? this.referenceService.updateDefinition(this.kindPath, editing.id, {
          displayOrder: editing.displayOrder ?? 0,
          ...body,
        })
      : this.referenceService.createDefinition(this.kindPath, { code: this.draftCode.trim(), ...body });

    request.subscribe({
      next: () => {
        this.toastService.success(editing ? this.translate.instant('emr.s.savedToast') : this.translate.instant('emr.s.createdToast'));
        this.saving.set(false);
        this.formOpen.set(false);
        this.editing.set(null);
        this.reload(this.pageNumber());
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.saveFailedCheckCodeUniqueAndRequired'));
        this.saving.set(false);
      },
    });
  }

  protected toggleActive(row: DefinitionRow): void {
    this.referenceService.setDefinitionActive(this.kind, row.id, !row.isActive).subscribe({
      next: () => this.reload(this.pageNumber()),
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToChangeTheStatus')),
    });
  }

  protected formatCell(value: unknown): string {
    if (value === null || value === undefined || value === '') return '—';
    if (typeof value === 'boolean') return value ? this.translate.instant('emr.s.yes') : this.translate.instant('emr.s.no');
    return `${value}`;
  }

  protected idFor(key: string): string {
    return `${this.kindPath}-${key}`;
  }
}
