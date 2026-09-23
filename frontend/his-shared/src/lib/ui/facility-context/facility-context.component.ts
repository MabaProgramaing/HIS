import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { catchError, of } from 'rxjs';
import { MfaService } from '../../auth/mfa.service';
import { LanguageService } from '../../services/language/language.service';
import { FacilityContextService } from '../../services/facility-context/facility-context.service';

/**
 * Where a cross-facility user says which site they are working in. One control in the module
 * shell, and every list, report and badge follows it (see FacilityContextService).
 *
 * Two faces: a select with "all" plus every active facility for a user who may look across sites;
 * a static chip naming their own facility for a user who may not -- they have no choice to make,
 * and a disabled select would read as a choice that was taken away rather than one that never
 * existed. Labels come in as inputs because the catalogue lives in each app, like gl-module-nav.
 */
@Component({
  selector: 'gl-facility-context',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [SelectModule, FormsModule],
  template: `
    @if (context.canChoose()) {
      <div class="gl-facility-context">
        <label class="gl-facility-context__label" [for]="id">{{ label() }}</label>
        <p-select
          [inputId]="id"
          styleClass="gl-facility-context__select"
          [options]="options()"
          optionLabel="label"
          optionValue="value"
          [ngModel]="context.facilityId()"
          (ngModelChange)="context.setFacility($event)"
          [filter]="options().length > 8"
          filterBy="label"
          size="small"
          fluid
        />
      </div>
    } @else if (homeFacilityName(); as name) {
      <div class="gl-facility-context gl-facility-context--scoped" [title]="scopedLabel()">
        <span class="gl-facility-context__label">{{ scopedLabel() }}</span>
        <span class="gl-facility-context__chip">{{ name }}</span>
      </div>
    }
  `,
  styleUrl: './facility-context.component.scss',
})
export class FacilityContextComponent {
  private static nextId = 0;

  protected readonly context = inject(FacilityContextService);
  private readonly mfaService = inject(MfaService);
  private readonly language = inject(LanguageService);

  protected readonly id = `gl-facility-context-${FacilityContextComponent.nextId++}`;

  /** Label above the selector, e.g. "Facility". */
  readonly label = input('Facility');
  /** The "every facility" option, e.g. "All facilities". */
  readonly allLabel = input('All facilities');
  /** Label beside the chip a restricted user sees, e.g. "Your facility". */
  readonly scopedLabel = input('Your facility');

  private readonly facilities = toSignal(this.context.facilities(), { initialValue: [] });

  /** Only asked for when there is a chip to show; a chooser never needs it. */
  private readonly profile = toSignal(
    this.context.canChoose() ? of(null) : this.mfaService.getMyProfile().pipe(catchError(() => of(null))),
    { initialValue: null },
  );

  protected readonly options = computed(() => {
    const arabic = this.language.language() === 'ar';
    const named = this.facilities().map((f) => ({ value: f.id, label: (arabic && f.arabicName) || f.name }));
    return [{ value: null as string | null, label: this.allLabel() }, ...named];
  });

  protected readonly homeFacilityName = computed(() => {
    const profile = this.profile();

    if (!profile?.facilityId) {
      return null;
    }

    return (this.language.language() === 'ar' && profile.facilityArabicName) || profile.facilityName;
  });

  /** Exposed for the spec: whether the current user is shown a chooser rather than a chip. */
  readonly choosing = signal(this.context.canChoose()).asReadonly();
}
