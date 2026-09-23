import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { renderGs1DataMatrixSvg } from './dispense-label-code';
import { Dispense, DispenseLabel, DispenseLabelSheet } from './queue.models';
import { QueueService } from './queue.service';

function parseNext(raw: string | null): string[] {
  return (raw ?? '')
    .split(',')
    .map((id) => id.trim())
    .filter((id) => id.length > 0);
}

/**
 * Printable dispense labels (spec §26, HIS-053): one label per dispense line, sized by the chosen
 * template, with a GS1 DataMatrix the ward can scan back to the line.
 *
 * The browser prints. `@media print` keeps only the sheet, so what comes out of the printer is the
 * labels at their template size and nothing else. Reached from the review page's dispense history
 * (`/dispenses/:id/labels`) or from a queue row (`/queue/:orderId/labels`, which takes the order's
 * latest dispense and lets the user pick another). The board's bulk print (HIS-062) arrives with
 * `?next=<order ids>`: the orders still to print, stepped through with "Next order".
 */
@Component({
  selector: 'his-pharmacy-dispense-labels-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DatePipe,
    DecimalPipe,
    FormsModule,
    MessageModule,
    PharmacyNavComponent,
    RouterLink,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  styleUrl: './dispense-labels.page.scss',
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="labels">
        <header class="labels__header labels__chrome">
          <div>
            <h1>{{ 'labels.title' | translate }}</h1>
            <p class="labels__subtitle">
              @if (sheet(); as sheet) {
                {{ sheet.labels[0]?.dispenseNumber }} · {{ sheet.labels[0]?.patientName }}
              } @else {
                {{ 'labels.subtitle' | translate }}
              }
            </p>
          </div>
          <div class="labels__actions">
            @if (orderId(); as orderId) {
              <p-button [text]="true" icon="pi pi-arrow-left" [label]="'labels.backToReview' | translate" [routerLink]="['/queue', orderId]" />
            }
            <p-button icon="pi pi-print" [label]="'labels.print' | translate" [disabled]="!printable().length" (onClick)="print()" />
            @if (dispenseId(); as pickId) {
              <p-button [text]="true" icon="pi pi-mobile" [label]="'labels.pickByScan' | translate" [routerLink]="['/handheld/pick', pickId]" />
            }
            @if (nextOrders().length > 0) {
              <p-button
                icon="pi pi-arrow-right"
                iconPos="right"
                severity="secondary"
                [label]="('labels.nextOrder' | translate) + ' (' + nextOrders().length + ')'"
                (onClick)="nextOrder()"
              />
            }
          </div>
        </header>

        <section class="labels__controls labels__chrome">
          @if (dispenses().length > 1) {
            <label class="labels__field" for="labels-dispense">
              {{ 'labels.dispense' | translate }}
              <p-select
                inputId="labels-dispense"
                [ngModel]="dispenseId()"
                (ngModelChange)="selectDispense($event)"
                [options]="dispenses()"
                optionValue="id"
                optionLabel="number"
              />
            </label>
          }
          <label class="labels__field" for="labels-template">
            {{ 'labels.template' | translate }}
            <p-select
              inputId="labels-template"
              [ngModel]="templateId()"
              (ngModelChange)="selectTemplate($event)"
              [options]="sheet()?.templates ?? []"
              optionValue="id"
              [optionLabel]="templateLabelField()"
              [disabled]="!sheet()"
            />
          </label>
          @if (sheet(); as sheet) {
            <span class="labels__size">{{ sheet.template.widthMm }} × {{ sheet.template.heightMm }} mm</span>
          }
        </section>

        @if (errorMessage(); as message) {
          <p-message severity="error" [closable]="false" class="labels__chrome">{{ message }}</p-message>
        }

        @if (sheet(); as sheet) {
          <section class="labels__lines labels__chrome">
            @for (label of sheet.labels; track label.dispenseLineId) {
              <label class="labels__line" [for]="'label-line-' + label.lineOrdinal">
                <p-checkbox
                  [inputId]="'label-line-' + label.lineOrdinal"
                  [binary]="true"
                  [ngModel]="isSelected(label.dispenseLineId)"
                  (ngModelChange)="toggle(label.dispenseLineId, $event)"
                />
                {{ label.lineOrdinal }}. {{ label.medicationGenericName }} {{ label.strengthDisplay }} — {{ label.quantity | number }}
              </label>
            }
          </section>

          <section class="labels__sheet" [dir]="direction()">
            @for (label of printable(); track label.dispenseLineId) {
              <article
                class="label"
                [class.label--large]="sheet.template.heightMm >= 40"
                [style.width.mm]="sheet.template.widthMm"
                [style.height.mm]="sheet.template.heightMm"
              >
                <header class="label__patient">
                  <strong>{{ label.patientName }}</strong>
                  @if (label.patientMrn) {
                    <span>{{ label.patientMrn }}</span>
                  }
                </header>
                <div class="label__body">
                  <div class="label__text">
                    <div class="label__medication">
                      <strong>{{ label.medicationGenericName }}</strong>
                      @if (label.strengthDisplay) {
                        {{ label.strengthDisplay }}
                      }
                      @if (label.doseFormName) {
                        <span class="label__muted">{{ label.doseFormName }}</span>
                      }
                    </div>
                    @if (label.brandName && label.brandName !== label.medicationGenericName) {
                      <div class="label__muted">{{ label.brandName }}</div>
                    }
                    @if (label.doseInstruction || label.frequencyInstruction || label.routeDisplay) {
                      <div class="label__instruction">
                        {{ label.doseInstruction }} {{ label.frequencyInstruction }} {{ label.routeDisplay }}
                      </div>
                    }
                    @if (label.instructions) {
                      <div class="label__instruction label__muted">{{ label.instructions }}</div>
                    }
                    <div class="label__facts">
                      <span>{{ 'labels.qty' | translate }} {{ label.quantity | number }}</span>
                      @if (label.lotNumber) {
                        <span>{{ 'labels.lot' | translate }} {{ label.lotNumber }}</span>
                      }
                      @if (label.expiryDate) {
                        <span>{{ 'labels.exp' | translate }} {{ label.expiryDate | date: 'yyyy-MM-dd' }}</span>
                      }
                      @if (label.beyondUseDate) {
                        <span class="label__bud">{{ 'labels.bud' | translate }} {{ label.beyondUseDate | date: 'yyyy-MM-dd HH:mm' }}</span>
                      }
                    </div>
                    <div class="label__markers">
                      @if (label.isHighAlert) {
                        <span class="label__marker label__marker--alert">{{ 'labels.highAlert' | translate }}</span>
                      }
                      @if (label.isLookAlikeSoundAlike) {
                        <span class="label__marker">{{ 'labels.lasa' | translate }}</span>
                      }
                      @if (label.isControlled) {
                        <span class="label__marker label__marker--alert">{{ 'labels.controlled' | translate }}</span>
                      }
                      @if (label.requiresRefrigeration) {
                        <span class="label__marker">{{ 'labels.refrigerate' | translate }}</span>
                      }
                      @if (label.isSubstitution) {
                        <span class="label__marker">{{ 'labels.substitution' | translate }}</span>
                      }
                    </div>
                  </div>
                  <div class="label__code" [innerHTML]="codeFor(label)"></div>
                </div>
                <footer class="label__footer">
                  <span>{{ label.dispenseNumber }}/{{ label.lineOrdinal | number: '2.0-0' }}</span>
                  <span>{{ label.pharmacyLocationName }}</span>
                  @if (label.dispensedAt) {
                    <span>{{ label.dispensedAt | date: 'yyyy-MM-dd' }}</span>
                  }
                </footer>
              </article>
            }
          </section>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class DispenseLabelsPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly queueService = inject(QueueService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly sanitizer = inject(DomSanitizer);

  /** Set when the page was reached from a queue row: the order whose dispenses are offered. */
  protected readonly orderId = signal<string | null>(null);
  protected readonly dispenseId = signal<string | null>(null);
  /** Orders queued behind this one by the board's bulk print. */
  protected readonly nextOrders = signal<string[]>([]);
  protected readonly dispenses = signal<Dispense[]>([]);
  protected readonly templateId = signal<string | null>(null);
  protected readonly sheet = signal<DispenseLabelSheet | null>(null);
  protected readonly errorMessage = signal<string | null>(null);
  /** Lines deselected for this print; everything prints by default. */
  private readonly excluded = signal<ReadonlySet<string>>(new Set());

  protected readonly printable = computed(() => {
    const excluded = this.excluded();
    return (this.sheet()?.labels ?? []).filter((label) => !excluded.has(label.dispenseLineId));
  });

  protected readonly direction = computed(() => (this.translate.currentLang() === 'ar' ? 'rtl' : 'ltr'));

  protected readonly templateLabelField = computed(() => (this.translate.currentLang() === 'ar' ? 'arabicName' : 'name'));

  private readonly codes = new Map<string, SafeHtml>();

  constructor() {
    // Read on every navigation, not once: "Next order" lands on this same route and the component
    // is reused, so a snapshot taken in the constructor would print the first order forever.
    this.route.paramMap.subscribe((params) => {
      const orderId = params.get('orderId');
      const dispenseId = params.get('id');
      this.nextOrders.set(parseNext(this.route.snapshot.queryParamMap.get('next')));
      this.sheet.set(null);
      this.excluded.set(new Set());

      if (orderId) {
        this.orderId.set(orderId);
        this.loadOrderDispenses(orderId);
      } else if (dispenseId) {
        this.dispenseId.set(dispenseId);
        this.load();
      }
    });

    // Re-render the codes' text direction-independent content only once per label.
    toObservable(this.sheet).subscribe(() => this.codes.clear());
  }

  protected isSelected(lineId: string): boolean {
    return !this.excluded().has(lineId);
  }

  protected toggle(lineId: string, selected: boolean): void {
    const next = new Set(this.excluded());
    if (selected) {
      next.delete(lineId);
    } else {
      next.add(lineId);
    }
    this.excluded.set(next);
  }

  protected selectDispense(id: string): void {
    this.dispenseId.set(id);
    this.excluded.set(new Set());
    this.load();
  }

  protected selectTemplate(id: string): void {
    this.templateId.set(id);
    this.load();
  }

  /** The DataMatrix as inline SVG, drawn once per line from the GS1 element string. */
  protected codeFor(label: DispenseLabel): SafeHtml {
    const cached = this.codes.get(label.dispenseLineId);
    if (cached) {
      return cached;
    }

    const symbology = this.sheet()?.template.symbology ?? 'Gs1DataMatrix';
    const svg = this.sanitizer.bypassSecurityTrustHtml(renderGs1DataMatrixSvg(label.gs1ElementString, symbology));
    this.codes.set(label.dispenseLineId, svg);
    return svg;
  }

  protected print(): void {
    window.print();
  }

  /** The next order of the bulk print, with the rest still queued behind it. */
  protected nextOrder(): void {
    const [next, ...rest] = this.nextOrders();
    if (!next) {
      return;
    }
    void this.router.navigate(['/queue', next, 'labels'], { queryParams: rest.length ? { next: rest.join(',') } : {} });
  }

  private loadOrderDispenses(orderId: string): void {
    this.queueService.dispenses({ pharmacyOrderId: orderId }).subscribe({
      next: (dispenses) => {
        // Latest first; a reversed dispense is still printable (its lines exist), but is not the default.
        const usable = [...dispenses].sort((a, b) => (b.finalizedAt ?? '').localeCompare(a.finalizedAt ?? ''));
        this.dispenses.set(usable);
        const preferred = usable.find((d) => d.status !== 'Reversed' && d.status !== 'Cancelled') ?? usable[0];
        if (!preferred) {
          this.errorMessage.set(this.translate.instant('labels.noDispense'));
          return;
        }
        this.dispenseId.set(preferred.id);
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('labels.loadError')),
    });
  }

  private load(): void {
    const dispenseId = this.dispenseId();
    if (!dispenseId) {
      return;
    }

    this.errorMessage.set(null);

    this.queueService.dispenseLabels(dispenseId, [], this.templateId()).subscribe({
      next: (sheet) => {
        this.sheet.set(sheet);
        this.templateId.set(sheet.template.id);
      },
      error: (error: { error?: { title?: string; detail?: string } }) => {
        const code = error?.error?.title;
        this.errorMessage.set(
          code === 'LabelTemplate.NoDispenseTemplate'
            ? this.translate.instant('labels.noTemplate')
            : (error?.error?.detail ?? this.translate.instant('labels.loadError')),
        );
        this.sheet.set(null);
      },
    });
  }
}
