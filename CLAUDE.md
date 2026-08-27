# Global Development Rules

Mandatory policies for anyone (human or agent) developing this codebase:

1. **Structured Clinical Data Entry & Free-Text Restriction Policy** —
   [docs/global-rules/STRUCTURED_CLINICAL_DATA_ENTRY_POLICY.md](docs/global-rules/STRUCTURED_CLINICAL_DATA_ENTRY_POLICY.md).
   The EMR is a structured-data-first system: never introduce a free-text input for a value that
   can be modeled as reference/master data, an enumeration, a boolean, a number + unit, a
   date/time, or a relation. Free text is reserved for genuine narrative (notes, comments,
   findings descriptions). Reference data lives in admin-manageable, bilingual (Ar/En), soft-
   deactivating master tables; clinical forms select from them via searchable auto-complete and
   store identifiers, never display text.
