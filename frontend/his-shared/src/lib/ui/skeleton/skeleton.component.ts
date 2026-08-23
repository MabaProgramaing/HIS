import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'gl-skeleton',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="gl-skeleton" [style.width]="width()" [style.height]="height()"></span>`,
  styleUrl: './skeleton.component.scss',
})
export class SkeletonComponent {
  readonly width = input('100%');
  readonly height = input('1rem');
}
