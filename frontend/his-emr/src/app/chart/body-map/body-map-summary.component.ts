import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { SkeletonComponent } from '@greenland/his-shared';
import { AnatomicalFinding } from '../../anatomical-findings/anatomical-finding.models';
import { AnatomicalFindingService } from '../../anatomical-findings/anatomical-finding.service';
import { AnatomicalStructure } from '../../anatomical-structures/anatomical-structure.models';
import { AnatomicalStructureService } from '../../anatomical-structures/anatomical-structure.service';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { BodyMapComponent } from './body-map.component';

/**
 * The body map as it belongs on the summary: a picture of where this patient's problems are, and
 * nothing else. Read-only by construction -- no region is clickable and nothing here can record a
 * finding, because the summary answers "what is wrong with them" (spec §12), and a chart that lets
 * you document from a glance screen is how findings get recorded against the wrong region.
 *
 * Recording still lives in the Anatomical Map tab, one click away.
 */
@Component({
  selector: 'his-emr-body-map-summary',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, SkeletonComponent, BodyMapComponent, SectionCardComponent, StatusBadgeComponent, EmptyStateComponent],
  template: `
    <his-emr-section [heading]="'emr.s.bodyMap' | translate" [count]="findings().length">
      <button section-actions type="button" class="body-map-summary__view-all" (click)="openTab.emit('anatomicalMap')">
        {{ 'emr.s.viewAll' | translate }}
      </button>

      @if (loading()) {
        <gl-skeleton />
      } @else if (findings().length === 0) {
        <his-emr-empty [message]="'emr.s.noActiveFindings' | translate" />
      } @else {
        <div class="body-map-summary">
          <div class="body-map-summary__figure">
            <div class="body-map-summary__views" role="group" [attr.aria-label]="'emr.s.bodyMapView' | translate">
              <button
                type="button"
                class="body-map-summary__view"
                [class.body-map-summary__view--active]="view() === 'AnteriorBody'"
                [attr.aria-pressed]="view() === 'AnteriorBody'"
                (click)="view.set('AnteriorBody')"
              >
                {{ 'emr.s.anterior' | translate }}
              </button>
              <button
                type="button"
                class="body-map-summary__view"
                [class.body-map-summary__view--active]="view() === 'PosteriorBody'"
                [attr.aria-pressed]="view() === 'PosteriorBody'"
                (click)="view.set('PosteriorBody')"
              >
                {{ 'emr.s.posterior' | translate }}
              </button>
            </div>

            <his-emr-body-map
              [view]="view()"
              [findingStructureCodes]="findingStructureCodes()"
              [readOnly]="true"
            />
          </div>

          <ul class="body-map-summary__list">
            @for (finding of findings(); track finding.id) {
              <li class="body-map-summary__finding">
                <span class="body-map-summary__site">
                  {{ finding.anatomicalStructureName }}
                  @if (finding.laterality !== 'NotApplicable') {
                    <span class="body-map-summary__laterality">{{ finding.laterality }}</span>
                  }
                </span>
                <his-emr-status-badge [value]="finding.severity" kind="severity" />
                <span class="body-map-summary__meta">{{ finding.findingType }}</span>
              </li>
            }
          </ul>
        </div>
      }
    </his-emr-section>
  `,
})
export class BodyMapSummaryComponent implements OnInit {
  readonly patientId = input.required<string>();
  readonly openTab = output<string>();

  private readonly findingService = inject(AnatomicalFindingService);
  private readonly structureService = inject(AnatomicalStructureService);

  protected readonly view = signal<'AnteriorBody' | 'PosteriorBody'>('AnteriorBody');
  protected readonly findings = signal<AnatomicalFinding[]>([]);
  protected readonly loading = signal(true);

  private readonly structures = signal<AnatomicalStructure[]>([]);

  /**
   * The map shades a region by structure *code*, while a finding names a structure *id*, so the
   * catalog is the join between them -- the same mapping the full anatomical map tab uses.
   */
  protected readonly findingStructureCodes = computed(() => {
    const codeById = new Map(this.structures().map((structure) => [structure.id, structure.code]));

    return new Set(
      this.findings()
        .map((finding) => codeById.get(finding.anatomicalStructureId))
        .filter((code): code is string => code !== undefined),
    );
  });

  ngOnInit(): void {
    this.structureService.list().subscribe({
      next: (structures) => this.structures.set(structures),
      error: () => this.structures.set([]),
    });

    // Active findings only: a resolved fracture shading the leg would say the patient still has one.
    this.findingService.listForPatient(this.patientId(), null, 'Active').subscribe({
      next: (findings) => {
        this.findings.set(findings);
        this.loading.set(false);
      },
      error: () => {
        this.findings.set([]);
        this.loading.set(false);
      },
    });
  }
}
