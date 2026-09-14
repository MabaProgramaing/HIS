import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, computed, effect, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { TranslateService } from '@ngx-translate/core';
import { Subject, catchError, debounceTime, distinctUntilChanged, of, switchMap } from 'rxjs';
import { PaletteCommand, PaletteGroup, PaletteHit, PaletteRecent } from './command-palette.models';
import { CommandPaletteService } from './command-palette.service';

/** One selectable row, whichever section it came from. */
export type PaletteRow =
  | { kind: 'command'; id: string; command: PaletteCommand }
  | { kind: 'recent'; id: string; recent: PaletteRecent }
  | { kind: 'hit'; id: string; hit: PaletteHit };

export interface PaletteSection {
  key: 'commands' | 'recent' | string;
  labelKey: string;
  fallback: string;
  rows: PaletteRow[];
}

/** How many characters before the server is asked. */
export const PALETTE_MIN_QUERY = 2;

/** What typed text has to match on a command: its label, its key or one of its keywords. */
export function commandMatches(command: PaletteCommand, label: string, query: string): boolean {
  if (!query) {
    return true;
  }
  const q = query.toLowerCase();
  return (
    label.toLowerCase().includes(q) ||
    command.id.toLowerCase().includes(q) ||
    (command.keywords ?? []).some((k) => k.toLowerCase().includes(q))
  );
}

/**
 * The command palette (HIS-063): Ctrl/⌘+K anywhere in the shell, or the search button, opens one
 * box that finds records across the module and runs commands. One tab stop -- the input -- with
 * the list driven by aria-activedescendant, so a screen reader hears the active row without focus
 * ever leaving the box; arrows move, Enter opens, Escape closes. Sections read commands, recent,
 * then results by kind; an empty query shows commands and recents only.
 */
@Component({
  selector: 'gl-command-palette',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown)': 'onDocumentKeydown($event)' },
  template: `
    @if (palette.isOpen()) {
      <div class="gl-palette__backdrop" (click)="palette.close()" aria-hidden="true"></div>
      <div class="gl-palette" role="dialog" aria-modal="true" [attr.aria-label]="t('palette.title', 'Search and commands')">
        <div class="gl-palette__box">
          <div class="gl-palette__input-row">
            <i class="pi pi-search gl-palette__icon" aria-hidden="true"></i>
            <input
              #input
              class="gl-palette__input"
              type="text"
              role="combobox"
              aria-autocomplete="list"
              aria-haspopup="listbox"
              aria-controls="gl-palette-list"
              [attr.aria-expanded]="rows().length > 0"
              [attr.aria-activedescendant]="activeId()"
              [attr.placeholder]="t('palette.placeholder', 'Search items, lots, orders, patients… or type a command')"
              [value]="query()"
              (input)="onInput($event)"
              (keydown)="onInputKeydown($event)"
              autocomplete="off"
              spellcheck="false"
            />
            @if (searching()) {
              <i class="pi pi-spin pi-spinner gl-palette__icon" aria-hidden="true"></i>
            }
            <kbd class="gl-palette__kbd" aria-hidden="true">Esc</kbd>
          </div>

          <div class="gl-palette__list" id="gl-palette-list" role="listbox" [attr.aria-label]="t('palette.results', 'Results')">
            @for (section of sections(); track section.key) {
              <div class="gl-palette__section" role="group" [attr.aria-label]="t(section.labelKey, section.fallback)">
                <div class="gl-palette__section-title" aria-hidden="true">{{ t(section.labelKey, section.fallback) }}</div>
                @for (row of section.rows; track row.id) {
                  <div
                    class="gl-palette__row"
                    [class.gl-palette__row--active]="row.id === activeId()"
                    role="option"
                    [id]="row.id"
                    [attr.aria-selected]="row.id === activeId()"
                    tabindex="-1"
                    (mousemove)="activeIndex.set(indexOf(row))"
                    (click)="select(row)"
                    (keydown.enter)="select(row)"
                  >
                    @switch (row.kind) {
                      @case ('command') {
                        <i class="pi {{ row.command.icon ?? 'pi-bolt' }} gl-palette__row-icon" aria-hidden="true"></i>
                        <span class="gl-palette__row-title">{{ commandLabel(row.command) }}</span>
                      }
                      @case ('recent') {
                        <i class="pi pi-history gl-palette__row-icon" aria-hidden="true"></i>
                        <span class="gl-palette__row-title">{{ row.recent.title }}</span>
                        @if (row.recent.subtitle) {
                          <span class="gl-palette__row-subtitle">{{ row.recent.subtitle }}</span>
                        }
                      }
                      @case ('hit') {
                        <i class="pi {{ iconFor(row.hit.type) }} gl-palette__row-icon" aria-hidden="true"></i>
                        <span class="gl-palette__row-title">{{ row.hit.title }}</span>
                        @if (row.hit.subtitle) {
                          <span class="gl-palette__row-subtitle">{{ row.hit.subtitle }}</span>
                        }
                        @if (palette.toAppRoute(row.hit.route) === null) {
                          <i class="pi pi-external-link gl-palette__row-external" aria-hidden="true"></i>
                        }
                      }
                    }
                  </div>
                }
              </div>
            } @empty {
              <p class="gl-palette__empty">
                {{ query().length >= minQuery && !searching() ? t('palette.noResults', 'Nothing found') : t('palette.hint', 'Type to search, or pick a command') }}
              </p>
            }
          </div>

          <footer class="gl-palette__footer" aria-hidden="true">
            <span><kbd class="gl-palette__kbd">↑</kbd><kbd class="gl-palette__kbd">↓</kbd> {{ t('palette.navigate', 'navigate') }}</span>
            <span><kbd class="gl-palette__kbd">↵</kbd> {{ t('palette.open', 'open') }}</span>
            <span><kbd class="gl-palette__kbd">Ctrl</kbd>+<kbd class="gl-palette__kbd">K</kbd> {{ t('palette.toggle', 'toggle') }}</span>
          </footer>
        </div>
      </div>
    }
  `,
  styleUrl: './command-palette.component.scss',
})
export class CommandPaletteComponent {
  protected readonly palette = inject(CommandPaletteService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly minQuery = PALETTE_MIN_QUERY;
  protected readonly query = signal('');
  protected readonly searching = signal(false);
  protected readonly groups = signal<PaletteGroup[]>([]);
  protected readonly activeIndex = signal(0);

  private readonly input = viewChild<ElementRef<HTMLInputElement>>('input');
  private readonly queries = new Subject<string>();

  protected readonly sections = computed<PaletteSection[]>(() => {
    const query = this.query().trim();
    const sections: PaletteSection[] = [];

    const commands = this.palette
      .commands()
      .filter((c) => commandMatches(c, this.commandLabel(c), query))
      .map<PaletteRow>((c) => ({ kind: 'command', id: `gl-palette-command-${c.id}`, command: c }));
    if (commands.length) {
      sections.push({ key: 'commands', labelKey: 'palette.commands', fallback: 'Commands', rows: commands });
    }

    if (!query) {
      const recent = this.palette.recent().map<PaletteRow>((r) => ({ kind: 'recent', id: `gl-palette-recent-${r.type}-${r.id}`, recent: r }));
      if (recent.length) {
        sections.push({ key: 'recent', labelKey: 'palette.recent', fallback: 'Recent', rows: recent });
      }
    }

    for (const group of this.groups()) {
      sections.push({
        key: `hits-${group.type}`,
        labelKey: `palette.types.${group.type}`,
        fallback: group.type.replace(/-/g, ' '),
        rows: group.hits.map<PaletteRow>((h) => ({ kind: 'hit', id: `gl-palette-hit-${h.type}-${h.id}`, hit: h })),
      });
    }

    return sections;
  });

  protected readonly rows = computed<PaletteRow[]>(() => this.sections().flatMap((s) => s.rows));

  protected readonly activeId = computed(() => this.rows()[this.activeIndex()]?.id ?? null);

  constructor() {
    this.queries
      .pipe(
        debounceTime(200),
        distinctUntilChanged(),
        switchMap((q) => {
          if (q.length < PALETTE_MIN_QUERY) {
            this.searching.set(false);
            return of(null);
          }
          this.searching.set(true);
          return this.palette.search(q).pipe(catchError(() => of({ query: q, module: null, groups: [] })));
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        this.searching.set(false);
        this.groups.set(result?.groups ?? []);
        this.activeIndex.set(0);
      });

    // Opening resets the box and lands focus in it; the active row starts at the top.
    toObservable(this.palette.isOpen)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((open) => {
        if (open) {
          this.query.set('');
          this.groups.set([]);
          this.activeIndex.set(0);
          queueMicrotask(() => this.input()?.nativeElement.focus());
        }
      });

    // Keep the active row inside the list bounds as results come and go.
    effect(() => {
      const count = this.rows().length;
      if (this.activeIndex() >= count) {
        this.activeIndex.set(Math.max(0, count - 1));
      }
    });
  }

  /** Translated through the host app's catalog, with the English fallback when a key is absent. */
  protected t(key: string, fallback: string): string {
    this.translate.currentLang();
    const translated = this.translate.instant(key);
    return translated === key ? fallback : translated;
  }

  protected commandLabel(command: PaletteCommand): string {
    return command.labelKey ? this.t(command.labelKey, command.label) : command.label;
  }

  protected iconFor(type: string): string {
    switch (type) {
      case 'item':
        return 'pi-box';
      case 'lot':
        return 'pi-tag';
      case 'purchase-order':
        return 'pi-shopping-cart';
      case 'goods-receipt':
        return 'pi-inbox';
      case 'supplier':
        return 'pi-truck';
      case 'medication':
        return 'pi-heart';
      case 'pharmacy-order':
        return 'pi-list-check';
      case 'patient':
        return 'pi-user';
      default:
        return 'pi-file';
    }
  }

  protected indexOf(row: PaletteRow): number {
    return this.rows().findIndex((r) => r.id === row.id);
  }

  protected onInput(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.query.set(value);
    this.activeIndex.set(0);
    this.queries.next(value.trim());
  }

  protected onDocumentKeydown(event: KeyboardEvent): void {
    if ((event.ctrlKey || event.metaKey) && !event.altKey && event.key.toLowerCase() === 'k') {
      event.preventDefault();
      this.palette.toggle();
      return;
    }
    if (event.key === 'Escape' && this.palette.isOpen()) {
      event.preventDefault();
      this.palette.close();
    }
  }

  protected onInputKeydown(event: KeyboardEvent): void {
    const count = this.rows().length;
    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault();
        if (count) {
          this.activeIndex.set((this.activeIndex() + 1) % count);
        }
        break;
      case 'ArrowUp':
        event.preventDefault();
        if (count) {
          this.activeIndex.set((this.activeIndex() - 1 + count) % count);
        }
        break;
      case 'Home':
        event.preventDefault();
        this.activeIndex.set(0);
        break;
      case 'End':
        event.preventDefault();
        this.activeIndex.set(Math.max(0, count - 1));
        break;
      case 'Enter': {
        event.preventDefault();
        const row = this.rows()[this.activeIndex()];
        if (row) {
          this.select(row);
        }
        break;
      }
      default:
        return;
    }
  }

  protected select(row: PaletteRow): void {
    switch (row.kind) {
      case 'command':
        this.palette.runCommand(row.command);
        break;
      case 'recent':
        this.palette.openHit({ ...row.recent, score: 0 });
        break;
      case 'hit':
        this.palette.openHit(row.hit);
        break;
    }
  }
}
