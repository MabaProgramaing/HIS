import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { SelectModule } from 'primeng/select';
import {
  ClinicalCatalog, ClinicalCatalogItem, ClinicalReferenceService,
} from './clinical-reference.service';

/**
 * Generic-catalog administration (policy §5): pick a catalog, manage its bilingual items —
 * add, edit, deactivate/reactivate (never delete) — and create whole new catalogs without a
 * deployment (policy §31).
 */
@Component({
  selector: 'his-emr-catalog-admin',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, ButtonComponent, InputComponent, FormsModule, TableModule, TagModule, SelectModule],
  template: `
    <div class="catalog-admin">
      <div class="catalog-admin__toolbar">
        <label class="catalog-admin__field" for="catalogPicker">
          <span class="catalog-admin__field-label">{{ 'emr.s.catalog' | translate }}</span>
          <p-select
            inputId="catalogPicker"
            [options]="catalogs()"
            optionLabel="nameEn"
            [filter]="true"
            [placeholder]="'emr.s.chooseACatalog' | translate"
            [ngModel]="selectedCatalog()"
            (ngModelChange)="selectCatalog($event)"
            fluid
          />
        </label>
        <gl-input [label]="'emr.s.searchItems' | translate" [ngModel]="search()" (ngModelChange)="search.set($event); reloadItems(1)" />
        <gl-button variant="secondary" [disabled]="!selectedCatalog()" (click)="startAdd()">
          {{ formOpen() && !editing() ? ('emr.s.close' | translate) : ('emr.s.addItem' | translate) }}
        </gl-button>
        <gl-button variant="ghost" (click)="newCatalogOpen.set(!newCatalogOpen())">{{ 'emr.s.newCatalog' | translate }}</gl-button>
      </div>

      @if (newCatalogOpen()) {
        <div class="catalog-admin__form">
          <div class="catalog-admin__form-grid">
            <gl-input [label]="'emr.s.catalogCodeEGDressingType' | translate" [(ngModel)]="newCatalogCode" />
            <gl-input [label]="'emr.s.nameEnglish' | translate" [(ngModel)]="newCatalogNameEn" />
            <gl-input [label]="'emr.s.nameArabic' | translate" [(ngModel)]="newCatalogNameAr" />
          </div>
          <div class="catalog-admin__form-actions">
            <gl-button [disabled]="!newCatalogCode.trim() || !newCatalogNameEn.trim()" (click)="createCatalog()">{{ 'emr.s.createCatalog' | translate }}</gl-button>
          </div>
        </div>
      }

      @if (formOpen()) {
        <div class="catalog-admin__form">
          <div class="catalog-admin__form-grid">
            @if (!editing()) {
              <gl-input [label]="'emr.s.code' | translate" [(ngModel)]="draftCode" />
            }
            <gl-input [label]="'emr.s.nameEnglish' | translate" [(ngModel)]="draftNameEn" />
            <gl-input [label]="'emr.s.nameArabic' | translate" [(ngModel)]="draftNameAr" />
            <gl-input [label]="'emr.s.synonymsCommaSeparated' | translate" [(ngModel)]="draftSynonyms" />
            <gl-input [label]="'emr.s.standardCodeOptional' | translate" [(ngModel)]="draftStandardCode" />
            <gl-input [label]="'emr.s.codingSystemOptional' | translate" [(ngModel)]="draftCodingSystem" />
          </div>
          <div class="catalog-admin__form-actions">
            <gl-button [loading]="saving()" [disabled]="(!editing() && !draftCode.trim()) || !draftNameEn.trim()" (click)="save()">
              {{ editing() ? ('emr.s.saveChanges' | translate) : ('emr.s.createItem' | translate) }}
            </gl-button>
          </div>
        </div>
      }

      <p-table [value]="items()" [loading]="loading()" [rowHover]="true">
        <ng-template #header>
          <tr>
            <th>{{ 'emr.s.code' | translate }}</th>
            <th>{{ 'emr.s.nameEn' | translate }}</th>
            <th>{{ 'emr.s.nameAr' | translate }}</th>
            <th>{{ 'emr.s.synonyms' | translate }}</th>
            <th>{{ 'emr.s.standardCode' | translate }}</th>
            <th>{{ 'emr.s.status' | translate }}</th>
            <th></th>
          </tr>
        </ng-template>
        <ng-template #body let-item>
          <tr (click)="startEdit(item)" class="catalog-admin__row">
            <td class="catalog-admin__code">{{ item.code }}</td>
            <td>{{ item.nameEn }}</td>
            <td dir="rtl">{{ item.nameAr ?? '—' }}</td>
            <td>{{ item.synonymsCsv ?? '—' }}</td>
            <td>{{ item.standardCode ?? '—' }}</td>
            <td>
              <p-tag [severity]="item.isActive ? 'success' : 'secondary'" [value]="item.isActive ? ('emr.s.active' | translate) : ('emr.s.inactive' | translate)" />
            </td>
            <td class="catalog-admin__actions">
              <gl-button variant="ghost" (click)="toggleActive(item); $event.stopPropagation()">
                {{ item.isActive ? ('emr.s.deactivate' | translate) : ('emr.s.activate' | translate) }}
              </gl-button>
            </td>
          </tr>
        </ng-template>
        <ng-template #emptymessage>
          <tr><td colspan="7" class="catalog-admin__empty">
            {{ selectedCatalog() ? ('emr.s.noItemsInThisCatalog' | translate) : ('emr.s.chooseACatalogToManageItsItems' | translate) }}
          </td></tr>
        </ng-template>
      </p-table>

      <footer class="catalog-admin__pager">
        <gl-button variant="ghost" [disabled]="pageNumber() <= 1" (click)="reloadItems(pageNumber() - 1)">{{ 'emr.s.previous' | translate }}</gl-button>
        <span>{{ 'emr.s.pageOfTotal' | translate: { page: pageNumber(), total: totalPages() } }}</span>
        <gl-button variant="ghost" [disabled]="pageNumber() >= totalPages()" (click)="reloadItems(pageNumber() + 1)">{{ 'emr.s.next' | translate }}</gl-button>
      </footer>
    </div>
  `,
})
export class CatalogAdminComponent {
  private readonly referenceService = inject(ClinicalReferenceService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly catalogs = signal<ClinicalCatalog[]>([]);
  protected readonly selectedCatalog = signal<ClinicalCatalog | null>(null);
  protected readonly items = signal<ClinicalCatalogItem[]>([]);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly editing = signal<ClinicalCatalogItem | null>(null);
  protected readonly newCatalogOpen = signal(false);
  protected readonly search = signal('');
  protected readonly pageNumber = signal(1);
  protected readonly totalPages = signal(1);

  protected draftCode = '';
  protected draftNameEn = '';
  protected draftNameAr = '';
  protected draftSynonyms = '';
  protected draftStandardCode = '';
  protected draftCodingSystem = '';
  protected newCatalogCode = '';
  protected newCatalogNameEn = '';
  protected newCatalogNameAr = '';

  constructor() {
    this.reloadCatalogs();
  }

  private reloadCatalogs(): void {
    this.referenceService.listCatalogs().subscribe({
      next: (catalogs) => this.catalogs.set(catalogs),
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToLoadCatalogs')),
    });
  }

  protected selectCatalog(catalog: ClinicalCatalog | null): void {
    this.selectedCatalog.set(catalog);
    this.formOpen.set(false);
    this.editing.set(null);
    this.reloadItems(1);
  }

  protected reloadItems(page: number): void {
    const catalog = this.selectedCatalog();
    if (!catalog) {
      this.items.set([]);
      return;
    }

    this.loading.set(true);
    this.referenceService
      .listCatalogItems(catalog.id, this.search().trim() || null, page, 25)
      .subscribe({
        next: (result) => {
          this.items.set([...result.items]);
          this.pageNumber.set(result.pageNumber);
          this.totalPages.set(Math.max(result.totalPages, 1));
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToLoadCatalogItems'));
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
    this.draftNameEn = '';
    this.draftNameAr = '';
    this.draftSynonyms = '';
    this.draftStandardCode = '';
    this.draftCodingSystem = '';
    this.formOpen.set(true);
  }

  protected startEdit(item: ClinicalCatalogItem): void {
    this.editing.set(item);
    this.draftNameEn = item.nameEn;
    this.draftNameAr = item.nameAr ?? '';
    this.draftSynonyms = item.synonymsCsv ?? '';
    this.draftStandardCode = item.standardCode ?? '';
    this.draftCodingSystem = item.codingSystem ?? '';
    this.formOpen.set(true);
  }

  protected save(): void {
    const catalog = this.selectedCatalog();
    if (!catalog) return;

    this.saving.set(true);
    const body = {
      nameEn: this.draftNameEn.trim(),
      nameAr: this.draftNameAr.trim() || null,
      synonymsCsv: this.draftSynonyms.trim() || null,
      standardCode: this.draftStandardCode.trim() || null,
      codingSystem: this.draftCodingSystem.trim() || null,
      displayOrder: this.editing()?.displayOrder ?? 0,
      parentId: this.editing()?.parentId ?? null,
      descriptionEn: this.editing()?.descriptionEn ?? null,
      descriptionAr: this.editing()?.descriptionAr ?? null,
      effectiveFrom: this.editing()?.effectiveFrom ?? null,
      effectiveTo: this.editing()?.effectiveTo ?? null,
    };

    const editing = this.editing();
    const request = editing
      ? this.referenceService.updateCatalogItem(editing.id, body)
      : this.referenceService.createCatalogItem(catalog.id, { code: this.draftCode.trim(), ...body });

    request.subscribe({
      next: () => {
        this.toastService.success(editing ? this.translate.instant('emr.s.savedToast') : this.translate.instant('emr.s.itemCreated'));
        this.saving.set(false);
        this.formOpen.set(false);
        this.editing.set(null);
        this.reloadItems(this.pageNumber());
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.saveFailedDuplicateCodeOrName'));
        this.saving.set(false);
      },
    });
  }

  protected toggleActive(item: ClinicalCatalogItem): void {
    this.referenceService.setCatalogItemActive(item.id, !item.isActive).subscribe({
      next: () => this.reloadItems(this.pageNumber()),
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToChangeTheStatus')),
    });
  }

  protected createCatalog(): void {
    this.referenceService
      .createCatalog(this.newCatalogCode.trim(), this.newCatalogNameEn.trim(), this.newCatalogNameAr.trim() || null, null)
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.catalogCreated'));
          this.newCatalogOpen.set(false);
          this.newCatalogCode = '';
          this.newCatalogNameEn = '';
          this.newCatalogNameAr = '';
          this.reloadCatalogs();
        },
        error: () => this.toastService.error(this.translate.instant('emr.s.failedToCreateTheCatalogCodeMayExist')),
      });
  }
}
