import { ChangeDetectionStrategy, Component, input, model, output, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { BODY_VIEWS, BodyView, PainSite, PHYSIO_IMAGES } from './physio-assessment.models';

/**
 * SOCRATE "Site": the source document's body diagram (anterior, posterior and lateral views). A click places a
 * circle over the painful location; a circle can be dragged, resized and removed, and any number can be placed.
 * Positions are fractions of the view's width and height and the radius a fraction of its height (the three views
 * share one height), so a circle keeps its place and size at any screen size.
 */
@Component({
  selector: 'his-emr-pain-site-diagram',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  template: `
    <div class="psd">
      <p class="psd__hint">{{ 'emr.pa.siteHint' | translate }}</p>
      <div class="psd__views">
        @for (view of views; track view) {
          <figure class="psd__view">
            <div class="psd__canvas" (pointerdown)="place($event, view)">
              <img class="psd__image" [src]="images[view]" [alt]="'emr.pa.view.' + view | translate" draggable="false" />
              @for (site of sites(); track $index; let i = $index) {
                @if (site.view === view) {
                  <button
                    type="button"
                    class="psd__circle"
                    [class.psd__circle--selected]="selected() === i"
                    [style.left.%]="site.x * 100"
                    [style.top.%]="site.y * 100"
                    [style.height.%]="site.radius * 200"
                    [attr.aria-label]="'emr.pa.painN' | translate: { n: i + 1 }"
                    (pointerdown)="grab($event, i)"
                  >
                    <span class="psd__number">{{ i + 1 }}</span>
                  </button>
                }
              }
            </div>
            <figcaption>{{ 'emr.pa.view.' + view | translate }}</figcaption>
          </figure>
        }
      </div>

      @if (selected() !== null && sites()[selected()!]; as site) {
        <div class="psd__controls">
          <strong>{{ 'emr.pa.painN' | translate: { n: selected()! + 1 } }}</strong>
          <label class="psd__size">
            {{ 'emr.pa.circleSize' | translate }}
            <input type="range" min="0.02" max="0.3" step="0.005" [value]="site.radius" (input)="resize($any($event.target).valueAsNumber)" />
          </label>
          <button type="button" class="psd__remove" (click)="remove(selected()!)">
            <i class="pi pi-trash" aria-hidden="true"></i>
            {{ 'emr.pa.removeCircle' | translate }}
          </button>
        </div>
      }
    </div>
  `,
  styleUrl: './pain-site-diagram.component.scss',
})
export class PainSiteDiagramComponent {
  readonly sites = model.required<PainSite[]>();
  readonly create = input.required<(view: BodyView, x: number, y: number) => PainSite>();
  readonly removed = output<number>();

  protected readonly views = BODY_VIEWS;
  protected readonly images = PHYSIO_IMAGES.views;
  protected readonly selected = signal<number | null>(null);

  /** A press on the drawing, not on a circle, places a new circle there. */
  protected place(event: PointerEvent, view: BodyView): void {
    if ((event.target as HTMLElement).closest('.psd__circle')) {
      return;
    }

    const { x, y } = this.fraction(event, event.currentTarget as HTMLElement);
    this.sites.set([...this.sites(), this.create()(view, x, y)]);
    this.selected.set(this.sites().length - 1);
  }

  /** Selects a circle and lets it be dragged across its view. */
  protected grab(event: PointerEvent, index: number): void {
    event.preventDefault();
    this.selected.set(index);

    const canvas = (event.currentTarget as HTMLElement).parentElement as HTMLElement;
    const move = (e: PointerEvent): void => {
      const { x, y } = this.fraction(e, canvas);
      this.update(index, { x, y });
    };
    const stop = (): void => {
      window.removeEventListener('pointermove', move);
      window.removeEventListener('pointerup', stop);
    };

    window.addEventListener('pointermove', move);
    window.addEventListener('pointerup', stop);
  }

  protected resize(radius: number): void {
    const index = this.selected();
    if (index !== null && Number.isFinite(radius)) {
      this.update(index, { radius });
    }
  }

  protected remove(index: number): void {
    this.sites.set(this.sites().filter((_, i) => i !== index));
    this.selected.set(null);
    this.removed.emit(index);
  }

  private update(index: number, change: Partial<PainSite>): void {
    this.sites.set(this.sites().map((site, i) => (i === index ? { ...site, ...change } : site)));
  }

  private fraction(event: PointerEvent, canvas: HTMLElement): { x: number; y: number } {
    const box = canvas.getBoundingClientRect();
    const clamp = (value: number): number => Math.min(1, Math.max(0, value));
    return { x: clamp((event.clientX - box.left) / box.width), y: clamp((event.clientY - box.top) / box.height) };
  }
}
