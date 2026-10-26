# Enterprise PrimeNG Forms Framework — Final Architecture & Folder Structure

**Status:** Approved architecture / implementation blueprint  
**Platform:** Angular Reactive Forms + PrimeNG  
**Scope:** Architecture, folder layout, ownership, dependency rules, runtime behavior, and acceptance criteria  
**Excluded:** Executable code, component templates, API endpoints, and implementation snippets

## 1. Objective

Provide a reusable, independently consumable PrimeNG-based field library and a separate configurable Dynamic Form Framework. An application must be able to use the same field directly in any Angular page or through a dynamically rendered form. A central public service opens/manages forms; a rendering engine consumes configuration and registered extensions. Single Responsibility Principle (SRP) and dependency direction are mandatory.

The folder layout below is the **target architecture**, not a claim that these files already exist. Directories for optional field types or features can be created as they are implemented; their contractual location is defined here.

## 2. Approved architectural decisions

1. Every concrete field type has **one isolated folder**; never place two field types in one folder.
2. Every reusable field works standalone with Reactive Forms, without importing the Dynamic Form Engine, Dynamic Form Service, its registry, or a form-instance context.
3. Each field supports relevant value handling, validation/error display, loading, disabled, and readonly behavior in standalone and dynamic usage.
4. The public Form Service accepts typed configuration and manages a distinct form-instance handle. Runtime control is supported but optional for callers.
5. Presentation is separated into Dialog, Drawer, Page, and Inline adapters, with room for additional presentations.
6. Form modes are Create, Edit, and View. Form state, permissions, and readonly behavior are separate responsibilities.
7. Condition rules control visibility, required/disabled states, value reactions, and dependent loading. **Hidden values are retained in internal state/drafts and excluded from submission by default.** Hidden controls must not block submission validation.
8. API data sources support server search, filtering, sorting if needed, pagination, lazy load, loading states, and canceling stale requests. Fields do not implement endpoint-specific transport logic.
9. Built-in, custom, asynchronous, field-level, group-level, array-level, and cross-field validation are supported.
10. Layout is a responsive grid; visual sections do not automatically imply data groups.
11. Registries are independently extensible for fields, validators, actions, data sources, rules/behaviors, and presentations, including lazy registration/loading. This is not a remotely installable plugin system.
12. Nested FormGroup, FormArray, nested groups, repeatable sections, and reorder/add/remove actions are first-class capabilities.
13. Drafts are **Hybrid Local + Optional Server Sync**, with separated coordination, local storage, server sync, conflict detection, and cleanup.
14. Draft recovery has a **global default with per-form override**; accidental closure must preserve recoverable information according to policy.
15. Field display value, control value, and submitted value are distinct when necessary; field-specific value adapters are optional, not imposed on primitive fields.
16. Submission is a coordinated pipeline with separate validation, policy application, value transformation, request execution, response handling, and draft finalization.
17. Each open form gets an isolated instance identity, state, lifecycle, and draft scope; close is not equivalent to discard.
18. Configuration is typed, composable, versioned, and layered with explicit defaults and override precedence.

## 3. Final target folder structure

Names describe logical responsibilities. A directory may contain focused services, interfaces, types, tests, and documentation, but must not become a catch-all. Folders marked by examples are reserved architectural slots; implement only as required.

```text
shared/
└── forms/
    ├── README.md
    ├── public-api/
    │   ├── form-service/
    │   ├── form-instance-handle/
    │   ├── public-contracts/
    │   └── exports/
    │
    ├── contracts/
    │   ├── field/
    │   ├── configuration/
    │   ├── registry/
    │   ├── value/
    │   ├── state/
    │   ├── lifecycle/
    │   ├── rule/
    │   ├── validation/
    │   ├── data-source/
    │   ├── action/
    │   ├── submission/
    │   ├── presentation/
    │   ├── layout/
    │   ├── collection/
    │   ├── permissions/
    │   └── draft/
    │
    ├── fields/
    │   ├── field-core/
    │   │   ├── reactive-forms-integration/
    │   │   ├── field-state/
    │   │   ├── error-display/
    │   │   ├── accessibility/
    │   │   └── shared-field-ui/
    │   ├── text-field/
    │   ├── textarea-field/
    │   ├── number-field/
    │   ├── password-field/
    │   ├── autocomplete-field/
    │   ├── select-field/
    │   ├── multiselect-field/
    │   ├── checkbox-field/
    │   ├── checkbox-group-field/
    │   ├── radio-field/
    │   ├── toggle-field/
    │   ├── datepicker-field/
    │   ├── datetimepicker-field/
    │   ├── timepicker-field/
    │   ├── file-upload-field/
    │   ├── currency-field/
    │   ├── mask-field/
    │   ├── slider-field/
    │   └── field-registration/
    │
    ├── dynamic-form/
    │   ├── engine/
    │   │   ├── orchestration/
    │   │   ├── schema-composition/
    │   │   ├── control-tree-factory/
    │   │   ├── render-coordination/
    │   │   └── instance-context/
    │   ├── configuration/
    │   │   ├── form-definitions/
    │   │   ├── field-definitions/
    │   │   ├── defaults/
    │   │   ├── overrides/
    │   │   ├── normalization/
    │   │   ├── schema-versioning/
    │   │   └── schema-validation/
    │   ├── registries/
    │   │   ├── field-registry/
    │   │   ├── validator-registry/
    │   │   ├── action-registry/
    │   │   ├── data-source-registry/
    │   │   ├── behavior-registry/
    │   │   ├── presentation-registry/
    │   │   └── lazy-registration/
    │   ├── presentations/
    │   │   ├── dialog/
    │   │   ├── drawer/
    │   │   ├── page/
    │   │   ├── inline/
    │   │   └── presentation-host/
    │   ├── layout/
    │   │   ├── grid/
    │   │   ├── responsive-breakpoints/
    │   │   ├── sections/
    │   │   └── layout-renderer/
    │   ├── collections/
    │   │   ├── form-group/
    │   │   ├── form-array/
    │   │   ├── nested-form/
    │   │   ├── repeatable-section/
    │   │   ├── array-actions/
    │   │   └── item-identity/
    │   ├── state/
    │   │   ├── form-state/
    │   │   ├── field-state-coordination/
    │   │   ├── dirty-tracking/
    │   │   ├── initial-values/
    │   │   └── runtime-controller/
    │   ├── lifecycle/
    │   │   ├── open/
    │   │   ├── close/
    │   │   ├── destroy/
    │   │   ├── events/
    │   │   └── instance-management/
    │   ├── modes/
    │   │   ├── create/
    │   │   ├── edit/
    │   │   └── view/
    │   ├── permissions/
    │   │   ├── field-permissions/
    │   │   ├── action-permissions/
    │   │   └── readonly-behavior/
    │   ├── rules/
    │   │   ├── rule-evaluation/
    │   │   ├── dependency-tracking/
    │   │   ├── visibility/
    │   │   ├── availability/
    │   │   ├── required-state/
    │   │   ├── value-reactions/
    │   │   └── dependent-data-loading/
    │   ├── validation/
    │   │   ├── built-in/
    │   │   ├── custom/
    │   │   ├── asynchronous/
    │   │   ├── cross-field/
    │   │   ├── group-validation/
    │   │   ├── array-validation/
    │   │   ├── error-mapping/
    │   │   └── validation-coordination/
    │   ├── data-sources/
    │   │   ├── source-contracts/
    │   │   ├── local-source/
    │   │   ├── api-source/
    │   │   ├── pagination/
    │   │   ├── lazy-loading/
    │   │   ├── search-and-filtering/
    │   │   ├── request-cancellation/
    │   │   └── option-resolution/
    │   ├── values/
    │   │   ├── display-value/
    │   │   ├── control-value/
    │   │   ├── submission-value/
    │   │   ├── value-adapters/
    │   │   └── value-normalization/
    │   ├── actions/
    │   │   ├── action-definitions/
    │   │   ├── action-dispatcher/
    │   │   ├── save/
    │   │   ├── cancel/
    │   │   ├── reset/
    │   │   └── custom-actions/
    │   ├── submission/
    │   │   ├── submission-coordinator/
    │   │   ├── pre-submit-validation/
    │   │   ├── active-field-policy/
    │   │   ├── payload-building/
    │   │   ├── submission-transport/
    │   │   ├── response-handling/
    │   │   ├── concurrency-and-retries/
    │   │   └── post-submit-finalization/
    │   └── drafts/
    │       ├── draft-coordinator/
    │       ├── draft-state/
    │       ├── draft-identity/
    │       ├── autosave/
    │       ├── recovery/
    │       ├── policies/
    │       ├── retention-and-expiry/
    │       ├── schema-compatibility/
    │       ├── sensitive-field-exclusions/
    │       ├── local-persistence/
    │       │   ├── storage-contract/
    │       │   ├── indexeddb-adapter/
    │       │   └── serialization/
    │       ├── server-sync/
    │       │   ├── sync-contract/
    │       │   ├── server-adapter/
    │       │   ├── sync-queue/
    │       │   └── connectivity-awareness/
    │       ├── conflict-management/
    │       │   ├── version-tracking/
    │       │   ├── conflict-detection/
    │       │   └── conflict-resolution/
    │       └── cleanup/
    │
    ├── integration/
    │   ├── angular-providers/
    │   ├── primeng-theme-integration/
    │   └── application-adapters/
    │
    ├── testing/
    │   ├── field-contract-tests/
    │   ├── registry-tests/
    │   ├── engine-tests/
    │   ├── rules-and-validation-tests/
    │   ├── draft-recovery-tests/
    │   ├── synchronization-tests/
    │   ├── submission-tests/
    │   ├── nested-form-tests/
    │   └── accessibility-tests/
    │
    └── docs/
        ├── architecture/
        ├── usage-standalone-fields/
        ├── usage-dynamic-forms/
        ├── extension-guidelines/
        ├── draft-policy/
        └── testing-and-acceptance/
```

### 3.1 Folder discipline

- A field-type folder owns only its field's component, local models, field-specific integration, styles, and tests. For example, `autocomplete-field` must not host a generic Select component.
- `field-core` contains only truly shared field capabilities; it must not import concrete fields or the Dynamic Form Engine.
- `field-registration` holds registration descriptors/providers, **not** the implementation of the central registry.
- Registries define discovery/resolution and may register lazy loaders; they do not execute an action, validate a form, submit an HTTP request, or contain UI rendering logic.
- A folder is a responsibility boundary, not a requirement to create exactly one service per folder. Avoid needless wrappers and forwarding-only services.
- Nested folders inside `drafts` express storage/sync ownership; they do not authorize direct import cycles.

## 4. Ownership and interface boundaries

| Owner | Responsible for | Must not own |
| --- | --- | --- |
| `public-api` | Caller's opening/configuration API, instance control surface | Rendering and field-specific behavior |
| `contracts` | Stable types and interfaces shared across boundaries | Concrete adapters or PrimeNG implementation |
| `fields` | Self-contained field UI, input behavior, CVA/Reactive Forms integration, relevant errors/loading/disabled state | Dynamic Form Service, form-wide lifecycle, server-specific APIs |
| `engine` | Compose control tree, coordinate registered renderers and application services | Field implementation, network/storage transport, global mutable form state |
| `configuration` | Normalize, validate, version, and merge form definitions | Executing form actions |
| `registries` | Register and resolve extension capabilities | Business behavior execution |
| `presentations` | Dialog/Drawer/Page/Inline containers and presentation lifecycle bridge | Validation, payload transformation |
| `layout` | Responsive grid and visual grouping | Data tree semantics or business rules |
| `collections` | Nested control-tree semantics and repeatable UI coordination | Reusable primitive field internals |
| `state` | Mutable per-instance runtime state and tracked changes | Long-term draft persistence |
| `lifecycle` | Instance creation, close, destroy, hooks and event order | Treating close as submit/discard |
| `modes` | Create/Edit/View initial purpose and defaults | Permissions enforcement |
| `permissions` | UI access/readonly behavior based on supplied authorization decisions | Security authorization on the backend |
| `rules` | Evaluate conditions; request coordinated state changes | Direct control of PrimeNG widgets or transport |
| `validation` | Define, execute, aggregate, present validation results | Saving records |
| `data-sources` | Supply field option data and resolve selected labels | Owning forms or specific business endpoints |
| `values` | Map display/control/submission representations | Saving records |
| `actions` | Define and dispatch UI commands | Containing the complete submission pipeline |
| `submission` | Validate, construct and transmit payload, confirm outcome, trigger finalization | Owning primitive field rendering or draft storage |
| `drafts` | Autosave, policy, recovery, retention, sync and conflicts | Authoritative record submission |

## 5. Dependency rules

**Legal conceptual direction:** Application feature → Public API → Engine orchestration → contracts and injected capabilities. Dynamic rendering resolves reusable field implementations through the field registry. Concrete infrastructure adapters implement contracts and are provided at the application's composition root.

**Strict rules:**

1. Standalone field components import Angular/PrimeNG and shared field contracts/utilities only; no imports from `dynamic-form` are permitted.
2. Concrete field registration may reference fields and registry contracts; field implementations never reference their registrations.
3. The engine coordinates data-source, draft, submission, rules, and presentation services via contracts. Concrete transport/storage adapters must not import engine internals.
4. Presentation adapters receive a form instance/render contract; never create competing internal form engines.
5. Avoid module-level mutable instance state; service lifetimes must distinguish stateless singletons from per-form scoped state.
6. UI permissions do not replace backend authorization; API responses must still be authorized and validated server-side.
7. Registry registration and module loading must support lazy paths without requiring fields to import the engine.
8. Dependency cycles are forbidden, including indirect cycles through shared helper modules.

## 6. Runtime flow

1. Calling page creates typed form configuration, optionally with record identity, mode, presentation, data sources, actions, policies and draft options.
2. Central Form Service assigns an isolated form instance and returns its handle.
3. Configuration layer resolves global defaults → application defaults, if configured → form-specific overrides → explicitly supported field-level overrides. Sensitive or security-mandated restrictions may not be weakened by overrides.
4. Schema validation and version checks run; control tree is built with nested Group/Array support.
5. Applicable draft is discovered, compatibility checked, and recovery performed according to effective policy. Edit records are checked for version conflicts before an older draft is applied.
6. Engine resolves presentation, layout, and fields from registries; fields attach to controls, but do not need awareness of the engine.
7. Rule evaluation and validation coordination react to control changes; API options are fetched through data-source contracts with lazy/paginated behavior.
8. Draft coordinator tracks changed state, auto-saves locally and optionally synchronizes to server, subject to retention and sensitivity rules.
9. Actions are routed to their dedicated handlers. Submit requests pass through the submission pipeline and may update state but never silently erase unconfirmed work.
10. Close preserves drafts according to policy; explicit discard follows its separate confirmation/cleanup policy. Destroy releases subscriptions, outstanding requests, and per-instance resources.

## 7. Detailed behavior contracts

### 7.1 Field contract

Each field must work directly in an Angular page and in a dynamically rendered form. For suitable input controls, integrate through Angular's ControlValueAccessor; support external FormControl ownership, touched/dirty propagation, disabled/readonly where meaningful, and validation/error display. A field requiring remote options may receive a generic source contract, but must not need the Dynamic Form Service.

Autocomplete and similar controls distinguish the selected entity/ID, visible label, and submitted value. Edit and draft restore must be able to resolve the visible label from a stored identifier. Primitive fields may map values directly without an adapter.

### 7.2 Rules and hidden-field policy

Rules can alter visibility, disabled, readonly, required, or dependent data loading, with deterministic recalculation and cycle detection. Defaults: retain hidden values in memory and allowed drafts, exclude them explicitly from outbound payloads, and do not let hidden-only validation block submission. Policy must apply recursively through groups and arrays. Any support for configurable overrides must preserve the agreed default and be documented.

A conditional rule is not a substitute for backend validation or authorization.

### 7.3 Data-source contract

Supports local lists and backend-driven option loading, server-side pagination and filtering, debounced searching where relevant, request cancellation, async loading/error/empty states, mapping of API results to display options, and single-option lookup by identifier. Multiple field instances must not share unstable query state accidentally.

### 7.4 Validation contract

Supports synchronous, asynchronous, custom and built-in rules; cross-field, group and array validators; error mapping/messages; dependent validation; server-returned validation errors; and submission-time validation. When async validation is pending, avoid treating unknown validity as successful submission. Use scoped validation behavior for only the active field set.

### 7.5 Collections contract

A `FormSection` is visual; `FormGroup` structures values. `FormArray` structures repeated values; `RepeatableSection` renders them; `ArrayActions` manages insert/delete/reorder. Stable item identities and nested paths must survive reorder, validation, and draft recovery without remapping values to incorrect rows. Full nested and repeatable capabilities are first-class features.

### 7.6 Actions and submission contract

Action definitions and dispatch are separate from execution. Submission sequence: coordinate valid effective state → apply visibility and permission policy → normalize/transform values → create payload → execute injected transport → handle API response/errors → reconcile form state → finalize draft only after confirmed success. Failed or unconfirmed submission preserves drafts. Duplicate submissions require protection and idempotency when the backend supports it.

Cancel/close/reset/discard are distinct commands with explicitly differentiated data-retention effects.

### 7.7 Draft lifecycle and recovery contract

- Hybrid means local-first persistence plus optional server synchronization; it **does not** mean authoritative form submission can occur offline.
- Local storage uses a replaceable adapter (IndexedDB is the initial candidate). Server sync uses an independent contract and implementation.
- Draft scope includes authenticated user/tenant or equivalent scope, form definition identity/version, mode, target record when editing, and a stable draft identifier. Define behavior for multiple unsaved Create instances rather than letting them overwrite one another.
- Recovery is configurable per form with a global default. A suitable default is automatic restoration when compatibility and ownership are clear; otherwise prompt on ambiguity/conflict. An explicit discard must not be interpreted as accidental close.
- Auto-save writes after changes with a bounded debounce and flush strategy; warn that abrupt browser/process termination cannot guarantee the very last unsaved keystroke. User-facing save status distinguishes local save, queued sync, synced, and failed sync.
- Sync must handle offline/online transitions, version tokens, optimistic concurrency, retries, stale responses, and out-of-order operations. Never overwrite newer server or local data silently.
- Record edits may change remotely while drafts exist; detect and resolve data conflicts rather than blindly applying an older draft.
- Schema changes trigger compatible migration or a recovery choice; invalid legacy drafts must not be silently injected into the live form.
- Only delete a draft on confirmed successful authoritative submission, explicit discard, expiry under policy, or another documented lifecycle rule. Avoid late sync writes recreating deleted drafts.
- Drafts can contain sensitive information. Per-field and per-form exclusions, encryption where appropriate, retention limits, logout/user-switch isolation, and tenant isolation must be considered. IndexedDB itself is not a security boundary.

### 7.8 Instance lifecycle contract

Multiple forms can coexist. Each has its own configuration snapshot, control tree, runtime state, drafts, subscriptions, outstanding requests, and scoped services. The public instance handle can expose controlled updates, validation, save, reset and close actions as needed. Close, destroy, and discard are separate, ordered operations with documented events and cancellation hooks.

## 8. Configuration scope and precedence

Settings may exist at framework global defaults, application-wide overrides (optional), individual form definition, and individual field/section levels where meaningful. The resolver must use a predictable precedence and avoid merging incompatible objects blindly. Preserve immutable configuration snapshots per instance. Version definitions and reject unsupported contracts early with actionable diagnostics.

A form definition identifies mode, presentation, grid, sections, fields, nested groups/arrays, rules, validators, data sources, actions, submission contract, permission/readonly behavior, and draft/recovery/sync policies. All settings do not need to be explicitly provided for simple forms.

## 9. Architectural risk register and mitigations

| Risk | Mitigation |
| --- | --- |
| Circular imports between engine and fields | Contract boundaries + standalone field contract tests |
| Monolithic service with too many responsibilities | Separate orchestrator, registry, rule, state, action, submission and draft responsibilities |
| Excessive micro-services / forwarding wrappers | Create services only for independent lifecycle or business responsibility |
| Hidden values leaking in payload | Explicit recursive active-field payload filtering; do not rely only on Angular disabled state |
| Hidden validators incorrectly blocking submit | Active-field validation coordination |
| Data loss on close/reload | Local-first auto-save, explicit close vs discard semantics, retention rules |
| Data loss with sync conflicts | Revisions, conflict prompts/merge policies, no silent overwrite |
| Draft collision across users/forms | Stable scoped draft identities including instance/record context |
| Autocomplete selected ID without label | Option-by-ID resolution and explicit value representation |
| Repeatable row state mixing after reorder | Stable item keys, path tracking, array-specific tests |
| Dynamic control becoming a security boundary | Enforce authorization, validation and concurrency checks in backend |
| Too many fields loaded initially | Lazy registration and lazy component loading |
| Stale server response changes current options | Cancel/ignore obsolete requests and scope query state |

## 10. Implementation ordering (planning only; no code)

**Phase 1 — Contracts and standalone field foundations.** Define public contracts, CVA integration expectations, independent primitive and autocomplete fields, shared error/disabled/loading conventions. Gate: direct Angular usage never references Dynamic Form.

**Phase 2 — Engine and presentation.** Typed configuration, composition, registry resolution, grid rendering, Create/Edit/View semantics, Dialog/Drawer/Page/Inline presentation, per-instance state. Gate: the same field works identically directly and dynamically, in all presentations.

**Phase 3 — Rules, validation, data sources and values.** Conditional dependencies, Retain & Exclude, async/cross validation, paginated APIs, lazy loading, selected-option resolution, value adapters. Gate: conditional payloads and async data remain correct through edit, reload and field visibility changes.

**Phase 4 — Nested collections and submission.** Group/array/repeatable handling, stable item identities, action dispatcher and isolated submission pipeline. Gate: nested/reordered arrays submit correct values and failed submission preserves form state.

**Phase 5 — Draft subsystem.** Local autosave, global/per-form recovery, server sync, conflicts, schema migration, sensitive exclusions, cleanup. Gate: recovery works after accidental close/reload; conflicts do not overwrite newer data; successful authoritative submission finalizes drafts safely.

**Phase 6 — Verification and packaging.** Contract tests, accessibility, runtime-instance isolation, integration examples, documentation, circular dependency checks, performance tests on large forms. Gate: no field imports dynamic-form internals; registries can be extended without engine edits.

## 11. Definition of done

- [ ] Every field type is in its own dedicated folder.
- [ ] Standalone fields support required validation/error/loading/disabled behavior without Dynamic Form dependencies.
- [ ] Same field implementation works in standalone and dynamic usage.
- [ ] Dialog, Drawer, Page and Inline all use one engine via presentation adapters.
- [ ] Modes, state, permissions and readonly are independently modeled.
- [ ] Registry extension does not require engine modification; lazy loading is supported.
- [ ] Conditional visibility and recursive Retain & Exclude work correctly.
- [ ] Server data sources support lazy loading, filtering, pagination and stale request cancellation.
- [ ] Sync/async/cross/group/array validation work and do not allow invalid submit.
- [ ] Responsive grid supports visual sections independently from data groups.
- [ ] Nested groups and repeatable arrays support stable add/delete/reorder state.
- [ ] Value adapters properly handle display/control/submission values.
- [ ] Submission pipeline has independent execution stages and safe failure behavior.
- [ ] Local-first auto-save, configurable recovery, optional server sync and conflict resolution work.
- [ ] Sensitive draft fields and draft scopes are governed by explicit policy.
- [ ] Multiple form instances never leak state into one another.
- [ ] Tests and docs enforce dependency direction and all listed boundaries.

## 12. Deferred non-blocking implementation choices

Exact autosave debounce, expiration duration, UI copy for recovery/conflicts, date/locale display specifics, pagination page sizes, concrete backend draft API contract, encryption/key management, and per-application authorization integration are intentionally configurable engineering decisions. They **do not block** this folder architecture, but each requires a documented choice before relevant production rollout.

**Final review verdict:** No remaining architecture-level blocker to adopting this target structure. Keep SRP practical: folders separate distinct ownership, not individual lines of code.
