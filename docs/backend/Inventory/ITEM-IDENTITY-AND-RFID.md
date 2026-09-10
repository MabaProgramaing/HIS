# Item identity: GTIN, UDI, SSCC and RFID

How the inventory module identifies a *product*, a *unit*, and a *shipment* — and why each of those is
a different field rather than one string called "barcode".

This closes Phase 7 of the inventory status plan. Written for whoever next touches scanning,
receiving, or device traceability.

---

## The problem this replaced

`Item` had a single nullable `Barcode` string, matched literally. That is fine for a code the
hospital printed itself and wrong for everything else, for three separate reasons:

1. **The same product is printed several ways.** A unit carries an EAN-13, the supplier catalogue
   lists a GTIN-14, and an American supplier sends a UPC-A. They are the same key with different
   amounts of leading zero. Stored literally, a catalogue import and a unit scan of the same product
   do not recognise each other.
2. **A GTIN is check-digit protected and a free-text field is not.** The last digit of every GS1 key
   is a checksum whose entire purpose is to catch the transposition a human just made. Storing the
   value without checking it throws that away for free, and the resulting record scans as nothing for
   the rest of its life without ever looking wrong on screen.
3. **A UDI is not a barcode.** For a regulated device the identifier is a legal labelling
   requirement, it splits into a static and a dynamic half, and it is only decodable if you know
   which agency issued it.

---

## The four identifiers, and what each one identifies

| Field | Lives on | Identifies | Notes |
|---|---|---|---|
| `Item.Barcode` | Item | whatever somebody typed | Legacy, still matched literally. A hospital-printed label, a supplier reference. Deliberately unvalidated |
| `Item.Gtin` | Item | the **product**, globally | Normalised to 14 digits, check-digit validated, uniquely indexed |
| `Item.UdiDeviceIdentifier` + `UdiIssuingAgency` | Item | the **model** of a regulated device | The static half of a UDI. Under GS1 this equals the GTIN; under HIBCC and ISBT 128 it does not, which is why it is stored separately |
| `RfidTag.Epc` | RfidTag | one **physical tag** | Decoded once at registration into `DecodedGtin` / `DecodedSerial` |

The **UDI Production Identifier** — the dynamic half: lot, expiry, serial — is deliberately *not* on
`Item`, because it varies per unit on the shelf. It already lives on `StockLot` and `StockSerial`.
What the item records is which parts of it its labels must carry, and that is **derived** from the
tracking flags (`Item.RequiredProductionIdentifiers`) rather than stored a second time. A device
whose UDI promises a lot number while the item is not lot-tracked is a contradiction the database
should not be able to hold.

`SSCC` identifies a **shipment**, not a product, and is therefore not on `Item` at all — see below.

---

## GTIN normalisation, and why it is not cosmetic

`Gs1CheckDigit.NormaliseGtin` left-pads every valid GTIN to 14 digits. A UPC-A, an EAN-13 and a
GTIN-14 of the same product all normalise to the same string. That is the point: the stored form is
one shape, so the comparison is one exact match rather than a search across printed forms.

Two rules that are easy to get wrong:

- **The check-digit weights alternate from the *right*, not the left.** An implementation that starts
  from the left produces the correct answer for even-length keys and the wrong one for odd-length
  keys. It passes every GTIN-14 test anyone writes and fails on the EAN-13 printed on the box.
  `Gs1CheckDigitTests.TheCheckDigit_IsWeightedFromTheRight` pins both lengths for this reason.
- **An SSCC is 18 digits and a valid GS1 key, but it is not a GTIN.** Padding one into the other
  would silently turn a pallet identifier into a product identifier. `NormaliseGtin` rejects
  18-digit input outright.

`Gs1CheckDigit.EquivalentForms` gives the forms a stored GTIN may legitimately have been *registered*
as, so `ResolveScanQuery` can still match an item somebody registered by its EAN-13. It only ever
drops **leading zeros** — trimming a significant digit would produce a different, real product code
and resolve a scan to the wrong item.

---

## SSCC (AI 00) and logistics labels

AI 00 was previously parsed and then discarded into `Gs1ParseResult.UnrecognisedSegments`, so every
pallet label came back with "part of the code was not recognised". It is now `Gs1ParseResult.Sscc`.

`IsLogisticsUnit` — an SSCC with no GTIN — marks the case that matters: **that label is the shipment
wrapper, not a product.** Scanning it should look up a shipment, and reporting it as a failed item
lookup is the wrong answer to the right scan. The scan endpoint now says so explicitly instead.

This is also the prerequisite for ASN handling, which is the remaining Phase 6 item.

---

## RFID is not a faster barcode

This is the single most important thing to understand before changing anything under
`Features/Inventory/Rfid`.

A barcode is read once, deliberately, by a person pointing a scanner at a thing they intend to act
on. A portal reads **every tag that passes it**, unattended, several times a second — because a
trolley went past, because someone carried a box through, or because an over-powered antenna reached
through a plasterboard wall.

The consequences run through the whole design:

- **A read never moves stock.** `IngestRfidReadsCommand` writes an `RfidRead` and updates the tag's
  "last seen". It posts no `InventoryTransaction` and touches no `StockBalance`, and
  `RfidIngestionTests.Ingesting_reads_does_not_move_any_stock` exists to keep it that way. Deciding
  that stock actually moved is a deliberate act, and the transfer and picking commands already own it.
- **Ingestion is not audited as a user action.** It is machine-to-machine. Auditing every read would
  bury every real action a person took. `inventory:rfid:ingest` is in
  `IntentionallyUnassignedInventoryPermissions` alongside `inventory:integration:consume` for the same
  reason: a reader estate is a service account, not a job title.
- **One bad line never rejects the batch.** A reader cannot re-send a single read, so refusing the
  whole batch loses the good ones too. Each line stands or falls alone and the caller gets counts of
  both.
- **Reads arrive out of order.** Readers buffer. `RfidTag.Seen` ignores a sighting older than the one
  already recorded — otherwise a tag walks backwards through the building and nothing about the data
  looks wrong.
- **Unregistered tags are kept, not dropped.** An unregistered tag reading at a hospital door is
  exactly the thing worth looking at. `IsUnknownTag` and the `unknownTagsOnly` filter exist so the
  system is loudest about the case it should be loudest about.

---

## Decoding an EPC

`EpcDecoder` handles the two 96-bit schemes that matter here: **SGTIN-96** (header `0x30`, a product
plus a per-unit serial) and **SSCC-96** (header `0x31`, a pallet).

**An SGTIN does not contain a GTIN.** It contains a company prefix and an item reference, split at a
boundary named by a three-bit partition field, and the GTIN has to be rebuilt from them digit by
digit with a check digit computed at the end. The indicator digit rides at the **front of the item
reference**, not beside it — shift that by one and you produce a valid-looking GTIN for a different
product.

Because that failure mode is silent, two rules apply:

1. **Test vectors come from the GS1 standard, not from this decoder's own output.** A test written
   from the implementation proves the implementation is self-consistent and nothing else. The
   canonical vector is `3074257BF7194E4000001A85` → GTIN `80614141123458`, serial `6789`.
2. **An unimplemented header decodes to `EpcScheme.Unknown`, never to an approximation.** Guessing a
   partition table for a scheme we have not implemented is how you invent a GTIN. The tag is still
   stored and matched literally, which is honest.

---

## Where things are

| Area | Files |
|---|---|
| Check digit and normalisation | `Domain/Entities/Inventory/Gs1CheckDigit.cs` |
| Item identifiers | `Domain/Entities/Inventory/Item.cs` (`Gtin`, `UdiDeviceIdentifier`, `UdiIssuingAgency`, `SetGlobalIdentifiers`, `RequiredProductionIdentifiers`), `UdiIssuingAgency.cs`, `UdiProductionIdentifiers.cs` |
| Validation as a `Result` | `Application/Features/Inventory/Items/ItemGlobalIdentifierGuard.cs` — the domain throws on a bad GTIN, which is right, but an exception reaching a controller is a 500. This turns the same rules into a validation error first |
| GS1 parsing and SSCC | `Domain/Entities/Inventory/ItemBarcode.cs` (`Gs1Parser`, `Gs1ParseResult`) |
| EPC decoding | `Domain/Entities/Inventory/EpcDecoder.cs` |
| RFID entities | `Domain/Entities/Inventory/RfidTag.cs`, `RfidRead.cs` |
| RFID CQRS | `Application/Features/Inventory/Rfid/RfidFeature.cs` |
| API | `Presentation/GreenLand.API/Controllers/Inventory/RfidController.cs` |
| Frontend | `frontend/his-inventory/src/app/rfid/`, and `items/gtin.validator.ts` (the check digit again, client-side, so a mistyped GTIN is caught before the round trip) |
| Tests | `Domain.Tests/Inventory/{Gs1CheckDigitTests,ItemGlobalIdentifierTests,EpcDecoderTests,Gs1ParserTests}.cs`; `Application.Tests/Features/Inventory/Rfid/{RfidIngestionTests,RfidQueryTests}.cs` |

`RfidQueryTests` runs on `PostgresFixture` because both listings order by a `DateTimeOffset` and
SQLite cannot translate that — see [TESTING-WITH-POSTGRES.md](TESTING-WITH-POSTGRES.md).

---

## Still open

- **ASN.** SSCC is now captured, which was the prerequisite. The advance-ship-notice entity, its
  commands and its screen do not exist; the chain is still PO → GoodsReceipt.
- **Binding a tag to a lot or serial from the UI.** The command and the API accept it
  (`BindRfidTagCommand`); the screen currently only binds to an item.
- **RFID as an input to cycle counting.** A portal read tells you a tag is in a room. Turning that
  into "these are the items in this room" is a counting feature, not a reads feature, and belongs
  with cycle counts rather than here.
