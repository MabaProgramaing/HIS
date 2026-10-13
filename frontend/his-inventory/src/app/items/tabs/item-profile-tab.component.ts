import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { LanguageService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { InventoryEditSectionComponent, withSectionChanges } from '../../shared/inventory-edit-section.component';
import { InventoryInlineEditComponent } from '../../shared/inventory-inline-edit.component';
import {
  ITEM_TYPES,
  Item,
  ItemCategory,
  UnitOfMeasure,
  toUpdateItemRequest,
} from '../item.models';
import { ItemService } from '../item.service';

/**
 * The item's own facts, inside the workspace rather than behind a separate form route.
 *
 * Reaching this used to mean leaving the 360 view for `/items/:id`, a 698-line form across nine
 * sections behind one Save -- so correcting a name submitted the carton packaging and the unit
 * conversions along with it. Here the two blocks save independently, and each still sends the whole
 * item as the endpoint requires (`toUpdateItemRequest` for the fields this tab does not show,
 * `withSectionChanges` for the ones it does). No API change.
 *
 * Its reference lists load when this component is constructed, which the workspace shell does on
 * the first visit to the tab -- the lazy half of the loading design. The item itself comes from the
 * single `/360` call the page already made, so opening this tab costs the two small reference
 * reads and nothing else.
 */
@Component({
  selector: 'his-inventory-item-profile-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    CheckboxModule,
    InputTextModule,
    ReactiveFormsModule,
    SelectModule,
    TranslatePipe,
    InventoryEditSectionComponent,
    InventoryInlineEditComponent,
  ],
  template: `
    <div class="item-profile-tab">
      <his-inventory-edit-section
        [title]="'items.form.sectionIdentification' | translate"
        [form]="identification"
        permission="inventory:items:write"
        [saving]="savingIdentification()"
        [error]="identificationError()"
        (save)="saveIdentification()"
        #identificationSection
      >
        <div [formGroup]="identification" class="item-profile-tab__fields">
          <his-inventory-inline-edit
            [label]="'items.form.nameEnLabel' | translate"
            [display]="itemRecord().name"
            [required]="true"
            controlId="profile-name"
          >
            <input
              editor
              pInputText
              id="profile-name"
              formControlName="name"
              class="item-profile-tab__control"
              [placeholder]="'items.form.namePlaceholder' | translate"
            />
          </his-inventory-inline-edit>

          <his-inventory-inline-edit
            [label]="'items.form.nameArLabel' | translate"
            [display]="itemRecord().arabicName"
            controlId="profile-name-ar"
          >
            <input
              editor
              pInputText
              id="profile-name-ar"
              formControlName="arabicName"
              class="item-profile-tab__control gl-rtl-field"
              [placeholder]="'items.form.nameArPlaceholder' | translate"
            />
          </his-inventory-inline-edit>

          <his-inventory-inline-edit
            [label]="'items.form.descriptionLabel' | translate"
            [display]="itemRecord().description"
            controlId="profile-description"
          >
            <input
              editor
              pInputText
              id="profile-description"
              formControlName="description"
              class="item-profile-tab__control"
              [placeholder]="'items.form.descriptionPlaceholder' | translate"
            />
          </his-inventory-inline-edit>

          <his-inventory-inline-edit
            [label]="'items.form.categoryLabel' | translate"
            [display]="categoryLabel()"
            [required]="true"
            controlId="profile-category"
          >
            <p-select
              editor
              inputId="profile-category"
              formControlName="categoryId"
              [options]="categories()"
              optionLabel="name"
              optionValue="id"
              class="item-profile-tab__control"
              [placeholder]="'items.form.categoryPlaceholder' | translate"
            >
              <ng-template #selectedItem let-option>{{ localizedName(option) }}</ng-template>
              <ng-template #item let-option>{{ localizedName(option) }}</ng-template>
            </p-select>
          </his-inventory-inline-edit>

          <his-inventory-inline-edit
            [label]="'items.form.typeLabel' | translate"
            [display]="typeLabel()"
            controlId="profile-type"
          >
            <p-select
              editor
              inputId="profile-type"
              formControlName="type"
              [options]="itemTypes"
              class="item-profile-tab__control"
              [placeholder]="'items.form.typePlaceholder' | translate"
            >
              <ng-template #selectedItem let-value>{{ 'itemType.' + value | translate }}</ng-template>
              <ng-template #item let-value>{{ 'itemType.' + value | translate }}</ng-template>
            </p-select>
          </his-inventory-inline-edit>

          <his-inventory-inline-edit
            [label]="'items.form.uomLabel' | translate"
            [display]="itemRecord().baseUomCode"
            [required]="true"
            controlId="profile-uom"
          >
            <p-select
              editor
              inputId="profile-uom"
              formControlName="baseUomId"
              [options]="unitsOfMeasure()"
              optionLabel="name"
              optionValue="id"
              class="item-profile-tab__control"
              [placeholder]="'items.form.uomPlaceholder' | translate"
            >
              <ng-template #selectedItem let-option>{{ localizedName(option) }}</ng-template>
              <ng-template #item let-option>{{ localizedName(option) }}</ng-template>
            </p-select>
          </his-inventory-inline-edit>
        </div>
      </his-inventory-edit-section>

      <his-inventory-edit-section
        [title]="'items.form.sectionTracking' | translate"
        [form]="tracking"
        permission="inventory:items:write"
        [saving]="savingTracking()"
        [error]="trackingError()"
        (save)="saveTracking()"
        #trackingSection
      >
        <div [formGroup]="tracking" class="item-profile-tab__fields">
          <his-inventory-inline-edit
            [label]="'items.form.lotTrackingLabel' | translate"
            [display]="yesNo(itemRecord().lotTrackingRequired)"
            controlId="profile-lot"
          >
            <p-checkbox editor formControlName="lotTrackingRequired" [binary]="true" inputId="profile-lot" />
          </his-inventory-inline-edit>

          <his-inventory-inline-edit
            [label]="'items.form.expiryTrackingLabel' | translate"
            [display]="yesNo(itemRecord().expiryTrackingRequired)"
            controlId="profile-expiry"
          >
            <p-checkbox editor formControlName="expiryTrackingRequired" [binary]="true" inputId="profile-expiry" />
          </his-inventory-inline-edit>

          <his-inventory-inline-edit
            [label]="'items.form.serialTrackingLabel' | translate"
            [display]="yesNo(itemRecord().serialTrackingRequired)"
            controlId="profile-serial"
          >
            <p-checkbox editor formControlName="serialTrackingRequired" [binary]="true" inputId="profile-serial" />
          </his-inventory-inline-edit>
        </div>
      </his-inventory-edit-section>
    </div>
  `,
  styleUrl: './item-profile-tab.component.scss',
})
export class ItemProfileTabComponent {
  private readonly formBuilder = inject(FormBuilder);
  private readonly itemService = inject(ItemService);
  private readonly translate = inject(TranslateService);
  private readonly languageService = inject(LanguageService);

  /**
   * The item as the page's single `/360` read returned it.
   *
   * Named `itemRecord` rather than `item`: PrimeNG's select wants its option templates named
   * `#item` and `#selectedItem`, and a template reference shadows a class member across the whole
   * template -- so a field named `item` here resolves to a `TemplateRef` rather than the signal.
   * `strictTemplates` catches it, but only once something reads it.
   */
  readonly itemRecord = input.required<Item>();

  /** Raised after a successful save so the page can re-read the item it is showing. */
  readonly saved = output<void>();

  private readonly identificationSection =
    viewChild.required<InventoryEditSectionComponent>('identificationSection');
  private readonly trackingSection = viewChild.required<InventoryEditSectionComponent>('trackingSection');

  protected readonly itemTypes = ITEM_TYPES;

  protected readonly categories = signal<ItemCategory[]>([]);
  protected readonly unitsOfMeasure = signal<UnitOfMeasure[]>([]);

  protected readonly savingIdentification = signal(false);
  protected readonly identificationError = signal<string | null>(null);
  protected readonly savingTracking = signal(false);
  protected readonly trackingError = signal<string | null>(null);

  protected readonly identification = this.formBuilder.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    arabicName: [''],
    description: [''],
    categoryId: ['', [Validators.required]],
    type: ITEM_TYPES[0],
    baseUomId: ['', [Validators.required]],
  });

  protected readonly tracking = this.formBuilder.nonNullable.group({
    lotTrackingRequired: [false],
    expiryTrackingRequired: [false],
    serialTrackingRequired: [false],
  });

  protected readonly categoryLabel = computed<string>(() => {
    const item = this.itemRecord();
    return this.languageService.language() === 'ar' && item.categoryArabicName
      ? item.categoryArabicName
      : item.categoryName;
  });

  protected readonly typeLabel = computed<string>(() => this.translate.instant(`itemType.${this.itemRecord().type}`));

  constructor() {
    // The item arrives from the parent and can change under us -- a save re-reads it -- so the
    // forms are refilled from it rather than seeded once.
    effect(() => {
      const item = this.itemRecord();

      this.identification.reset(
        {
          name: item.name,
          arabicName: item.arabicName ?? '',
          description: item.description ?? '',
          categoryId: item.categoryId,
          type: item.type,
          baseUomId: item.baseUomId,
        },
        { emitEvent: false },
      );

      this.tracking.reset(
        {
          lotTrackingRequired: item.lotTrackingRequired,
          expiryTrackingRequired: item.expiryTrackingRequired,
          serialTrackingRequired: item.serialTrackingRequired,
        },
        { emitEvent: false },
      );
    });

    this.itemService.listCategories().subscribe((categories) => this.categories.set(categories));
    this.itemService.listUnitsOfMeasure().subscribe((units) => this.unitsOfMeasure.set(units));
  }

  /** Picks the Arabic name in Arabic mode, falling back to the English one. */
  protected localizedName(entity: { name: string; arabicName?: string | null }): string {
    return this.languageService.language() === 'ar' && entity.arabicName ? entity.arabicName : entity.name;
  }

  protected yesNo(value: boolean): string {
    return this.translate.instant(value ? 'common.yes' : 'common.no');
  }

  protected saveIdentification(): void {
    const { name, arabicName, description, categoryId, type, baseUomId } = this.identification.getRawValue();

    this.commit(
      {
        name,
        arabicName: arabicName || null,
        description: description || null,
        categoryId,
        type,
        baseUomId,
      },
      this.savingIdentification,
      this.identificationError,
      this.identificationSection(),
    );
  }

  protected saveTracking(): void {
    this.commit(this.tracking.getRawValue(), this.savingTracking, this.trackingError, this.trackingSection());
  }

  /**
   * Lays one section's values over the item as last read and calls the existing endpoint.
   *
   * Every field this tab does not show travels unchanged, which is the whole point --
   * `manufacturerId` in particular, which the old form sent as a hardcoded `null` and so wiped on
   * every edit.
   */
  private commit(
    changes: Partial<ReturnType<typeof toUpdateItemRequest>>,
    saving: { set: (value: boolean) => void },
    error: { set: (value: string | null) => void },
    section: InventoryEditSectionComponent,
  ): void {
    saving.set(true);
    error.set(null);

    this.itemService.update(withSectionChanges(toUpdateItemRequest(this.itemRecord()), changes)).subscribe({
      next: () => {
        saving.set(false);
        section.editCompleted();
        this.saved.emit();
      },
      error: () => {
        saving.set(false);
        error.set(this.translate.instant('items.form.saveError'));
      },
    });
  }
}
