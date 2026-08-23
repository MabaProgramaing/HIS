import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { SkeletonModule } from 'primeng/skeleton';

/** Thin wrapper over PrimeNG's p-skeleton -- keeps the gl-skeleton selector/API every page already uses. */
@Component({
  selector: 'gl-skeleton',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [SkeletonModule],
  template: `<p-skeleton [width]="width()" [height]="height()" />`,
})
export class SkeletonComponent {
  readonly width = input('100%');
  readonly height = input('1rem');
}
