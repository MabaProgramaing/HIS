# Hospital map (building layout) — for teams building on it

The hospital building is in the system: floors, every labelled space, wall lines and plan images,
traced from the architect's plans (MOH-P01-24, Archicad sheets A.02–A.08, 1:100). EMR and Inventory
both show it as a 3D map. This page covers what exists and where a module plugs in.

## Data (`facility` schema)

| Table | What it holds |
|---|---|
| `facility.Buildings` | `Code` (`GLH`), en/ar name, plan source |
| `facility.Floors` | `Code` (`B3`…`F3`), `Level` (0 = ground, negative = basements), `ElevationM`, `HeightM` (3.6 m, assumed), plan image placement, `WallsJson` (`[[x1,y1,x2,y2],…]` m) |
| `facility.Spaces` | `Code` (floor + plan number, e.g. `F1-628`, unique in the building), `DrawingNumber` as printed, en/ar name, `Type` (enum `FacilitySpaceType`), `AreaM2`, `AnchorX/Y` (label position, m), `SourceNote` (what the plan did not state), `EmrRoomId` (ward rooms only) |

Coordinates are metres: x to the east, y to the south, as drawn, with one origin shared by every floor,
so a point on one floor sits above the same point on the floor below.

Seeded by `FacilityLayoutSeeder` from `Datasets/greenland-hospital-layout.json.gz` (regenerate it with
`tools/facility/build_greenland_layout.py <plans.pdf>`). The seeder runs in every environment and only
adds what is missing, by code.

## API

| Endpoint | Permission | Returns |
|---|---|---|
| `GET /api/v1/facility/layout[?building=GLH]` | `facility:map:read` | building, floors (with walls), spaces. A ward room's beds and their status are only included for a caller who also holds `emr:adt:read`. |
| `GET /api/v1/facility/floors/{floorId}/plan` | `facility:map:read` | the floor's plan image (`image/webp`) |

Plan images live in `GreenLand.API/FacilityPlans/{building}/` and are served only through that
endpoint, never as public files.

`facility:map:read` is granted to Administrator and to the six Inventory roles (Storekeeper,
Purchasing Officer, Purchasing Manager, Receiving & QA Inspector, Department Requester, Inventory
Controller). For those roles it is the one allowed non-inventory code
(`IdentitySeeder.InventoryRoleCrossModuleAllowance`, enforced by `InventoryRoleModelTests`). Assign it
to anyone else who should see the map, such as EMR ward staff, alongside `emr:adt:read` for bed status.

## Frontend

`<gl-hospital-map [wardBoardLink]="'/ward-board'" />` from `@greenland/his-shared`
(`lib/ui/hospital-map/`). It is the whole map: floor on/off switches, spacing, walls, search, room
details and the list fallback. three.js loads only when the map opens.

* **EMR:** `/emr/hospital-map` (`his-emr/src/app/facility/hospital-map.page.ts`).
* **Inventory:** `/inventory/hospital-map` (`his-inventory/src/app/hospital-map/hospital-map.page.ts`),
  in the Inventory frame and nav, gated by `facility:map:read`.
* **Text:** the map's words are under `hospitalMap.*` in each host app's `public/i18n/{en,ar}.json`.
  `shared/hospital-map-keys.spec.ts` in each app fails if one is missing.

## Linking inventory to the map (for the Inventory team)

The map is ready for inventory data. The physical link is the space code. A suggested shape:

1. **Where a store is.** Add `FacilitySpaceId` (nullable FK to `facility.Spaces`) to
   `inventory.Warehouses` and, if needed, to warehouse locations. Pick it in the warehouse form with a
   space search over `GET /facility/layout` (code + name, for example `B2-229 Bulk Storage`,
   `B1-317 Pharmacy`, `F1-613 Equipment Store`), and store the id, never the text.
2. **Show it on the map.** Return the inventory facts per space from an inventory endpoint (e.g. stock
   value, shortages, expiring lots per linked warehouse). Then let `gl-hospital-map` take an overlay
   input (`spaceCode → { color, label, badge }`) that the Inventory page fills. The map already
   colours markers per space. An overlay would replace that colour and add a line to the room
   details, so nothing inventory-specific moves into the shared component.
3. **Department deliveries.** A department requisition's destination can resolve to its space for a
   picking route or a "deliver to" pin.

Space types that are already storage-like: `Storage` (Bulk Storage, Equipment Store, Linen, Clean
Linen, Store), `Pharmacy` (Pharmacy, Medication rooms), `Utility` (Dirty Utility, Laundry, Medical
Gases, …).

## Open questions on the plans

* Each ward sheet says "20 Beds", but 17 beds are drawn on the First Floor and 15 on the Second.
* The First and Second Floor sheets share room numbers 601–643, so codes are floor-prefixed. A stamp
  reading 513 appears on F2 and one reading 630 on GF.
* Unlabelled bays were numbered 630 and 636, the nurse station uses 610, and the B1 east stair was
  numbered 304. Each of these carries a `SourceNote` and is flagged on the map.
* Floor height is assumed to be 3.6 m, because no sections were supplied.
