// Fills the pharmacy screens that render empty, through the real API.
//
// PharmacyDemoSeeder covers a believable day -- stock, a ward list, a crash trolley, a queue, the
// controlled register, a recall. What it does not cover is everything a pharmacy *governs*: the
// formulary, alternatives and substitution rules, shortages, clinical interventions, decision
// support, high-alert and look-alike policies, the clean room, and the devices it prints and
// dispenses through. Those pages render a header and nothing else on a fresh database.
//
// Companion to seed-inventory-demo.mjs and built the same way, for the same reason: going over HTTP
// means the validation, permissions and workflow rules a real caller meets are the ones exercised,
// so a step that passes means the API genuinely supports it.
//
//   node backend/tools/seed-pharmacy-demo.mjs
//   API_BASE=http://localhost:5080 ADMIN_USER=admin ADMIN_PASS=admin123 node backend/tools/seed-pharmacy-demo.mjs
//
//   IDEMPOTENCY=off node backend/tools/seed-pharmacy-demo.mjs    # no Redis on this machine
//
// PREREQUISITE: run the API once in Development first. This builds on PharmacyDemoSeeder's
// medications, pharmacy locations and queue, and on InventorySeeder's catalogue behind them -- it
// looks all of that up and stops if it is missing rather than inventing a second copy.
//
// Re-running is safe. Much of this area is already upsert-shaped -- the governance screens save
// through PUT, so repeating a call rewrites the same row -- and for the genuinely creating POSTs the
// ids go to a state file beside this script and are verified before being trusted, the same scheme
// the inventory script uses and for the same reason: these documents are numbered by the server and
// the list endpoints do not echo back a marker to match on.
//
// One failing step prints why and the rest still run.

import { readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const API_BASE = process.env.API_BASE ?? 'http://localhost:5080';
const ADMIN_USER = process.env.ADMIN_USER ?? 'admin';
const ADMIN_PASS = process.env.ADMIN_PASS ?? 'admin123';
const ROOT = `${API_BASE}/api/v1`;

const MARK = 'DEMO-API';

/// The Idempotency-Key header is served from Redis, so on a machine with no Redis every POST
/// carrying it answers 500 while the same POST without it succeeds.
const USE_IDEMPOTENCY = process.env.IDEMPOTENCY !== 'off';

const STATE_FILE = fileURLToPath(new URL('./.seed-pharmacy-demo.state.json', import.meta.url));

let token = null;
let state = {};

const loadState = () => {
  try {
    state = JSON.parse(readFileSync(STATE_FILE, 'utf8'));
  } catch {
    state = {};
  }
};

const saveState = () => writeFileSync(STATE_FILE, `${JSON.stringify(state, null, 2)}\n`);

const iso = (date) => date.toISOString().slice(0, 10);
const daysFromNow = (n) => {
  const date = new Date();
  date.setDate(date.getDate() + n);
  return iso(date);
};

async function call(method, path, body, idempotencyKey) {
  const response = await fetch(`${ROOT}/${path}`, {
    method,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...(idempotencyKey && USE_IDEMPOTENCY ? { 'Idempotency-Key': `${MARK}:${idempotencyKey}` } : {}),
    },
    ...(body === undefined ? {} : { body: JSON.stringify(body) }),
  });

  const text = await response.text();
  let payload = null;
  if (text) {
    try {
      payload = JSON.parse(text);
    } catch {
      payload = text;
    }
  }
  return { ok: response.ok, status: response.status, payload };
}

const rows = (payload) => (Array.isArray(payload) ? payload : (payload?.items ?? []));

const why = (result) =>
  result.payload?.detail ?? result.payload?.title ?? String(result.payload ?? '').slice(0, 200);

function fail(step, result) {
  throw new Error(`${step} failed (HTTP ${result.status}): ${why(result)}`);
}

const createdId = (payload) =>
  typeof payload === 'string' ? payload : (payload?.id ?? payload?.value ?? null);

async function listRows(label, path) {
  const result = await call('GET', path);
  if (!result.ok) fail(`list ${label}`, result);
  return rows(result.payload);
}

/// A write that rewrites the same row when repeated -- the governance screens save through PUT, so
/// there is nothing to guard against.
async function upsert(label, method, path, body, key) {
  const result = await call(method, path, body, key);
  if (!result.ok) fail(label, result);
  console.log(`  + ${label}`);
  return createdId(result.payload);
}

/// Create unless the id recorded last time still resolves.
async function once(key, label, { exists, create }) {
  const remembered = state[key];

  if (remembered) {
    if (await exists(remembered)) {
      console.log(`  = ${label} already there (${remembered})`);
      return remembered;
    }
    console.log(`  . remembered ${label} is gone, creating it again`);
  }

  const id = await create();

  if (id) {
    state[key] = id;
    saveState();
  }

  console.log(`  + ${label} created${id ? ` (${id})` : ''}`);
  return id;
}

const byGet = (path) => async (id) => (await call('GET', path(id))).ok;
const byList = (label, listPath) => async (id) =>
  (await listRows(label, listPath)).some((row) => row.id === id);

async function post(label, path, body, key) {
  const result = await call('POST', path, body, key);
  if (!result.ok) fail(label, result);
  return createdId(result.payload);
}

const outcomes = [];

async function step(label, body) {
  console.log(`\n[${label}]`);
  try {
    await body();
    outcomes.push({ label, ok: true });
  } catch (error) {
    outcomes.push({ label, ok: false, reason: error.message });
    console.log(`  ! ${error.message}`);
  }
}

// ---- what everything below is built from -------------------------------------------------------

async function lookups() {
  const [concepts, locations, orders, shortageReasons] = await Promise.all([
    listRows('medications', 'pharmacy/medications?limit=100'),
    listRows('pharmacy locations', 'pharmacy/locations'),
    listRows('pharmacy orders', 'pharmacy/orders?limit=20'),
    listRows('shortage reasons', 'pharmacy/reference/lookup/reason-medication-shortage'),
  ]);

  if (concepts.length === 0 || locations.length === 0) {
    throw new Error(
      'The pharmacy catalogue is empty. Run the API once with ASPNETCORE_ENVIRONMENT=Development so ' +
        'PharmacyReferenceSeeder and PharmacyDemoSeeder create the vocabularies, medications and ' +
        'locations this builds on -- this script deliberately does not invent a second set.',
    );
  }

  const byCode = (list, code) => list.find((r) => r.code === code);
  const need = (list, code, kind) => {
    const row = byCode(list, code);
    if (!row) throw new Error(`${kind} ${code} is not on file`);
    return row;
  };

  console.log(
    `  resolved ${concepts.length} medications, ${locations.length} locations, ` +
      `${orders.length} queued orders, ${shortageReasons.length} shortage reasons`,
  );

  return {
    concept: (code) => need(concepts, code, 'medication'),
    location: (code) => byCode(locations, code) ?? locations[0],
    // The queue is what gives this script a real patient and encounter to hang clinical work on,
    // rather than inventing a patient the EMR never saw.
    order: (index = 0) => orders[index] ?? null,
    shortageReason: (code) => byCode(shortageReasons, code) ?? shortageReasons[0] ?? null,
  };
}

// ---- the steps ---------------------------------------------------------------------------------

/// What may be prescribed, and on whose authority. Restricted entries are the interesting ones: the
/// screen exists to show that a medicine is available but not freely.
async function formulary(look) {
  const decisions = [
    { code: 'DEMO-AMOX-250', status: 'Formulary', approval: false, ref: 'PTC-2026-01' },
    { code: 'DEMO-PARA-500', status: 'Formulary', approval: false, ref: 'PTC-2026-02' },
    { code: 'DEMO-CEFTRI-1G', status: 'Formulary', approval: false, ref: 'PTC-2026-03' },
    { code: 'DEMO-VANC-1G', status: 'Restricted', approval: true, ref: 'PTC-2026-04' },
    { code: 'DEMO-FENT-100', status: 'Restricted', approval: true, ref: 'PTC-2026-05' },
    { code: 'DEMO-INSUL-GLAR', status: 'Formulary', approval: false, ref: 'PTC-2026-06' },
  ];

  for (const d of decisions) {
    const concept = look.concept(d.code);

    await once(`formulary-${d.code}`, `formulary entry for ${concept.genericNameEn} (${d.status})`, {
      exists: byList('formulary', 'pharmacy/formulary?limit=100'),
      create: () =>
        post(
          `record the formulary decision for ${concept.genericNameEn}`,
          'pharmacy/formulary/decisions',
          {
            medicationConceptId: concept.id,
            status: d.status,
            effectiveFrom: daysFromNow(-30),
            requiresApproval: d.approval,
            reviewDate: daysFromNow(335),
            decisionReference: d.ref,
            rationaleNotes:
              d.status === 'Restricted'
                ? 'Restricted to the indications agreed by the committee; stewardship approval required.'
                : 'Routine formulary addition.',
            restrictions: null,
          },
          `formulary-${d.code}`,
        ),
    });
  }
}

/// What may stand in for what. Both of these are the kind a pharmacist actually reaches for: an
/// opioid interchange that needs the prescriber to agree, and an antibiotic substitute for a
/// shortage.
async function alternatives(look) {
  const wanted = [
    {
      key: 'alt-morph-fent',
      from: 'DEMO-MORPH-10',
      to: 'DEMO-FENT-100',
      type: 'TherapeuticInterchange',
      rank: 1,
      approval: true,
      notes: 'Equianalgesic conversion; prescriber must agree before switching.',
    },
    {
      key: 'alt-ceftri-amox',
      from: 'DEMO-CEFTRI-1G',
      to: 'DEMO-AMOX-250',
      type: 'ShortageSubstitute',
      rank: 1,
      approval: false,
      notes: 'Step-down option while ceftriaxone is short.',
    },
  ];

  for (const a of wanted) {
    const from = look.concept(a.from);
    const to = look.concept(a.to);

    await once(a.key, `alternative: ${from.genericNameEn} -> ${to.genericNameEn}`, {
      // The alternatives list hangs off the medication, not off a query string -- the bare path
      // takes POST only and answered 405 to the first version of this check.
      exists: byList('alternatives', `pharmacy/alternatives/medication/${from.id}`),
      create: () =>
        post(
          `save the ${a.type} alternative`,
          'pharmacy/alternatives',
          {
            id: null,
            medicationConceptId: from.id,
            alternativeConceptId: to.id,
            alternativeType: a.type,
            rank: a.rank,
            requiresPrescriberApproval: a.approval,
            notes: a.notes,
          },
          a.key,
        ),
    });
  }
}

/// Whether a substitution may happen silently. Enterprise-wide and requiring an acknowledgement is
/// the honest default: the pharmacy may switch, and somebody has to say they know.
async function substitutionRule() {
  await once('substitution-rule', 'enterprise substitution rule', {
    exists: byList('substitution rules', 'pharmacy/substitution/rules'),
    create: () =>
      post(
        'save the substitution rule',
        'pharmacy/substitution/rules',
        {
          id: null,
          scope: 'Enterprise',
          decision: 'RequiresAcknowledgement',
          effectiveFrom: daysFromNow(-60),
          facilityId: null,
          alternativeType: 'Generic',
          scopeEntityId: null,
          effectiveTo: null,
          notes: 'Generic substitution is allowed enterprise-wide, with the prescriber acknowledged.',
        },
        'substitution-rule',
      ),
  });
}

async function shortage(look) {
  const reason = look.shortageReason('MANUFACTURING');

  if (!reason) throw new Error('no medication-shortage reason codes on file, and the command requires one');

  const concept = look.concept('DEMO-VANC-1G');

  await once('shortage-vanco', `shortage: ${concept.genericNameEn}`, {
    exists: byList('shortages', 'pharmacy/shortages?limit=50'),
    create: () =>
      post(
        'declare the shortage',
        'pharmacy/shortages',
        {
          medicationConceptId: concept.id,
          severity: 'Critical',
          startDate: daysFromNow(-9),
          reasonItemId: reason.id,
          medicationProductId: null,
          pharmacyLocationId: null,
          expectedResolutionDate: daysFromNow(35),
          source: 'Supplier notice',
          guidance: 'Reserve for culture-directed therapy; use the step-down alternative otherwise.',
        },
        'shortage-vanco',
      ),
  });
}

/// The pharmacist's own clinical record, against a patient the queue actually has.
async function interventions(look) {
  const first = look.order(0);
  const second = look.order(1) ?? first;

  if (!first) throw new Error('the queue is empty, so there is no patient to record an intervention against');

  const wanted = [
    {
      key: 'intervention-dose',
      order: first,
      type: 'DoseAdjustment',
      severity: 'Significant',
      recommendation: 'Reduce to 500 mg eight-hourly while creatinine clearance stays below 30 mL/min.',
      notes: 'Renal function from this morning.',
    },
    {
      key: 'intervention-stewardship',
      order: second,
      type: 'AntimicrobialStewardship',
      severity: 'Monitor',
      recommendation: 'Review on day three against culture results; step down to oral if afebrile.',
      notes: 'Empirical start; stewardship round flagged it.',
    },
  ];

  for (const i of wanted) {
    await once(i.key, `intervention (${i.type}) for ${i.order.patientName}`, {
      exists: byList('interventions', 'pharmacy/interventions?limit=50'),
      create: () =>
        post(
          `record the ${i.type} intervention`,
          'pharmacy/interventions',
          {
            patientId: i.order.patientId,
            interventionType: i.type,
            severity: i.severity,
            recommendation: i.recommendation,
            encounterId: i.order.encounterId ?? null,
            pharmacyOrderId: i.order.id,
            medicationConceptId: i.order.medicationConceptId ?? null,
            notes: i.notes,
          },
          i.key,
        ),
    });
  }
}

/// Decision support: which checks fire, how loudly, and which ones are allowed to interrupt. Saved
/// through PUT, so this rewrites rather than duplicates.
async function cdsRules() {
  const rules = [
    { kind: 'Allergy', severity: 'Contraindicated', interruptive: true },
    { kind: 'Interaction', severity: 'Significant', interruptive: true },
    { kind: 'DuplicateTherapy', severity: 'Monitor', interruptive: false },
    { kind: 'DoseRange', severity: 'Significant', interruptive: false },
    { kind: 'Renal', severity: 'Monitor', interruptive: false },
  ];

  for (const r of rules) {
    await upsert(
      `CDS rule ${r.kind} (${r.severity}${r.interruptive ? ', interruptive' : ''})`,
      'PUT',
      'pharmacy/cds/rules',
      {
        kind: r.kind,
        severity: r.severity,
        isInterruptive: r.interruptive,
        facilityId: null,
        source: 'EMR-CDS',
        notes: `Seeded by ${MARK}.`,
      },
      `cds-${r.kind}`,
    );
  }
}

/// High-alert handling and the look-alike group, which is the one piece of this that needs real
/// medicines behind it.
async function highAlert(look) {
  const policies = [
    { cls: 'HighAlert', control: 'IndependentDoubleCheck', override: false },
    { cls: 'Controlled', control: 'WorkflowApproval', override: false },
    { cls: 'Hazardous', control: 'BarcodeConfirmation', override: true },
  ];

  for (const p of policies) {
    await upsert(
      `high-alert policy ${p.cls} -> ${p.control}`,
      'PUT',
      'pharmacy/high-alert/policies',
      { facilityId: null, medicationClass: p.cls, control: p.control, allowOverride: p.override },
      `high-alert-${p.cls}`,
    );
  }

  const morphine = look.concept('DEMO-MORPH-10');
  const fentanyl = look.concept('DEMO-FENT-100');

  // Tall-man lettering is the point of a look-alike group: the names are set in a way that makes
  // the difference visible on a shelf label.
  await upsert(
    'look-alike group for the two injectable opioids',
    'PUT',
    'pharmacy/high-alert/lasa-groups',
    {
      id: null,
      code: 'LASA-OPIOID-INJ',
      nameEn: 'Injectable opioids',
      nameAr: 'المواد الأفيونية بالحقن',
      effectiveFrom: daysFromNow(-45),
      effectiveTo: null,
      facilityId: null,
      notes: 'Stored apart; tall-man labels on both bins.',
      members: [
        { medicationConceptId: morphine.id, tallManName: 'morPHINE', displayOrder: 1 },
        { medicationConceptId: fentanyl.id, tallManName: 'fentaNYL', displayOrder: 2 },
      ],
    },
    'lasa-opioid',
  );
}

async function acceptancePolicy() {
  await upsert(
    'pharmaceutical acceptance policy',
    'PUT',
    'pharmacy/acceptance/policy',
    {
      facilityId: null,
      scope: 'ControlledAndHighAlert',
      requireColdChainEvidence: true,
      requireCertificateOfAnalysis: true,
    },
    'acceptance-policy',
  );
}

/// The clean room, and one reading in it. The limits are what make a reading mean anything -- a
/// number with no range is not a pass or a fail.
async function cleanRoom(look) {
  const location = look.location('PH-DEMO-MAIN');

  const areaId = await once('clean-room-area', 'clean-room work area', {
    exists: byList('clean-room work areas', 'pharmacy/clean-room/work-areas'),
    create: () =>
      post(
        'create the clean-room work area',
        'pharmacy/clean-room/work-areas',
        {
          pharmacyLocationId: location.id,
          code: 'CR-IV-1',
          nameEn: 'IV compounding room',
          nameAr: 'غرفة تحضير الوريدية',
          isoClass: 7,
          readingValidityMinutes: 720,
          blocksReleaseWithoutReading: true,
          limits: [
            { parameter: 'TemperatureCelsius', minimum: 18, maximum: 24 },
            { parameter: 'RelativeHumidityPercent', minimum: 30, maximum: 60 },
            { parameter: 'DifferentialPressurePascals', minimum: 10, maximum: 25 },
          ],
        },
        'clean-room-area',
      ),
  });

  if (!areaId) return;

  // Inside every limit, so the room reads as fit to compound in.
  const reading = await call(
    'POST',
    'pharmacy/clean-room/readings',
    {
      // The endpoint takes a RecordReadingRequest, whose field is workAreaId -- not the command's
      // own cleanRoomWorkAreaId, which is what this sent first and got "must not be empty" for.
      workAreaId: areaId,
      values: [
        { parameter: 'TemperatureCelsius', value: 21.4 },
        { parameter: 'RelativeHumidityPercent', value: 44 },
        { parameter: 'DifferentialPressurePascals', value: 16 },
      ],
      notes: 'Morning check.',
    },
    'clean-room-reading',
  );

  console.log(reading.ok ? '  + an environmental reading recorded' : `  . reading skipped: ${why(reading)}`);
}

/// What the pharmacy prints and dispenses through. Simulator transport on purpose: a seeded device
/// that points at a real endpoint would try to talk to hardware nobody has.
async function devices(look) {
  const location = look.location('PH-DEMO-MAIN');

  const wanted = [
    { code: 'DEV-LBL-1', name: 'Main counter label printer', kind: 'LabelPrinter' },
    { code: 'DEV-ADC-1', name: 'Ward automated dispensing cabinet', kind: 'AutomatedDispensingCabinet' },
  ];

  const existing = await listRows('pharmacy devices', 'pharmacy/devices');

  for (const d of wanted) {
    if (existing.some((row) => row.code === d.code)) {
      console.log(`  = device ${d.code} already there`);
      continue;
    }

    await post(
      `register device ${d.code}`,
      'pharmacy/devices',
      {
        id: null,
        code: d.code,
        name: d.name,
        kind: d.kind,
        transport: 'Simulator',
        endpoint: null,
        pharmacyLocationId: location.id,
        vendorName: 'Simulated',
        acknowledgementTimeoutSeconds: 120,
      },
      `device-${d.code}`,
    );

    console.log(`  + device ${d.code} registered`);
  }
}

// ---- run ---------------------------------------------------------------------------------------

async function main() {
  console.log(`\nFilling the empty pharmacy screens against ${API_BASE}\n`);

  loadState();

  const login = await call('POST', 'auth/login', { username: ADMIN_USER, password: ADMIN_PASS });
  if (!login.ok) fail('login', login);
  token = login.payload.accessToken;
  console.log(`signed in as ${login.payload.username}`);

  console.log('\n[lookups]');
  const look = await lookups();

  await step('formulary', () => formulary(look));
  await step('alternatives', () => alternatives(look));
  await step('substitution rule', () => substitutionRule());
  await step('shortage', () => shortage(look));
  await step('clinical interventions', () => interventions(look));
  await step('decision-support rules', () => cdsRules());
  await step('high-alert and look-alike', () => highAlert(look));
  await step('acceptance policy', () => acceptancePolicy());
  await step('clean room', () => cleanRoom(look));
  await step('devices', () => devices(look));

  const failed = outcomes.filter((o) => !o.ok);

  console.log(`\n${outcomes.length - failed.length}/${outcomes.length} steps completed.`);

  if (failed.length > 0) {
    console.log('\nNot done:');
    for (const f of failed) console.log(`  ${f.label}: ${f.reason}`);
    process.exitCode = 1;
  }
}

await main();
