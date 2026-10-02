import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { AnatomicalFinding } from '../../anatomical-findings/anatomical-finding.models';
import { AnatomicalFindingService } from '../../anatomical-findings/anatomical-finding.service';
import { AnatomicalStructureService } from '../../anatomical-structures/anatomical-structure.service';
import { BodyView, markersFor, preferredView } from './body-sites';

/**
 * Profile card: the patient's current injury on the body silhouette, with what was recorded about
 * it at intake -- type, pain, swelling, range of motion and the clinician's description (Figma
 * "Current Injury & Body Map"). Read-only: findings are recorded from the visit or the Body Map tab.
 *
 * "Current" is the newest active finding, preferring one on the open encounter; when there are
 * more, they are offered as chips so none is hidden behind the first.
 */
@Component({
  selector: 'his-emr-injury-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  templateUrl: './injury-card.component.html',
  styleUrl: './injury-card.component.scss',
})
export class InjuryCardComponent implements OnInit {
  readonly patientId = input.required<string>();
  readonly encounterId = input<string | null>(null);
  readonly openTab = output<string>();

  private readonly findingService = inject(AnatomicalFindingService);
  private readonly structureService = inject(AnatomicalStructureService);

  protected readonly loading = signal(true);
  protected readonly findings = signal<AnatomicalFinding[]>([]);
  private readonly codeById = signal(new Map<string, string>());
  private readonly selectedId = signal<string | null>(null);
  private readonly chosenView = signal<BodyView | null>(null);

  protected readonly current = computed(() => {
    const findings = this.findings();
    return (
      findings.find((finding) => finding.id === this.selectedId()) ??
      findings[0] ??
      null
    );
  });

  protected readonly currentId = computed(() => this.current()?.id ?? null);

  protected readonly code = computed(() => {
    const finding = this.current();
    return finding
      ? (this.codeById().get(finding.anatomicalStructureId) ?? null)
      : null;
  });

  protected readonly view = computed<BodyView>(
    () => this.chosenView() ?? preferredView(this.code()),
  );

  protected readonly markers = computed(() => {
    const finding = this.current();
    return finding
      ? markersFor(this.code(), finding.laterality, this.view())
      : [];
  });

  protected readonly sideLetter = computed(() => {
    const side = this.current()?.laterality;
    return side === 'Left'
      ? 'L'
      : side === 'Right'
        ? 'R'
        : side === 'Bilateral'
          ? 'B'
          : null;
  });

  protected readonly painPercent = computed(
    () => ((this.current()?.painScore ?? 0) / 10) * 100,
  );

  ngOnInit(): void {
    this.structureService.list().subscribe({
      next: (structures) =>
        this.codeById.set(
          new Map(
            structures.map((structure) => [structure.id, structure.code]),
          ),
        ),
      error: () => this.codeById.set(new Map()),
    });

    this.findingService
      .listForPatient(this.patientId(), null, 'Active')
      .subscribe({
        next: (findings) => {
          const encounterId = this.encounterId();
          this.findings.set(
            [...findings].sort(
              (a, b) =>
                Number(b.encounterId === encounterId && encounterId !== null) -
                  Number(
                    a.encounterId === encounterId && encounterId !== null,
                  ) || b.createdAt.localeCompare(a.createdAt),
            ),
          );
          this.loading.set(false);
        },
        error: () => {
          this.findings.set([]);
          this.loading.set(false);
        },
      });
  }

  protected select(id: string): void {
    this.selectedId.set(id);
    this.chosenView.set(null);
  }

  protected setView(view: BodyView): void {
    this.chosenView.set(view);
  }

  protected sideKey(finding: AnatomicalFinding): string | null {
    switch (finding.laterality) {
      case 'Left':
        return 'emr.s.sideLeft';
      case 'Right':
        return 'emr.s.sideRight';
      case 'Bilateral':
        return 'emr.s.sideBilateral';
      default:
        return null;
    }
  }
}
