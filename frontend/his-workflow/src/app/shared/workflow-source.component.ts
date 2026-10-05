import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { KNOWN_SOURCE_TYPES, sourceLink } from './source-link';

/**
 * A workflow's source record as people read it -- "HR · Leave request" -- with a link into the owning
 * module, in place of the raw `module/EntityType/guid` triple. The id stays visible (shortened, full
 * value on hover) because support staff quote it.
 */
@Component({
  selector: 'his-workflow-source',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  template: `
    <span class="workflow-source">
      <span>{{ 'enums.module.' + module() | translate }} · {{ typeLabelKey() | translate }}</span>
      <span class="workflow-source__id" [title]="entityId()">#{{ shortId() }}</span>
      @if (link(); as link) {
        <a class="workflow-source__link" [href]="link.href">
          {{ (link.isRecord ? 'source.openRecord' : 'source.openList') | translate }}
        </a>
      }
    </span>
  `,
})
export class WorkflowSourceComponent {
  readonly module = input.required<string>();
  readonly entityType = input.required<string>();
  readonly entityId = input.required<string>();

  protected readonly link = computed(() => sourceLink(this.module(), this.entityType(), this.entityId()));

  // An unknown type shows its raw name: the translate pipe returns a missing key unchanged.
  protected readonly typeLabelKey = computed(() =>
    KNOWN_SOURCE_TYPES.includes(this.entityType()) ? 'sourceTypes.' + this.entityType() : this.entityType());

  protected readonly shortId = computed(() => this.entityId().slice(0, 8));
}
