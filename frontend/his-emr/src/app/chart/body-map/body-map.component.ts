import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output } from '@angular/core';
import { AnatomicalAnnotation } from '../../anatomical-annotations/anatomical-annotation.models';
import { ANTERIOR_REGIONS, BODY_MAP_VIEWBOX, BodyRegion, POSTERIOR_REGIONS } from './body-map.models';

/**
 * v1 simplified interactive body map (Master EMR Spec §12-16, blueprint §6): schematic rounded
 * regions over a basic silhouette layout, not anatomically precise illustration. Clicking a
 * region emits the matching AnatomicalStructure code + laterality so the host can open a
 * pre-scoped finding form -- this component never writes clinical data itself.
 */
@Component({
  selector: 'his-emr-body-map',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg [attr.viewBox]="viewBox" class="body-map" role="img" aria-label="Interactive body map">
      @for (region of regions; track region.code + region.laterality) {
        <rect
          [attr.x]="region.x"
          [attr.y]="region.y"
          [attr.width]="region.width"
          [attr.height]="region.height"
          [attr.rx]="region.rx"
          class="body-map__region"
          [class.body-map__region--has-findings]="hasFindings(region)"
          [class.body-map__region--selected]="isSelected(region)"
          (click)="select(region)"
        >
          <title>{{ region.label }}</title>
        </rect>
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

  @Output() regionSelected = new EventEmitter<BodyRegion>();

  protected readonly viewBox = BODY_MAP_VIEWBOX;
  protected readonly viewBoxWidth = 240;
  protected readonly viewBoxHeight = 520;

  protected get regions(): BodyRegion[] {
    return this.view === 'AnteriorBody' ? ANTERIOR_REGIONS : POSTERIOR_REGIONS;
  }

  protected select(region: BodyRegion): void {
    this.regionSelected.emit(region);
  }

  protected hasFindings(region: BodyRegion): boolean {
    return this.findingStructureCodes.has(region.code);
  }

  protected isSelected(region: BodyRegion): boolean {
    return this.selectedRegion?.code === region.code && this.selectedRegion?.laterality === region.laterality;
  }
}
