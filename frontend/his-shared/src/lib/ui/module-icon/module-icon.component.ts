import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type ModuleCode = 'emr' | 'billing' | 'pharmacy' | 'lab' | 'inventory' | 'hr' | 'workflow' | 'shell';

// The shell is the hospital itself, so it wears the brand colour (a token, so it follows the theme).
const MODULE_COLORS: Record<ModuleCode, string> = {
  emr: '#2563eb',
  billing: '#b45309',
  pharmacy: '#7e22ce',
  lab: '#0e7490',
  inventory: '#c2410c',
  hr: '#be185d',
  workflow: '#4f46e5',
  shell: 'var(--gl-color-primary)',
};

/**
 * One hand-drawn line icon per module, kept in a single place (a template @switch, not
 * [innerHTML]) so the launcher grid and shell sidebar never redraw their own and there's no
 * sanitizer/DomSanitizer question to reason about for static, hand-authored SVG.
 */
@Component({
  selector: 'gl-module-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="gl-module-icon" [style.background]="tint()" [style.color]="color()">
      <svg viewBox="0 0 24 24" width="60%" height="60%">
        @switch (code()) {
          @case ('emr') {
            <path
              d="M8 3.5h8a1.5 1.5 0 0 1 1.5 1.5v15a1.5 1.5 0 0 1-1.5 1.5H8A1.5 1.5 0 0 1 6.5 20V5A1.5 1.5 0 0 1 8 3.5Z"
              fill="none"
              stroke="currentColor"
              stroke-width="1.6"
            />
            <path
              d="M9.5 3.5h5a1 1 0 0 1 1 1v1.25a.75.75 0 0 1-.75.75h-5.5a.75.75 0 0 1-.75-.75V4.5a1 1 0 0 1 1-1Z"
              fill="currentColor"
            />
            <path
              d="M8.5 14.5h2.4l1.1-2.6 1.6 4.6 1.2-2h2.7"
              fill="none"
              stroke="currentColor"
              stroke-width="1.6"
              stroke-linecap="round"
              stroke-linejoin="round"
            />
          }
          @case ('billing') {
            <path
              d="M7 3.5h10a1 1 0 0 1 1 1v16l-2.5-1.5-2.5 1.5-2.5-1.5-2.5 1.5-2-1.5V4.5a1 1 0 0 1 1-1Z"
              fill="none"
              stroke="currentColor"
              stroke-width="1.6"
              stroke-linejoin="round"
            />
            <path d="M9.5 8.5h5M9.5 11.5h5M9.5 14.5h3" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" />
          }
          @case ('pharmacy') {
            <rect
              x="4.6"
              y="10.8"
              width="14.8"
              height="6.6"
              rx="3.3"
              transform="rotate(-45 12 12)"
              fill="none"
              stroke="currentColor"
              stroke-width="1.6"
            />
            <path d="M9.5 14.5 14.5 9.5" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" />
          }
          @case ('lab') {
            <path
              d="M10 3.5h4M10.5 4v6.2L6.3 17a1.8 1.8 0 0 0 1.55 2.7h8.3A1.8 1.8 0 0 0 17.7 17l-4.2-6.8V4"
              fill="none"
              stroke="currentColor"
              stroke-width="1.6"
              stroke-linejoin="round"
              stroke-linecap="round"
            />
            <path d="M8 15.5h8" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" />
            <circle cx="10.2" cy="17.6" r="0.7" fill="currentColor" />
            <circle cx="13.4" cy="18.2" r="0.5" fill="currentColor" />
          }
          @case ('inventory') {
            <path
              d="M12 3.8 20 8v8l-8 4.2L4 16V8Z"
              fill="none"
              stroke="currentColor"
              stroke-width="1.6"
              stroke-linejoin="round"
            />
            <path
              d="M4 8l8 4.2L20 8M12 12.2V20.2"
              stroke="currentColor"
              stroke-width="1.6"
              stroke-linejoin="round"
              stroke-linecap="round"
            />
          }
          @case ('hr') {
            <circle cx="9.3" cy="9" r="2.6" fill="none" stroke="currentColor" stroke-width="1.6" />
            <path
              d="M4.5 18.5c0-2.9 2.15-4.6 4.8-4.6s4.8 1.7 4.8 4.6"
              fill="none"
              stroke="currentColor"
              stroke-width="1.6"
              stroke-linecap="round"
            />
            <circle cx="15.6" cy="8.2" r="2" fill="none" stroke="currentColor" stroke-width="1.5" />
            <path d="M14.3 13.5c2.1.2 3.9 1.7 3.9 4.4" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" />
          }
          @case ('workflow') {
            <rect x="9.75" y="3.5" width="4.5" height="4" rx="1" fill="none" stroke="currentColor" stroke-width="1.6" />
            <rect x="3.5" y="16.5" width="4.5" height="4" rx="1" fill="none" stroke="currentColor" stroke-width="1.6" />
            <rect x="16" y="16.5" width="4.5" height="4" rx="1" fill="none" stroke="currentColor" stroke-width="1.6" />
            <path
              d="M12 7.5v3.2M12 10.7H5.75v5.8M12 10.7h6.25v5.8"
              fill="none"
              stroke="currentColor"
              stroke-width="1.6"
              stroke-linecap="round"
              stroke-linejoin="round"
            />
            <path d="m10.6 13.2 1.4 1.4 2.6-2.6" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" />
          }
          @default {
            <path
              d="M4.5 11.5 12 4l7.5 7.5"
              fill="none"
              stroke="currentColor"
              stroke-width="1.6"
              stroke-linecap="round"
              stroke-linejoin="round"
            />
            <path
              d="M6.5 10v8.5A1.5 1.5 0 0 0 8 20h8a1.5 1.5 0 0 0 1.5-1.5V10"
              fill="none"
              stroke="currentColor"
              stroke-width="1.6"
              stroke-linejoin="round"
            />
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
  protected readonly tint = computed(() => `color-mix(in srgb, ${this.color()} 14%, transparent)`);
}
