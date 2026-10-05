import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { AnatomicalAnnotation } from '../../anatomical-annotations/anatomical-annotation.models';
import {
  ANTERIOR_DETAIL_PATHS,
  ANTERIOR_REGIONS,
  BODY_MAP_VIEWBOX,
  BodyRegion,
  POSTERIOR_BACK_SILHOUETTE,
  POSTERIOR_DETAIL_PATHS,
  POSTERIOR_REGIONS,
} from './body-map.models';

/**
 * Interactive body map (Master EMR Spec §12-16): a realistic human silhouette split into
 * clickable anatomical regions. Clicking a region emits the matching AnatomicalStructure code +
 * laterality so the host can open a pre-scoped finding form -- this component never writes
 * clinical data itself.
 */
@Component({
  selector: 'his-emr-body-map',
  imports: [TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg [attr.viewBox]="viewBox" class="body-map" role="img" [attr.aria-label]="'emr.s.interactiveBodyMap' | translate">
      @if (view === 'PosteriorBody') {
        <path [attr.d]="backSilhouette" class="body-map__silhouette" />
      }

      @for (region of regions; track region.code + region.laterality) {
        <path
          [attr.d]="region.path"
          class="body-map__region"
          [class.body-map__region--has-findings]="hasFindings(region)"
          [class.body-map__region--selected]="isSelected(region)"
          [class.body-map__region--read-only]="readOnly"
          (click)="select(region, $event)"
        >
          <title>{{ region.label }}</title>
        </path>
      }

      @for (detail of details; track detail) {
        <path [attr.d]="detail" class="body-map__detail" />
      }

      @for (annotation of annotations; track annotation.id) {
        <circle
          [attr.cx]="annotation.coordinateX * viewBoxWidth"
          [attr.cy]="annotation.coordinateY * viewBoxHeight"
          r="4"
          class="body-map__marker"
        />
      }
    </svg>
  `,
})
export class BodyMapComponent {
  @Input({ required: true }) view: 'AnteriorBody' | 'PosteriorBody' = 'AnteriorBody';
  @Input() annotations: AnatomicalAnnotation[] = [];
  @Input() findingStructureCodes: Set<string> = new Set();
  @Input() selectedRegion: BodyRegion | null = null;

  /**
   * Renders the map as a picture rather than a control: no hover, no pointer, no selection emitted.
   * The summary shows where a patient's findings are; documenting one belongs on the map tab.
   */
  @Input() readOnly = false;

  @Output() regionSelected = new EventEmitter<BodyRegion>();

  /** Where in the view the region was clicked, normalized to 0..1, for placing an annotation marker. */
  @Output() pointSelected = new EventEmitter<{ x: number; y: number }>();

  protected readonly viewBox = BODY_MAP_VIEWBOX;
  protected readonly viewBoxWidth = 240;
  protected readonly viewBoxHeight = 520;
  protected readonly backSilhouette = POSTERIOR_BACK_SILHOUETTE;

  protected get regions(): BodyRegion[] {
    return this.view === 'AnteriorBody' ? ANTERIOR_REGIONS : POSTERIOR_REGIONS;
  }

  protected get details(): string[] {
    return this.view === 'AnteriorBody' ? ANTERIOR_DETAIL_PATHS : POSTERIOR_DETAIL_PATHS;
  }

  protected select(region: BodyRegion, event?: MouseEvent): void {
    if (this.readOnly) {
      return;
    }

    this.regionSelected.emit(region);

    const svg = (event?.target as SVGGraphicsElement | null)?.ownerSVGElement;
    const matrix = svg?.getScreenCTM();
    if (event && svg && matrix) {
      const point = new DOMPoint(event.clientX, event.clientY).matrixTransform(matrix.inverse());
      this.pointSelected.emit({
        x: Math.min(1, Math.max(0, point.x / this.viewBoxWidth)),
        y: Math.min(1, Math.max(0, point.y / this.viewBoxHeight)),
      });
    }
  }

  protected hasFindings(region: BodyRegion): boolean {
    return this.findingStructureCodes.has(region.code);
  }

  protected isSelected(region: BodyRegion): boolean {
    return this.selectedRegion?.code === region.code && this.selectedRegion?.laterality === region.laterality;
  }
}
