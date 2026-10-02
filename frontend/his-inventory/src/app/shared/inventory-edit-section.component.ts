import { ChangeDetectionStrategy, Component, computed, effect, inject, input, model, output, signal } from '@angular/core';
import { FormGroup } from '@angular/forms';
import { PermissionService } from '@greenland/his-shared';
import { merge } from 'rxjs';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';

/**
 * Builds the body an existing whole-object `PUT` expects out of the record as last read plus the
 * changes from one section.
 *
 * This is what makes section-at-a-time editing possible *without* touching the API. The item
 * endpoint takes the whole item (`PUT /inventory/items/{id}`), so saving one section still has to
 * send every field -- the untouched ones exactly as they were read. Doing that by hand in each save
 * handler is how a section save quietly blanks a field it does not render.
 */
export function withSectionChanges<T extends object>(current: T, section: Partial<T>): T {
  return { ...current, ...section };
}

/**
 * One independently-saveable block of a form: a title, a read view, and an Edit → Save/Cancel
 * cycle that commits that block alone.
 *
 * Why sections rather than one form with one submit: the item form is 698 lines across nine
 * sections behind a single Save, so changing a storage temperature means submitting the carton
 * packaging, the unit conversions and the identifiers along with it. Inside a tabbed workspace a
 * single page-level submit is worse still -- the button belongs to whichever tab is open, and the
 * user cannot tell what it is about to send.
 *
 * Three decisions are deliberate:
 *
 * - **Save is section-scoped, the request is not.** The section hands back its own values and the
 *   page merges them over the record it last read (see `withSectionChanges`) and calls the existing
 *   endpoint. No new PATCH route, no per-field autosave, no new audit granularity.
 * - **Cancel restores, it does not just close.** Leaving edit mode resets the group to the snapshot
 *   taken when editing began, so an abandoned edit cannot be saved later by a different section.
 * - **No write permission means no Edit button**, not a button that fails. The server re-checks
 *   anyway; this only saves the user a pointless round trip.
 */
@Component({
  selector: 'his-inventory-edit-section',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule, MessageModule, TranslatePipe],
  template: `
    <section class="inventory-edit-section" [attr.aria-label]="title()">
      <header class="inventory-edit-section__head">
        <h2 class="inventory-section-title">{{ title() }}</h2>

        <div class="inventory-edit-section__actions">
          @if (editing()) {
            <p-button
              size="small"
              severity="secondary"
              [text]="true"
              [disabled]="saving()"
              [label]="'common.cancel' | translate"
              (onClick)="cancel()"
            />
            <p-button
              size="small"
              icon="pi pi-check"
              [loading]="saving()"
              [disabled]="!canSave()"
              [label]="'common.save' | translate"
              (onClick)="requestSave()"
            />
          } @else if (canEdit()) {
            <p-button
              size="small"
              severity="secondary"
              icon="pi pi-pencil"
              [text]="true"
              [label]="'common.edit' | translate"
              (onClick)="beginEdit()"
            />
          }
        </div>
      </header>

      @if (error()) {
        <p-message severity="error" [closable]="false">{{ error() }}</p-message>
      }

      <div class="inventory-edit-section__body">
        <ng-content />
      </div>
    </section>
  `,
  styleUrl: './inventory-edit-section.component.scss',
})
export class InventoryEditSectionComponent {
  private readonly permissionService = inject(PermissionService);

  readonly title = input.required<string>();

  /**
   * The section's own form group -- a slice of the page's form, not the whole thing. Validity and
   * dirtiness are read off it to decide whether Save is worth offering.
   */
  readonly form = input.required<FormGroup>();

  /** The permission needed to edit this section; omitted means anyone who reached the page may. */
  readonly permission = input<string | undefined>(undefined);

  readonly saving = input(false);

  /** A failure from the last save, shown above the fields it belongs to rather than page-wide. */
  readonly error = input<string | null>(null);

  /** Two-way so a page can open a section itself -- a deep link to a field that needs fixing. */
  readonly editing = model(false);

  /** The page merges the section's values over the record it last read and calls the endpoint. */
  readonly save = output<void>();

  readonly cancelled = output<void>();

  /** The values as they were when editing began, so Cancel can put them back. */
  private readonly snapshot = signal<unknown>(null);

  /**
   * Bumped on every value or status change of the group.
   *
   * `FormGroup.dirty` and `.valid` are plain properties, not signals, so a `computed` over them
   * would be read once and never again -- Save would stay disabled however much the user typed.
   * Worse, the fields live in the *page's* view, so a keystroke there would not even mark this
   * OnPush component for check. Mirroring the group's own streams into a signal fixes both.
   */
  private readonly formRevision = signal(0);

  protected readonly canEdit = computed<boolean>(() => {
    const code = this.permission();
    return !code || this.permissionService.hasPermission(code);
  });

  /** Nothing to save when the section is untouched, invalid, or already in flight. */
  protected readonly canSave = computed<boolean>(() => {
    this.formRevision();

    const form = this.form();
    return !this.saving() && form.dirty && form.valid;
  });

  constructor() {
    effect((onCleanup) => {
      const form = this.form();
      const subscription = merge(form.valueChanges, form.statusChanges).subscribe(() =>
        this.formRevision.update((revision) => revision + 1),
      );

      onCleanup(() => subscription.unsubscribe());
    });
  }

  beginEdit(): void {
    if (!this.canEdit()) return;

    this.snapshot.set(this.form().getRawValue());
    this.editing.set(true);
  }

  cancel(): void {
    const snapshot = this.snapshot();

    if (snapshot !== null) {
      this.form().reset(snapshot);
    }

    this.form().markAsPristine();
    this.editing.set(false);
    this.cancelled.emit();
  }

  /** Called by the page once its save succeeds, to drop back to the read view. */
  editCompleted(): void {
    this.form().markAsPristine();
    this.editing.set(false);
  }

  protected requestSave(): void {
    if (!this.canSave()) return;

    this.save.emit();
  }
}
