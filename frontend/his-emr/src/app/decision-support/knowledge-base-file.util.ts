import {
  CrossReactivityImportRow,
  DoseRuleImportRow,
  ImportPayload,
  InteractionImportRow,
} from './decision-support.service';

// Reading and writing knowledge-base files (spec §61, §62). A pharmacy's licensed content arrives
// as a spreadsheet export or a JSON dump; both are turned into the same code-referenced import
// payload here, and the server does the resolving. Nothing clinical is interpreted on this side.

/** RFC-4180-enough CSV parsing: quoted fields, escaped quotes, CRLF. */
export function parseCsv(text: string): string[][] {
  const rows: string[][] = [];
  let row: string[] = [];
  let field = '';
  let inQuotes = false;

  for (let i = 0; i < text.length; i++) {
    const char = text[i];

    if (inQuotes) {
      if (char === '"' && text[i + 1] === '"') {
        field += '"';
        i++;
      } else if (char === '"') {
        inQuotes = false;
      } else {
        field += char;
      }
      continue;
    }

    if (char === '"') {
      inQuotes = true;
    } else if (char === ',') {
      row.push(field);
      field = '';
    } else if (char === '\n' || char === '\r') {
      if (char === '\r' && text[i + 1] === '\n') {
        i++;
      }
      row.push(field);
      field = '';
      if (row.some((cell) => cell.trim().length > 0)) {
        rows.push(row);
      }
      row = [];
    } else {
      field += char;
    }
  }

  row.push(field);
  if (row.some((cell) => cell.trim().length > 0)) {
    rows.push(row);
  }

  return rows;
}

function toCsv(headers: string[], rows: (string | number | boolean | null | undefined)[][]): string {
  const escape = (value: string | number | boolean | null | undefined): string => {
    const text = value === null || value === undefined ? '' : String(value);
    return /[",\n\r]/.test(text) ? `"${text.replace(/"/g, '""')}"` : text;
  };

  return [headers.join(','), ...rows.map((row) => row.map(escape).join(','))].join('\r\n');
}

const INTERACTION_HEADERS = [
  'leftMedicationCode', 'leftClassCode', 'rightMedicationCode', 'rightClassCode', 'severity', 'effect', 'management',
];
const CROSS_REACTIVITY_HEADERS = ['allergenCode', 'medicationCode', 'classCode', 'severity', 'note'];
const DOSE_RULE_HEADERS = [
  'medicationCode', 'doseUnitCode', 'route', 'minAgeYears', 'maxAgeYears', 'minSingleDose', 'maxSingleDose', 'maxSingleDosePerKg',
];

export type CsvSection = 'interactions' | 'crossReactivity' | 'doseRules';

/** Reads one section's CSV into an import payload; the header row names the columns, order-free. */
export function csvToPayloadSection(section: CsvSection, text: string): Partial<ImportPayload> {
  const rows = parseCsv(text);

  if (rows.length < 2) {
    throw new Error('The file has no data rows.');
  }

  const headers = rows[0].map((header) => header.trim());
  const expected =
    section === 'interactions' ? INTERACTION_HEADERS : section === 'crossReactivity' ? CROSS_REACTIVITY_HEADERS : DOSE_RULE_HEADERS;
  const missing = expected.filter(
    (column) => !headers.some((header) => header.toLowerCase() === column.toLowerCase()) && !column.endsWith('Code'),
  );

  if (!headers.some((header) => header.toLowerCase().includes('code'))) {
    throw new Error(`No code column found. Expected columns like: ${expected.join(', ')}`);
  }

  if (missing.length > 0) {
    throw new Error(`Missing columns: ${missing.join(', ')}`);
  }

  const cell = (row: string[], column: string): string | null => {
    const index = headers.findIndex((header) => header.toLowerCase() === column.toLowerCase());
    const value = index >= 0 ? (row[index] ?? '').trim() : '';
    return value.length > 0 ? value : null;
  };

  const num = (row: string[], column: string): number | null => {
    const raw = cell(row, column);
    if (raw === null) {
      return null;
    }
    const parsed = Number(raw);
    if (Number.isNaN(parsed)) {
      throw new Error(`'${raw}' in column ${column} is not a number.`);
    }
    return parsed;
  };

  const dataRows = rows.slice(1);

  if (section === 'interactions') {
    const interactions: InteractionImportRow[] = dataRows.map((row) => ({
      leftMedicationCode: cell(row, 'leftMedicationCode'),
      leftClassCode: cell(row, 'leftClassCode'),
      leftLabel: null,
      rightMedicationCode: cell(row, 'rightMedicationCode'),
      rightClassCode: cell(row, 'rightClassCode'),
      rightLabel: null,
      severity: cell(row, 'severity') ?? '',
      effect: cell(row, 'effect') ?? '',
      management: cell(row, 'management'),
    }));
    return { interactions };
  }

  if (section === 'crossReactivity') {
    const crossReactivity: CrossReactivityImportRow[] = dataRows.map((row) => ({
      allergenCode: cell(row, 'allergenCode') ?? '',
      medicationCode: cell(row, 'medicationCode'),
      classCode: cell(row, 'classCode'),
      severity: cell(row, 'severity') ?? '',
      note: cell(row, 'note'),
    }));
    return { crossReactivity };
  }

  const doseRules: DoseRuleImportRow[] = dataRows.map((row) => ({
    medicationCode: cell(row, 'medicationCode') ?? '',
    doseUnitCode: cell(row, 'doseUnitCode') ?? '',
    route: cell(row, 'route'),
    minAgeYears: num(row, 'minAgeYears'),
    maxAgeYears: num(row, 'maxAgeYears'),
    minSingleDose: num(row, 'minSingleDose'),
    maxSingleDose: num(row, 'maxSingleDose'),
    maxSingleDosePerKg: num(row, 'maxSingleDosePerKg'),
  }));
  return { doseRules };
}

interface ExportedRules {
  interactions: Record<string, unknown>[];
  crossReactivity: Record<string, unknown>[];
  doseRules: Record<string, unknown>[];
}

/** One CSV per section, from the server's export document. */
export function exportToCsv(section: CsvSection, exported: ExportedRules): string {
  if (section === 'interactions') {
    return toCsv(INTERACTION_HEADERS, exported.interactions.map((row) => INTERACTION_HEADERS.map(
      (column) => row[column] as string | null)));
  }

  if (section === 'crossReactivity') {
    return toCsv(CROSS_REACTIVITY_HEADERS, exported.crossReactivity.map((row) => CROSS_REACTIVITY_HEADERS.map(
      (column) => row[column] as string | null)));
  }

  return toCsv(DOSE_RULE_HEADERS, exported.doseRules.map((row) => DOSE_RULE_HEADERS.map(
    (column) => row[column] as string | number | null)));
}

export function downloadFile(fileName: string, content: string, mimeType: string): void {
  const blob = new Blob([content], { type: mimeType });
  const url = URL.createObjectURL(blob);
  const anchor = document.createElement('a');
  anchor.href = url;
  anchor.download = fileName;
  anchor.click();
  URL.revokeObjectURL(url);
}
