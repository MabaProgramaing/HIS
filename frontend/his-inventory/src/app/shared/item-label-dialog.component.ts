import { ChangeDetectionStrategy, Component, computed, effect, inject, input, model, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import { FieldComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { InputNumberModule } from 'primeng/inputnumber';
import { SelectModule } from 'primeng/select';
import { ItemBarcode, LabelTemplate } from '../barcodes/barcode.models';
import { renderItemBarcodeSvg } from './item-label-code';
import { BarcodeService } from '../barcodes/barcode.service';
import { InventoryFormDialogComponent } from './inventory-form-dialog.component';

/** The item a shelf label is being printed for. */
export interface LabelItemTarget {
  readonly id: string;
  readonly code: string;
  readonly name: string;
  readonly arabicName: string | null;
}

/**
 * Printing a shelf label for one item, in place.
 *
 * <p>
 * <b>What this is not:</b> there is no server-side label renderer for inventory items, and that is
 * a decision rather than a gap. `BarcodesController` says so where it creates a template:
 * <i>"Not a rendered image: rendering belongs to the printer driver, and baking a bitmap here would
 * freeze the layout against every printer the hospital ever buys."</i> So the label is drawn in the
 * browser from the template's own dimensions and flags, and handed to the printer driver as vector
 * output at real millimetre size.
 * </p>
 *
 * <p>
 * What it replaces was worse than a navigation. The button went to `/barcodes` with
 * `?tab=labels&itemId=…`, and the labels tab never reads `itemId` -- only the codes tab does. So
 * pressing "Print label" on an item landed on an unfiltered, item-agnostic list of template
 * definitions, with nothing printed and no mention of the item. It was a dead end that looked like
 * a feature.
 * </p>
 *
 * <p>
 * Printing goes through a hidden iframe rather than `window.print()`. `window.print()` prints the
 * whole document, which here is the page behind the dialog; the iframe carries only the label and
 * its own `@page` rule, so a 50x25mm template prints at 50x25mm on label stock instead of being
 * scaled onto A4. That also keeps the app's own print stylesheet out of it, which is written for
 * documents on paper rather than labels on a roll.
 * </p>
 *
 * <p>
 * The symbology comes from the chosen template, and EAN-13 will refuse a code that is not a valid
 * 13-digit article number -- so a failed draw shows a message and leaves the text-only label, which
 * is still worth having, rather than printing a blank.
 * </p>
 */
@Component({
  selector: 'his-inventory-item-label-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, TranslatePipe, SelectModule, InputNumberModule, FieldComponent, InventoryFormDialogComponent],
  template: `
    <his-inventory-form-dialog
      [(visible)]="visible"
      [header]="'item360.label.title' | translate: { item: item()?.name ?? '' }"
      [submitDisabled]="!selectedTemplate() || !selectedBarcode()"
      [error]="error()"
      [submitLabel]="'item360.label.print' | translate"
      (submitted)="print()"
      (cancelled)="reset()"
    >
      <div class="gl-field-grid">
        <gl-field
          [label]="'item360.label.template' | translate"
          [required]="true"
          [hint]="templates().length === 0 ? ('item360.label.noTemplates' | translate) : null"
          controlId="item-label-template"
        >
          <p-select
            inputId="item-label-template"
            [options]="templateOptions()"
            optionLabel="label"
            optionValue="value"
            [ngModel]="templateId()" (ngModelChange)="templateId.set($event)" [ngModelOptions]="{ standalone: true }"
            fluid
            [placeholder]="'item360.label.templatePlaceholder' | translate"
          />
        </gl-field>

        <gl-field
          [label]="'item360.label.barcode' | translate"
          [required]="true"
          [hint]="barcodes().length === 0 ? ('item360.label.noBarcodes' | translate) : null"
          controlId="item-label-barcode"
        >
          <p-select
            inputId="item-label-barcode"
            [options]="barcodeOptions()"
            optionLabel="label"
            optionValue="value"
            [ngModel]="barcodeId()" (ngModelChange)="barcodeId.set($event)"
            fluid
            [placeholder]="'item360.label.barcodePlaceholder' | translate"
          />
        </gl-field>

        <gl-field
          [label]="'item360.label.copies' | translate"
          [hint]="'item360.label.copiesHint' | translate"
          controlId="item-label-copies"
        >
          <p-inputnumber inputId="item-label-copies" [(ngModel)]="copies" [min]="1" [max]="99" [showButtons]="true" fluid />
        </gl-field>
      </div>

      @if (safePreview(); as html) {
        <figure class="item-label-dialog__preview">
          <figcaption>{{ 'item360.label.preview' | translate }}</figcaption>
          <div class="item-label-dialog__paper" [style.width.mm]="selectedTemplate()?.widthMm" [innerHTML]="html"></div>
        </figure>
      }
    </his-inventory-form-dialog>
  `,
  styles: `
    .item-label-dialog__preview {
      margin: 0;
      display: flex;
      flex-direction: column;
      gap: var(--gl-space-2);
    }

    .item-label-dialog__preview figcaption {
      font-size: var(--gl-font-size-xs);
      color: var(--gl-color-text-muted);
    }

    // The preview sits on its own sheet so the label's own white stays white in dark mode -- a
    // label is ink on stock whatever the screen is doing.
    .item-label-dialog__paper {
      align-self: center;
      max-width: 100%;
      padding: 2mm;
      border: 1px solid var(--gl-color-border);
      border-radius: var(--gl-radius-sm);
      background: var(--gl-print-paper);
      color: var(--gl-print-ink);
      overflow: hidden;
    }
  `,
})
export class ItemLabelDialogComponent {
  private readonly barcodeService = inject(BarcodeService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly sanitizer = inject(DomSanitizer);

  readonly visible = model(false);
  readonly item = input<LabelItemTarget | null>(null);

  protected readonly templates = signal<LabelTemplate[]>([]);
  protected readonly barcodes = signal<ItemBarcode[]>([]);

  /**
   * Signals, not plain fields. The preview and the error are `computed` over these two, and a
   * computed cannot see a plain property change -- so choosing a different template left the
   * preview showing the previous one.
   */
  protected readonly templateId = signal<string | null>(null);
  protected readonly barcodeId = signal<string | null>(null);
  protected copies = 1;

  protected readonly templateOptions = computed(() =>
    this.templates().map((t) => ({
      label: `${t.name} · ${t.widthMm}×${t.heightMm}mm${t.isDefault ? ` · ${this.translate.instant('item360.label.default')}` : ''}`,
      value: t.id,
    })),
  );

  protected readonly barcodeOptions = computed(() =>
    this.barcodes().map((b) => ({
      label: b.isPrimary ? `${b.code} (${this.translate.instant('item360.label.primary')})` : b.code,
      value: b.id,
    })),
  );

  protected readonly selectedTemplate = computed<LabelTemplate | null>(
    () => this.templates().find((t) => t.id === this.templateId()) ?? null,
  );

  protected readonly selectedBarcode = computed<ItemBarcode | null>(
    () => this.barcodes().find((b) => b.id === this.barcodeId()) ?? null,
  );

  /**
   * The label and whether its code could be drawn, computed together in one pass so the barcode is
   * rendered once rather than once for the preview and again for the message.
   *
   * <p>
   * Pure, and that is not incidental. This started out writing an `error` signal from inside the
   * computed, which the template then read -- a write during a read, so each render dirtied the
   * thing it had just computed and change detection never settled. It allocated until the Jest
   * worker died, which is a cheap way to find out and would have been an unresponsive tab in a
   * browser.
   * </p>
   */
  private readonly composed = computed<{ html: string; drawn: boolean } | null>(() => {
    const template = this.selectedTemplate();
    const barcode = this.selectedBarcode();
    const item = this.item();
    if (!template || !barcode || !item) {
      return null;
    }

    const svg = renderItemBarcodeSvg(barcode.code, template.symbology);
    return { html: this.renderLabel(template, barcode, item, svg), drawn: svg !== null };
  });

  /** Literally what prints: the same string goes into the iframe. */
  protected readonly previewHtml = computed<string | null>(() => this.composed()?.html ?? null);

  /**
   * The preview, trusted explicitly.
   *
   * <p>
   * Angular's sanitizer strips `<svg>` out of an `[innerHTML]` binding, so the first version of
   * this rendered a label with a blank space where the barcode should be -- and logged a warning
   * saying exactly that, which is the only reason it was caught. Bypassing is safe here precisely
   * because nothing in the string is interpolated raw: `renderLabel` escapes every value it takes
   * from the server, and the markup around them is written here. The SVG is bwip-js's output from a
   * code string, not markup from the server.
   * </p>
   */
  protected readonly safePreview = computed<SafeHtml | null>(() => {
    const html = this.previewHtml();
    return html === null ? null : this.sanitizer.bypassSecurityTrustHtml(html);
  });

  /** A failure to save has nothing to do with this dialog; the only error it can show is a code it cannot draw. */
  protected readonly error = computed<string | null>(() => {
    const composed = this.composed();
    const symbology = this.selectedTemplate()?.symbology;
    // EAN-13 refuses anything that is not a valid 13-digit article number, which is the common case
    // here. Say so, and let the text-only label stand rather than printing a blank.
    return composed && !composed.drawn
      ? this.translate.instant('item360.label.codeFailed', { symbology })
      : null;
  });

  constructor() {
    // Only `visible` is tracked. `loadOnce` both reads and writes `templateId`/`barcodeId` -- it
    // reads them to see whether the current choice survived the refresh -- and an observable that
    // resolves synchronously puts that read and that write in the same tracking context, so the
    // effect re-ran itself forever. It allocated until the Jest worker died, which is a cheap place
    // to find out; in a browser it would have been a locked tab.
    effect(() => {
      if (this.visible()) {
        untracked(() => this.loadOnce());
      }
    });
  }

  private loadOnce(): void {
    const item = this.item();
    if (!item) {
      return;
    }

    if (this.templates().length === 0) {
      this.barcodeService.listTemplates('StockLabel').subscribe((templates) => {
        const active = templates.filter((t) => t.isActive);
        this.templates.set(active);
        if (this.templateId() === null) {
          this.templateId.set((active.find((t) => t.isDefault) ?? active[0])?.id ?? null);
        }
      });
    }

    // Always re-read the codes: a barcode added on the Identification tab should be printable
    // without reloading the page.
    this.barcodeService.list(item.id).subscribe((barcodes) => {
      const active = barcodes.filter((b) => b.isActive);
      this.barcodes.set(active);
      if (!active.some((b) => b.id === this.barcodeId())) {
        this.barcodeId.set((active.find((b) => b.isPrimary) ?? active[0])?.id ?? null);
      }
    });
  }

  protected reset(): void {
    this.copies = 1;
  }

  /**
   * One label, as a self-contained block sized in millimetres. Every value is escaped: a barcode
   * code and an item name both arrive from the server, and this string is injected as HTML.
   */
  private renderLabel(
    template: LabelTemplate,
    barcode: ItemBarcode,
    item: LabelItemTarget,
    svg: string | null,
  ): string {
    const name = this.translate.currentLang() === 'ar' && item.arabicName ? item.arabicName : item.name;

    const lines = [
      template.includeItemName ? `<div class="lbl__name">${escapeHtml(name)}</div>` : '',
      `<div class="lbl__code">${escapeHtml(item.code)}</div>`,
      svg ? `<div class="lbl__bc">${svg}</div>` : '',
      `<div class="lbl__hr">${escapeHtml(barcode.code)}</div>`,
      template.includeQuantity && barcode.unitsPerScan > 1
        ? `<div class="lbl__units">${escapeHtml(String(barcode.unitsPerScan))} ${escapeHtml(this.translate.instant('item360.label.perScan'))}</div>`
        : '',
      template.footerText ? `<div class="lbl__footer">${escapeHtml(template.footerText)}</div>` : '',
    ];

    return `<div class="lbl">${lines.filter(Boolean).join('')}</div>`;
  }

  protected print(): void {
    const template = this.selectedTemplate();
    const html = this.previewHtml();
    if (!template || !html) {
      return;
    }

    const frame = document.createElement('iframe');
    // Off-screen rather than display:none: a hidden frame is not guaranteed to lay out, and a
    // label with no layout prints empty.
    frame.setAttribute('aria-hidden', 'true');
    frame.style.position = 'fixed';
    frame.style.inset = 'auto auto 0 -10000px';
    frame.style.width = '1px';
    frame.style.height = '1px';
    frame.style.border = '0';
    document.body.appendChild(frame);

    const doc = frame.contentDocument;
    const win = frame.contentWindow;
    if (!doc || !win) {
      frame.remove();
      this.toastService.error(this.translate.instant('item360.label.printFailed'));
      return;
    }

    const copies = Math.max(1, Math.min(99, Math.trunc(this.copies || 1)));
    doc.open();
    doc.write(labelDocument(template, html, copies));
    doc.close();

    // The frame's own document owns the print, so the page behind the dialog is not involved.
    win.focus();
    win.print();

    // Safari fires print synchronously, Chrome and Firefox after the dialog closes; a timeout is
    // the only portable way to know the frame is finished with.
    setTimeout(() => frame.remove(), 1000);
  }
}

/** The printable document: the label repeated, each on its own page at the template's real size. */
function labelDocument(template: LabelTemplate, labelHtml: string, copies: number): string {
  return `<!doctype html>
<html>
<head>
<meta charset="utf-8">
<title>${escapeHtml(template.name)}</title>
<style>
  @page { size: ${template.widthMm}mm ${template.heightMm}mm; margin: 0; }
  html, body { margin: 0; padding: 0; background: #fff; color: #000; }
  .lbl {
    box-sizing: border-box;
    width: ${template.widthMm}mm;
    height: ${template.heightMm}mm;
    padding: 1mm;
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    gap: 0.4mm;
    overflow: hidden;
    page-break-after: always;
    font-family: system-ui, sans-serif;
    text-align: center;
  }
  .lbl:last-child { page-break-after: auto; }
  .lbl__name { font-size: 2.6mm; font-weight: 600; line-height: 1.1; }
  .lbl__code { font-size: 2.2mm; }
  .lbl__bc svg { display: block; max-width: 100%; height: auto; }
  .lbl__hr { font-size: 2.2mm; font-family: ui-monospace, monospace; letter-spacing: 0.2mm; }
  .lbl__units, .lbl__footer { font-size: 1.9mm; }
</style>
</head>
<body>${labelHtml.repeat(copies)}</body>
</html>`;
}

function escapeHtml(value: string): string {
  return value
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}
