import { CommandPaletteConfig, PaletteCommand } from '@greenland/his-shared';

/**
 * What the palette (HIS-063) offers in pharmacy besides search: the screens a pharmacist jumps
 * between all shift. Labels come from the app catalog (`palette.cmd.*`); a permission keeps a
 * command out of a palette whose owner could not act on it.
 */
export const PHARMACY_COMMANDS: PaletteCommand[] = [
  { id: 'go-handheld', label: 'Handheld', labelKey: 'palette.cmd.goHandheld', icon: 'pi-mobile', route: '/handheld', keywords: ['scan', 'scanner', 'pick', 'delivery', 'count'] },
  { id: 'go-board', label: 'Dispensing board', labelKey: 'palette.cmd.goBoard', icon: 'pi-th-large', route: '/queue/board', keywords: ['kanban', 'queue', 'pipeline'] },
  { id: 'go-queue', label: 'Queue (table)', labelKey: 'palette.cmd.goQueue', icon: 'pi-list-check', route: '/queue', keywords: ['worklist', 'orders'] },
  { id: 'go-cycle-fill', label: 'Cycle fill', labelKey: 'palette.cmd.goCycleFill', icon: 'pi-sync', route: '/cycle-fill', keywords: ['ward', 'fill'], permission: 'pharmacy:dispensing:dispense' },
  { id: 'go-patient-medications', label: 'Patient medications', labelKey: 'palette.cmd.goPatientMedications', icon: 'pi-user', route: '/patient-medications', keywords: ['profile', 'mrn'] },
  { id: 'go-controlled', label: 'Controlled-drug register', labelKey: 'palette.cmd.goControlled', icon: 'pi-lock', route: '/controlled', keywords: ['narcotic', 'register', 'count'], permission: 'pharmacy:controlled:read' },
  { id: 'go-interventions', label: 'Interventions', labelKey: 'palette.cmd.goInterventions', icon: 'pi-comments', route: '/interventions', permission: 'pharmacy:interventions:read' },
  { id: 'go-compounding', label: 'Compounding', labelKey: 'palette.cmd.goCompounding', icon: 'pi-percentage', route: '/compounding', permission: 'pharmacy:compounding:read' },
  { id: 'go-shortages', label: 'Shortages', labelKey: 'palette.cmd.goShortages', icon: 'pi-exclamation-triangle', route: '/shortages', permission: 'pharmacy:shortages:read' },
  { id: 'go-recalls', label: 'Recalls', labelKey: 'palette.cmd.goRecalls', icon: 'pi-megaphone', route: '/recalls', permission: 'pharmacy:recalls:read' },
  { id: 'new-medication', label: 'New medication', labelKey: 'palette.cmd.newMedication', icon: 'pi-plus', route: '/medications/new', keywords: ['concept', 'drug'], permission: 'pharmacy:medications:write' },
  { id: 'go-formulary', label: 'Formulary', labelKey: 'palette.cmd.goFormulary', icon: 'pi-book', route: '/formulary', permission: 'pharmacy:formulary:read' },
  { id: 'go-analytics', label: 'Analytics', labelKey: 'palette.cmd.goAnalytics', icon: 'pi-chart-bar', route: '/analytics', permission: 'pharmacy:analytics:read' },
];

export const PHARMACY_PALETTE: CommandPaletteConfig = {
  module: 'pharmacy',
  basePath: '/pharmacy',
  commands: PHARMACY_COMMANDS,
};
