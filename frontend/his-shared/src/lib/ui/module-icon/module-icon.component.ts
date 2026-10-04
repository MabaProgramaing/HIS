import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type ModuleCode = 'emr' | 'billing' | 'pharmacy' | 'lab' | 'inventory' | 'hr' | 'workflow' | 'shell';

// The Al-Rahma Figma launcher's colour per module. These paint glyphs, never text, so they are held
// to the 3:1 non-text contrast rule rather than 4.5:1. The shell is the hospital itself, so it wears
// the brand colour (a token, so it follows the theme).
const MODULE_COLORS: Record<ModuleCode, string> = {
  emr: '#3b82b6',
  billing: '#34a853',
  pharmacy: '#d1068a',
  lab: '#4fa8dc',
  inventory: '#ef8400',
  hr: '#74059d',
  workflow: '#04a885',
  shell: 'var(--gl-color-primary)',
};

/**
 * One filled icon per module, drawn after the Figma launcher (the EMR tablet, the lab flask, the
 * pharmacy pills, the inventory box, the billing receipt and coin, the HR pair, the workflow tree),
 * kept in a single place (a template @switch, not [innerHTML]) so the launcher and anything else
 * that names a module never redraw their own, and there is no sanitizer question for static SVG.
 * Cut-outs use the surface colour, so the glyph reads the same in the light and dark themes.
 */
@Component({
  selector: 'gl-module-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="gl-module-icon" [style.background]="tint()" [style.color]="color()">
      <svg viewBox="0 0 24 24" width="60%" height="60%" aria-hidden="true">
        @switch (code()) {
          @case ('emr') {
            <rect x="5" y="2" width="14" height="20" rx="2.6" fill="currentColor" />
            <rect x="7.3" y="5.2" width="9.4" height="11.4" rx="1" fill="var(--gl-color-surface, #fff)" />
            <path d="M9.2 8.4h5.6M9.2 10.9h5.6M9.2 13.4h3.6" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" />
            <circle cx="12" cy="19.2" r="1.05" fill="var(--gl-color-surface, #fff)" />
          }
          @case ('lab') {
            <path
              d="M8.8 2.2h6.4a.9.9 0 0 1 0 1.8h-.6v5.1l5.2 8.8a2.6 2.6 0 0 1-2.2 3.9H6.4a2.6 2.6 0 0 1-2.2-3.9l5.2-8.8V4h-.6a.9.9 0 0 1 0-1.8Z"
              fill="currentColor"
            />
            <path d="M7.2 14.2h9.6" stroke="var(--gl-color-surface, #fff)" stroke-width="1.3" stroke-linecap="round" />
            <circle cx="10.2" cy="17.4" r="1.15" fill="var(--gl-color-surface, #fff)" />
            <circle cx="13.9" cy="18.6" r=".8" fill="var(--gl-color-surface, #fff)" />
          }
          @case ('pharmacy') {
            <rect x="1.8" y="7.3" width="13.6" height="6.4" rx="3.2" transform="rotate(-40 8.6 10.5)" fill="currentColor" />
            <path d="m7.1 7.5 3.4 5.2" stroke="var(--gl-color-surface, #fff)" stroke-width="1.3" />
            <circle cx="16.6" cy="16.4" r="5.4" fill="currentColor" stroke="var(--gl-color-surface, #fff)" stroke-width="1.2" />
            <path d="M13.4 16.4h6.4" stroke="var(--gl-color-surface, #fff)" stroke-width="1.3" stroke-linecap="round" />
            <path d="M19.4 2.6v3M17.9 4.1h3" stroke="currentColor" stroke-width="1.3" stroke-linecap="round" />
          }
          @case ('inventory') {
            <path d="M11 4.2 2.8 8.5v8.6l8.2 4.5 8.2-4.5V8.5Z" fill="currentColor" />
            <path d="M2.8 8.5 11 13l8.2-4.5M11 13v8.6M6.9 6.3l8.2 4.5" fill="none" stroke="var(--gl-color-surface, #fff)" stroke-width="1.2" stroke-linejoin="round" />
            <circle cx="18.6" cy="5.4" r="4.3" fill="currentColor" stroke="var(--gl-color-surface, #fff)" stroke-width="1.2" />
            <path d="m16.7 5.5 1.3 1.3 2.5-2.6" fill="none" stroke="var(--gl-color-surface, #fff)" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round" />
          }
          @case ('billing') {
            <path d="M4.5 2h9.8l4.2 4.2v5.3a6.6 6.6 0 0 0-6.9 10.5H4.5a1 1 0 0 1-1-1V3a1 1 0 0 1 1-1Z" fill="currentColor" />
            <path d="M6.6 6.6h4.4M8.8 4.4v4.4M6.6 11.6h7.8M6.6 14.6h4.6" stroke="var(--gl-color-surface, #fff)" stroke-width="1.3" stroke-linecap="round" />
            <circle cx="17.2" cy="17.2" r="5" fill="currentColor" stroke="var(--gl-color-surface, #fff)" stroke-width="1.2" />
            <path
              d="M18.7 15.6c-.3-.5-.9-.8-1.5-.8-.9 0-1.5.5-1.5 1.1 0 1.5 3.1.8 3.1 2.5 0 .7-.7 1.2-1.6 1.2-.7 0-1.3-.3-1.6-.9M17.2 14v.8M17.2 19.6v.8"
              fill="none"
              stroke="var(--gl-color-surface, #fff)"
              stroke-width="1.2"
              stroke-linecap="round"
            />
          }
          @case ('hr') {
            <circle cx="16.3" cy="7.6" r="3.1" fill="currentColor" opacity=".55" />
            <path d="M15 13.2c4 0 7 2.4 7 6v.8h-5.2c0-2.7-.7-5-1.8-6.8Z" fill="currentColor" opacity=".55" />
            <circle cx="9" cy="7.2" r="3.7" fill="currentColor" />
            <path d="M2 20c0-3.9 3.1-6.8 7-6.8s7 2.9 7 6.8v.6H2Z" fill="currentColor" />
          }
          @case ('workflow') {
            <rect x="8.6" y="2" width="6.8" height="6" rx="1.4" fill="currentColor" />
            <rect x="2" y="16" width="6.8" height="6" rx="1.4" fill="currentColor" />
            <rect x="15.2" y="16" width="6.8" height="6" rx="1.4" fill="currentColor" />
            <path d="M12 8v4M5.4 16v-4h13.2v4" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linejoin="round" />
          }
          @default {
            <path d="M3.5 11.2 12 3.5l8.5 7.7v9.3a1 1 0 0 1-1 1h-5v-6h-5v6h-5a1 1 0 0 1-1-1Z" fill="currentColor" />
          }
        }
      </svg>
    </span>
  `,
  styleUrl: './module-icon.component.scss',
})
export class ModuleIconComponent {
  readonly code = input.required<ModuleCode>();

  protected readonly color = computed(() => MODULE_COLORS[this.code()] ?? MODULE_COLORS['shell']);
  protected readonly tint = computed(() => `color-mix(in srgb, ${this.color()} 8%, transparent)`);
}
