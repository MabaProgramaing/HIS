import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output } from '@angular/core';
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
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg [attr.viewBox]="viewBox" class="body-map" role="img" aria-label="Interactive body map">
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
          (click)="select(region)"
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

  protected select(region: BodyRegion): void {
    if (this.readOnly) {
      return;
    }

    this.regionSelected.emit(region);
  }

  protected hasFindings(region: BodyRegion): boolean {
    return this.findingStructureCodes.has(region.code);
  }

  protected isSelected(region: BodyRegion): boolean {
    return this.selectedRegion?.code === region.code && this.selectedRegion?.laterality === region.laterality;
  }
}
