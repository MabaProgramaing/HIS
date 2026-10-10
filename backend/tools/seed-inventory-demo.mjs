// Fills the inventory screens that render empty, through the real API.
//
// InventorySeeder covers the catalogue and the stock behind it, but a dozen inventory pages have no
// rows at all on a fresh database -- shipping notices, purchase requisitions, RFQs and quotations,
// warehouse transfers, reservations, adjustments, manufacturers, RFID. An empty board and a broken
// board look identical, so none of those screens can be judged, let alone demonstrated.
//
// This goes through HTTP rather than the DbContext on purpose, the same way seed-ess-demo.mjs does:
// the validation, permissions, warehouse scoping and workflow rules a real caller meets are the ones
// exercised here, so a step that passes means the API genuinely supports it. It also means the
// documents arrive in believable states -- a purchase order is submitted and approved before a
// shipment is announced against it, because the API refuses it otherwise.
//
//   node backend/tools/seed-inventory-demo.mjs
//   API_BASE=http://localhost:5080 ADMIN_USER=admin ADMIN_PASS=admin123 node backend/tools/seed-inventory-demo.mjs
//
//   IDEMPOTENCY=off node backend/tools/seed-inventory-demo.mjs    # no Redis on this machine
//
// PREREQUISITE: run the API once in Development first, so InventorySeeder has created the items,
// suppliers, warehouses and units this builds on. The script says so and stops if they are missing,
// rather than inventing a second catalogue.
//
// ---- How re-running stays safe ------------------------------------------------------------------
//
// Not by searching for what it made last time. Most of these documents are numbered by the server,
// and the list endpoints return summary DTOs that drop exactly the free-text fields a marker could
// hide in: PurchaseRequisitionSummaryDto has no BusinessPurpose, InventoryAdjustmentSummaryDto no
// Note, RfqSummaryDto no Notes -- and CreatePurchaseOrderCommand has no text field at all. Matching
// on the list would therefore quietly create a second copy of everything on every run.
//
// So the ids are written to a state file beside this script, and each one is verified with a GET
// before being trusted. That handles both directions: run it twice and nothing is created, drop the
// database and the stale ids fail their GET and are rebuilt. The marker string still goes into the
// text fields it fits, but only so a human can see which rows came from here.
//
// Each POST also sends a stable Idempotency-Key, which is what protects a retry inside the API's own
// 24-hour replay window -- a different problem from re-running tomorrow, and the API already solves
// it if asked.
//
// ---- Fault tolerance ---------------------------------------------------------------------------
//
// One failing step prints why and the rest still run. A half-filled set of screens is worth more
// than an abort on the first endpoint whose shape has moved on, and the summary at the end says
// exactly which steps did not land.

import { readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const API_BASE = process.env.API_BASE ?? 'http://localhost:5080';
const ADMIN_USER = process.env.ADMIN_USER ?? 'admin';
const ADMIN_PASS = process.env.ADMIN_PASS ?? 'admin123';
const ROOT = `${API_BASE}/api/v1`;

/// Stamped into a text field wherever one exists, so a human can tell which rows came from here.
/// Never used to decide whether something already exists -- see the note above.
const MARK = 'DEMO-API';

/// IDEMPOTENCY=off drops the Idempotency-Key header.
///
/// The header is handled by IdempotentAttribute, which caches the response in Redis -- so on a
/// machine with no Redis running, every POST carrying it answers 500 while the same POST without it
/// succeeds. That is worth an opt-out rather than a puzzle: the key only buys replay safety inside
/// the API's 24-hour window, and the state file above is what actually makes re-running safe.
const USE_IDEMPOTENCY = process.env.IDEMPOTENCY !== 'off';

const STATE_FILE = fileURLToPath(new URL('./.seed-inventory-demo.state.json', import.meta.url));

let token = null;
let state = {};

function loadState() {
  try {
    state = JSON.parse(readFileSync(STATE_FILE, 'utf8'));
  } catch {
    state = {};
  }
}

function saveState() {
  writeFileSync(STATE_FILE, `${JSON.stringify(state, null, 2)}\n`);
}

/// An SSCC is 18 digits ending in a GS1 mod-10 check digit, and the API checks it rather than taking
/// the pallet label on trust. Weights run 3,1,3,1... leftwards from the rightmost data digit.
function sscc(seventeenDigits) {
  const digits = [...seventeenDigits].map(Number);
  const sum = digits.reduce((total, digit, index) => {
    const fromRight = digits.length - 1 - index;
    return total + digit * (fromRight % 2 === 0 ? 3 : 1);
  }, 0);

  return seventeenDigits + ((10 - (sum % 10)) % 10);
}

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

/// List endpoints are paged ({items,totalCount,...}) or bare arrays depending on the area.
const rows = (payload) => (Array.isArray(payload) ? payload : (payload?.items ?? []));

const why = (result) =>
  result.payload?.detail ?? result.payload?.title ?? String(result.payload ?? '').slice(0, 200);

function fail(step, result) {
  throw new Error(`${step} failed (HTTP ${result.status}): ${why(result)}`);
}

/// The created id, however the area chose to report it: a bare guid, {id}, or the whole record.
const createdId = (payload) =>
  typeof payload === 'string' ? payload : (payload?.id ?? payload?.value ?? null);

async function listRows(label, path) {
  const result = await call('GET', path);
  if (!result.ok) fail(`list ${label}`, result);
  return rows(result.payload);
}

/// True when a remembered id still resolves. The usual case: the area has a detail endpoint.
const byGet = (path) => async (id) => (await call('GET', path(id))).ok;

/// For the areas with no detail endpoint -- reservations is one -- existence has to be read off the
/// list instead.
const byList = (label, listPath, match) => async (id) =>
  (await listRows(label, listPath)).some((row) => row.id === id && match(row));

/// Create unless the id this script recorded last time is still live.
///
/// `exists` decides that. A false answer means the database was rebuilt under us, so the record is
/// made again rather than the run reporting a success nobody could see.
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

/// Master data with a natural key of its own needs no state: the code is the identity.
async function ensureByCode(label, listPath, code, createPath, payload, key) {
  const existing = (await listRows(label, listPath)).find((row) => row.code === code);

  if (existing) {
    console.log(`  = ${label} already there (${existing.id})`);
    return existing.id;
  }

  const created = await call('POST', createPath, payload, key);
  if (!created.ok) fail(`create ${label}`, created);

  const id = createdId(created.payload) ?? (await listRows(label, listPath)).find((row) => row.code === code)?.id ?? null;
  console.log(`  + ${label} created${id ? ` (${id})` : ''}`);
  return id;
}

/// POST, and give back the new id or throw with the server's own reason.
async function post(label, path, body, key) {
  const result = await call('POST', path, body, key);
  if (!result.ok) fail(label, result);
  return createdId(result.payload);
}

/// A workflow transition that may legitimately already have happened on an earlier run. Reports
/// rather than throws: "already approved" is the state we wanted, not a failure.
async function advance(id, path, action, key) {
  const moved = await call('POST', `${path}/${id}/${action}`, undefined, key);
  console.log(moved.ok ? `  > ${action}` : `  . ${action} skipped: ${why(moved)}`);
  return moved.ok;
}

// ---- one step at a time, and one failure does not end the run ----------------------------------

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
  const [items, suppliers, warehouses, uoms] = await Promise.all([
    listRows('items', 'inventory/items?pageSize=200'),
    listRows('suppliers', 'inventory/suppliers?pageSize=100'),
    listRows('warehouses', 'inventory/warehouses?pageSize=100'),
    listRows('units of measure', 'inventory/units-of-measure?pageSize=100'),
  ]);

  if (items.length === 0 || suppliers.length === 0 || warehouses.length === 0 || uoms.length === 0) {
    throw new Error(
      'The catalogue is empty. Run the API once with ASPNETCORE_ENVIRONMENT=Development so ' +
        'InventorySeeder creates the items, suppliers, warehouses and units this builds on -- ' +
        'this script deliberately does not create a second catalogue of its own.',
    );
  }

  const by = (list, code) => list.find((row) => row.code === code);
  const need = (list, code, kind) => {
    const row = by(list, code);
    if (!row) throw new Error(`${kind} ${code} is not on file`);
    return row;
  };

  console.log(
    `  resolved ${items.length} items, ${suppliers.length} suppliers, ` +
      `${warehouses.length} warehouses, ${uoms.length} units`,
  );

  return {
    item: (code) => need(items, code, 'item'),
    supplier: (code) => need(suppliers, code, 'supplier'),
    // A store that is not there is worth falling back on rather than failing the step: the
    // destination of a transfer matters less than having a transfer to look at.
    warehouse: (code) => by(warehouses, code) ?? warehouses[0],
    uom: (code) => by(uoms, code) ?? uoms[0],
  };
}

/// Requisitions are facility-scoped and nothing in the repository seeds a facility, so this creates
/// the same organisation and facility seed-ess-demo.mjs does -- same codes, so the two scripts
/// compose instead of each making its own.
async function facility() {
  const existing = await listRows('inventory facilities', 'inventory/facilities');

  if (existing.length > 0) {
    console.log(`  = facility already there (${existing[0].id})`);
    return existing[0].id;
  }

  const organizationId = await ensureByCode(
    'organization GL',
    'hr/organizations',
    'GL',
    'hr/organizations',
    { code: 'GL', name: 'GreenLand Health', arabicName: 'غرين لاند الصحية', legalName: 'GreenLand Health', country: 'PS' },
    'org-gl',
  );

  return ensureByCode(
    'facility GLH-01',
    'hr/facilities',
    'GLH-01',
    'hr/facilities',
    {
      organizationId,
      code: 'GLH-01',
      name: 'GreenLand Hospital',
      type: 'Hospital',
      arabicName: 'مستشفى غرين لاند',
      country: 'PS',
    },
    'fac-glh01',
  );
}

// ---- the steps ---------------------------------------------------------------------------------

async function manufacturers() {
  const wanted = [
    { code: 'MFR-NOVA', name: 'NovaMed Devices', arabicName: 'نوفاميد للأجهزة', country: 'DE' },
    { code: 'MFR-ATLAS', name: 'Atlas Pharmaceuticals', arabicName: 'أطلس للصناعات الدوائية', country: 'IN' },
    { code: 'MFR-ORION', name: 'Orion Surgical', arabicName: 'أوريون الجراحية', country: 'TR' },
  ];

  for (const m of wanted) {
    await ensureByCode(
      `manufacturer ${m.code}`,
      'inventory/manufacturers?pageSize=100',
      m.code,
      'inventory/manufacturers',
      m,
      `mfr-${m.code}`,
    );
  }
}

/// A requisition asks procurement to buy; it never moves stock. Two of them -- one left as a draft
/// and one submitted and awaiting a decision -- so the list shows both halves of the lifecycle and
/// the pending-approval badge has something to count.
async function requisitions(look, facilityId) {
  const department = look.warehouse('ER');
  const uom = look.uom('EA');

  const line = (code, quantity, cost, urgency) => ({
    itemId: look.item(code).id,
    quantity,
    requestedUomId: uom.id,
    estimatedUnitCost: cost,
    requiredByDate: daysFromNow(21),
    justification: 'Routine replenishment of ward consumables.',
    urgency,
    specNotes: null,
    preferredSupplierId: null,
    costCenterRef: 'CC-ER',
    budgetRef: 'BUD-2026-ER',
  });

  await once('requisition-draft', 'requisition (left as a draft)', {
    exists: byGet((id) => `inventory/requisitions/${id}`),
    create: () =>
      post(
        'create the draft requisition',
        'inventory/requisitions',
        {
          facilityId,
          departmentWarehouseId: department.id,
          businessPurpose: `Emergency department quarterly top-up [${MARK}:req-01]`,
          priority: 'Routine',
          lines: [line('ITM-GLOVE-M', 40, 28.5, 'Routine'), line('ITM-SYR-5ML', 25, 19.0, 'Routine')],
        },
        'req-01',
      ),
  });

  const submittedId = await once('requisition-submitted', 'requisition (submitted)', {
    exists: byGet((id) => `inventory/requisitions/${id}`),
    create: () =>
      post(
        'create the submitted requisition',
        'inventory/requisitions',
        {
          facilityId,
          departmentWarehouseId: department.id,
          businessPurpose: `Theatre pack shortfall, urgent [${MARK}:req-02]`,
          priority: 'Urgent',
          lines: [line('ITM-SUTURE-30', 12, 140.0, 'Urgent'), line('ITM-SCALPEL', 8, 65.0, 'Routine')],
        },
        'req-02',
      ),
  });

  if (submittedId) await advance(submittedId, 'inventory/requisitions', 'submit', 'req-02-submit');

  return submittedId;
}

/// An RFQ out to three suppliers with two of them quoting, which is what the side-by-side comparison
/// grid needs before it can show anything at all.
async function rfqAndQuotations(look, sourceRequisitionId) {
  const uom = look.uom('EA');

  const rfqId = await once('rfq', 'RFQ', {
    exists: byGet((id) => `inventory/rfqs/${id}`),
    create: () =>
      post(
        'create the RFQ',
        'inventory/rfqs',
        {
          sourceRequisitionId: sourceRequisitionId ?? null,
          responseDueDate: daysFromNow(10),
          notes: `Theatre pack shortfall, three suppliers invited [${MARK}:rfq-01]`,
          lines: [
            { itemId: look.item('ITM-SUTURE-30').id, quantity: 12, uomId: uom.id, specNotes: 'Absorbable, 3-0', sourceRequisitionLineId: null },
            { itemId: look.item('ITM-SCALPEL').id, quantity: 8, uomId: uom.id, specNotes: 'No.15, sterile', sourceRequisitionLineId: null },
          ],
          supplierIds: ['SUP-GULF', 'SUP-SAFECARE', 'SUP-PHARMA'].map((code) => look.supplier(code).id),
        },
        'rfq-01',
      ),
  });

  if (!rfqId) throw new Error('the RFQ id was not reported, so no quotation can be captured against it');

  await advance(rfqId, 'inventory/rfqs', 'send', 'rfq-01-send');

  // Only the detail carries the RFQ's own line ids, and a quotation quotes against those.
  const detail = await call('GET', `inventory/rfqs/${rfqId}`);
  if (!detail.ok) fail('read the RFQ back', detail);

  const rfqLines = detail.payload?.lines ?? [];
  if (rfqLines.length === 0) throw new Error('the RFQ came back with no lines, so there is nothing to quote');

  const quotes = [
    { supplier: 'SUP-GULF', prices: [138.0, 61.5], lead: 7, ref: 'GQ-5521', discount: null },
    { supplier: 'SUP-SAFECARE', prices: [144.25, 58.0], lead: 4, ref: 'SC-8890', discount: 2.5 },
  ];

  for (const [index, quote] of quotes.entries()) {
    const key = `quotation-${index + 1}`;

    await once(key, `quotation from ${quote.supplier}`, {
      exists: byGet((id) => `inventory/quotations/${id}`),
      create: () =>
        post(
          `capture the quotation from ${quote.supplier}`,
          'inventory/quotations',
          {
            requestForQuotationId: rfqId,
            supplierId: look.supplier(quote.supplier).id,
            currency: 'ILS',
            validFrom: daysFromNow(0),
            validUntil: daysFromNow(30),
            leadTimeDays: quote.lead,
            paymentTerms: 'Net 30',
            deliveryTerms: 'DDP hospital store',
            taxPercent: 16,
            discountPercent: quote.discount,
            supplierReference: `${quote.ref} [${MARK}:${key}]`,
            lines: rfqLines.map((rfqLine, i) => ({
              rfqLineId: rfqLine.id,
              itemId: rfqLine.itemId,
              quantity: rfqLine.quantity,
              unitPrice: quote.prices[i] ?? quote.prices[0],
              isAvailable: true,
              notes: null,
            })),
          },
          key,
        ),
    });
  }
}

/// A purchase order walked forward to approved and then announced against. The API refuses a
/// shipment on an order still in Draft, Submitted, PendingExternalApproval or Cancelled, which is
/// exactly the kind of rule going through HTTP gets right for free.
async function purchaseOrderAndAsn(look) {
  const poId = await once('purchase-order', 'purchase order', {
    exists: byGet((id) => `inventory/purchase-orders/${id}`),
    create: () =>
      post(
        'create the purchase order',
        'inventory/purchase-orders',
        {
          supplierId: look.supplier('SUP-GULF').id,
          warehouseId: look.warehouse('MAIN').id,
          lines: [
            { itemId: look.item('ITM-MASK-SURG').id, orderedQuantity: 120, unitCost: 22.4 },
            { itemId: look.item('ITM-BANDAGE').id, orderedQuantity: 80, unitCost: 9.75 },
          ],
        },
        'po-01',
      ),
  });

  if (!poId) throw new Error('the purchase order id was not reported, so no shipment can be announced');

  await advance(poId, 'inventory/purchase-orders', 'submit', 'po-01-submit');
  await advance(poId, 'inventory/purchase-orders', 'approve', 'po-01-approve');

  const poDetail = await call('GET', `inventory/purchase-orders/${poId}`);
  if (!poDetail.ok) fail('read the purchase order back', poDetail);

  const poLines = poDetail.payload?.lines ?? [];
  if (poLines.length === 0) throw new Error('the purchase order came back with no lines, so an ASN cannot reference any');

  const asnId = await once('asn', 'shipping notice', {
    exists: byGet((id) => `inventory/asns/${id}`),
    create: () =>
      post(
        'create the shipping notice',
        'inventory/asns',
        {
          purchaseOrderId: poId,
          expectedArrivalDate: daysFromNow(4),
          // The marker goes in the carrier reference because that is the one the list returns.
          carrierReference: `TRK-4471920 [${MARK}]`,
          supplierReference: 'ASN-GULF-0031',
          notes: 'Two pallets, one temperature-neutral.',
          lines: poLines.slice(0, 2).map((line, i) => ({
            purchaseOrderLineId: line.id,
            announcedQuantity: line.orderedQuantity,
            sscc: sscc(`0037654321000000${i + 1}`),
            lotNumber: `LOT-ASN-${i + 1}`,
            expiryDate: daysFromNow(540),
          })),
        },
        'asn-01',
      ),
  });

  if (asnId) await advance(asnId, 'inventory/asns', 'announce', 'asn-01-announce');
}

async function warehouseTransfer(look) {
  await once('warehouse-transfer', 'warehouse transfer', {
    exists: byGet((id) => `inventory/warehouse-transfers/${id}`),
    create: () =>
      post(
        'create the warehouse transfer',
        'inventory/warehouse-transfers',
        {
          sourceWarehouseId: look.warehouse('MAIN').id,
          destinationWarehouseId: look.warehouse('ER').id,
          referenceNumber: `WT-${MARK}-01`,
          lines: [
            { itemId: look.item('ITM-GLOVE-M').id, quantity: 20 },
            { itemId: look.item('ITM-MASK-SURG').id, quantity: 30 },
          ],
        },
        'wt-01',
      ),
  });
}

/// Three reservations of different kinds, because the list exists to show that stock on hand and
/// stock available are not the same number.
async function reservations(look) {
  const warehouse = look.warehouse('MAIN');

  const wanted = [
    { key: 'reservation-patient', item: 'ITM-NACL09', quantity: 12, type: 'Patient', strength: 'Hard', note: 'Held for an admitted patient' },
    { key: 'reservation-procedure', item: 'ITM-SUTURE-30', quantity: 4, type: 'Procedure', strength: 'Hard', note: 'Theatre list tomorrow' },
    { key: 'reservation-department', item: 'ITM-GAUZE', quantity: 25, type: 'DepartmentRequest', strength: 'Soft', note: 'Ward request, soft hold' },
  ];

  for (const r of wanted) {
    await once(r.key, `reservation (${r.type})`, {
      // No detail endpoint on reservations, so the list answers it -- and the marker this script
      // writes into sourceReferenceType is what tells its own rows apart from a real hold.
      exists: byList('reservations', 'inventory/reservations?pageSize=200', (row) => row.sourceReferenceType === MARK),
      create: () =>
        post(
          `create the ${r.type} reservation`,
          'inventory/reservations',
          {
            itemId: look.item(r.item).id,
            warehouseId: warehouse.id,
            quantity: r.quantity,
            type: r.type,
            strength: r.strength,
            sourceReferenceType: MARK,
            expiresAt: new Date(Date.now() + 7 * 864e5).toISOString(),
            notes: `${r.note} [${MARK}:${r.key}]`,
          },
          r.key,
        ),
    });
  }
}

/// One adjustment taken all the way to posted, so the page shows a finished document rather than a
/// permanent draft and the ledger carries the correction.
async function adjustment(look) {
  const id = await once('adjustment', 'inventory adjustment', {
    exists: byGet((id) => `inventory/adjustments/${id}`),
    create: () =>
      post(
        'create the inventory adjustment',
        'inventory/adjustments',
        {
          warehouseId: look.warehouse('MAIN').id,
          note: `Two bottles broken in handling, written off [${MARK}:adj-01]`,
          lines: [
            {
              itemId: look.item('ITM-ALCOHOL').id,
              locationId: null,
              stockLotId: null,
              stockStatus: 'Available',
              beforeQuantity: 12,
              afterQuantity: 10,
              // One of AdjustmentReasonCodes.All -- the API checks it against that list.
              reasonCode: 'DAMAGE_FOUND',
              valueImpact: -34.5,
              note: 'Two bottles broken in handling.',
            },
          ],
        },
        'adj-01',
      ),
  });

  if (!id) return;

  // Draft -> proposed -> authorised -> posted. A real hospital uses different people for the last
  // two; one admin account is enough to fill the screen.
  await advance(id, 'inventory/adjustments', 'propose', 'adj-01-propose');
  await advance(id, 'inventory/adjustments', 'authorize', 'adj-01-authorize');
  await advance(id, 'inventory/adjustments', 'post', 'adj-01-post');
}

/// Tags on the two items worth following individually, and a portal read so the reads list is not
/// empty either. The EPC is the natural key, so this needs no remembered state.
async function rfid(look) {
  const tagged = [
    { epc: `urn:epc:id:sgtin:0614141.812345.${MARK}-1`, item: 'ITM-SUTURE-30', key: 'rfid-01' },
    { epc: `urn:epc:id:sgtin:0614141.812345.${MARK}-2`, item: 'ITM-ORTHO-PLATE', key: 'rfid-02' },
  ];

  const existing = await listRows('RFID tags', 'inventory/rfid/tags?pageSize=100');

  for (const tag of tagged) {
    // The API stores an EPC upper-cased, so a case-sensitive comparison here reported every tag as
    // missing and then got a 409 registering it again.
    if (existing.some((row) => row.epc?.toUpperCase() === tag.epc.toUpperCase())) {
      console.log(`  = tag ${tag.key} already there`);
      continue;
    }

    await post(`register tag ${tag.key}`, 'inventory/rfid/tags', { epc: tag.epc, itemId: look.item(tag.item).id }, tag.key);
    console.log(`  + tag ${tag.key} registered`);
  }

  // inventory:rfid:ingest is held by no job title on purpose -- "reader estates post their own
  // sightings; a person never submits a batch of RFID reads" -- but the Administrator role holds
  // the whole catalogue, so an admin token carries it.
  const read = await call(
    'POST',
    'inventory/rfid/reads',
    {
      readerCode: `${MARK}-PORTAL-1`,
      warehouseId: look.warehouse('MAIN').id,
      reads: tagged.map((t) => ({ epc: t.epc, readAt: new Date().toISOString(), signalStrength: -52 })),
    },
    'rfid-read-01',
  );
  console.log(read.ok ? '  + a portal read recorded' : `  . read skipped: ${why(read)}`);
}

// ---- run ---------------------------------------------------------------------------------------

async function main() {
  console.log(`\nFilling the empty inventory screens against ${API_BASE}\n`);

  loadState();

  const login = await call('POST', 'auth/login', { username: ADMIN_USER, password: ADMIN_PASS });
  if (!login.ok) fail('login', login);
  token = login.payload.accessToken;
  console.log(`signed in as ${login.payload.username}`);

  console.log('\n[lookups]');
  const look = await lookups();

  let facilityId = null;
  await step('facility', async () => {
    facilityId = await facility();
  });

  await step('manufacturers', () => manufacturers());

  let requisitionId = null;
  await step('purchase requisitions', async () => {
    if (!facilityId) throw new Error('no facility, and a requisition is facility-scoped');
    requisitionId = await requisitions(look, facilityId);
  });

  await step('RFQ and quotations', () => rfqAndQuotations(look, requisitionId));
  await step('purchase order and shipping notice', () => purchaseOrderAndAsn(look));
  await step('warehouse transfer', () => warehouseTransfer(look));
  await step('stock reservations', () => reservations(look));
  await step('inventory adjustment', () => adjustment(look));
  await step('RFID tags and reads', () => rfid(look));

  const failed = outcomes.filter((o) => !o.ok);

  console.log(`\n${outcomes.length - failed.length}/${outcomes.length} steps completed.`);

  if (failed.length > 0) {
    console.log('\nNot done:');
    for (const f of failed) console.log(`  ${f.label}: ${f.reason}`);
    process.exitCode = 1;
  }
}

await main();
