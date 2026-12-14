// Pure scenario-step policy (the wiring.js analog for scenarios): the closed kind catalog, per-kind
// structural validation (mirrors Vion.Dale.DevHost/Scenarios/ScenarioFile.cs StructuralErrors), value
// coercion, and Block.Property / contract / struct-field enumeration from a /api/configuration payload.
// No DOM / Vue / store / fetch — node-testable (scenario-forms.test.mjs). The SERVER's StructuralErrors
// is authoritative; this is the advisory client mirror + the editor's field specs.

// The seven closed step shapes, in ScenarioStep.Kind discriminator order. Adding a kind is a four-site
// change (C# model+runner, CLI ScenarioFileChecks, JSON schema, this catalog) — do not fork the order.
export const KINDS = {
    set:                   { label: 'set',                  field: 'set',                  setupOk: true,  assert: false },
    serviceProviderSet:    { label: 'serviceProviderSet',   field: 'serviceProviderSet',   setupOk: true,  assert: false },
    serviceProviderExpect: { label: 'serviceProviderExpect', field: 'serviceProviderExpect', setupOk: false, assert: true },
    waitUntil:             { label: 'waitUntil',            field: 'waitUntil',            setupOk: false, assert: true },
    expect:                { label: 'expect',               field: 'expect',               setupOk: false, assert: true },
    advance:               { label: 'advance',              field: 'advance',              setupOk: false, assert: false },
    settle:                { label: 'settle',               field: 'settle',               setupOk: false, assert: false },
};

export const STEP_KIND_IDS = Object.keys(KINDS);
export const SETUP_KIND_IDS = STEP_KIND_IDS.filter(k => KINDS[k].setupOk);

// Which closed shape a step object is — exactly the C# ScenarioStep.Kind logic (first non-null field wins).
export function kindOf(step) {
    for (const id of STEP_KIND_IDS) {
        if (step && step[id] != null) return id;
    }
    return 'unknown';
}

// ---------------------------------------------------------------------------
// Config enumeration — Block.Property paths, struct fields, contract refs
// ---------------------------------------------------------------------------

// True when a service member is writable (mirrors format.js isWritable: schema.readOnly === true → read-only).
function writable(item) { return !(item && item.schema && item.schema.readOnly === true); }

// Block.Property paths from a config, de-duplicated by name (a dual-annotated member — both a
// [ServiceProperty] and a [ServiceMeasuringPoint] — appears once; the server gates them as two streams
// server-side, but the editor offers one path). writableOnly excludes read-only props + all measuring
// points (for `set`); otherwise every observable member is offered (for expect / waitUntil / watch).
//
// Wire shape (confirmed against ConfigurationOutput.cs + components.js):
//   config.logicBlocks[].name, .services[].serviceProperties[], .services[].serviceMeasuringPoints[]
//   member.identifier, member.schema.readOnly
export function propertyPaths(config, { writableOnly } = {}) {
    const seen = new Set();
    const out = [];
    for (const lb of (config && config.logicBlocks) || []) {
        for (const svc of lb.services || []) {
            const members = [
                ...(svc.serviceProperties || []),
                ...(writableOnly ? [] : (svc.serviceMeasuringPoints || [])),
            ];
            for (const m of members) {
                if (writableOnly && !writable(m)) continue;
                const path = `${lb.name}.${m.identifier}`;
                if (seen.has(path)) continue;
                seen.add(path);
                out.push(path);
            }
        }
    }
    return out;
}

// The struct field paths (Block.Property.Field) for a struct-typed member, or [] if it isn't a struct.
// The runner's ScenarioResolver already resolves these (ResolvedProperty.FieldPath).
export function structFieldPaths(config, path) {
    const member = findMember(config, path);
    const props = member && member.schema && member.schema.properties;
    return props ? Object.keys(props).map(f => `${path}.${f}`) : [];
}

// {logicBlock, contract} for every LogicBlockContract entry (lb.contracts[]).
// Wire shape confirmed: contracts are on the LogicBlock (not Service); field is `matchingContractType`.
export function contractRefs(config) {
    const out = [];
    for (const lb of (config && config.logicBlocks) || []) {
        for (const c of lb.contracts || []) out.push({ logicBlock: lb.name, contract: c.identifier });
    }
    return out;
}

// The contract node the host exported for a {logicBlock, contract} ref, or null when this config has no
// such contract (an unknown target is the server's error to name, not the annotation readers' below).
function findContract(config, ref) {
    if (!ref || !ref.logicBlock || !ref.contract) return null;
    for (const lb of (config && config.logicBlocks) || []) {
        if (lb.name !== ref.logicBlock) continue;
        for (const c of lb.contracts || []) if (c.identifier === ref.contract) return c;
    }
    return null;
}

// The scalar leaves a serviceProviderExpect `field` may address on a contract's outbound command — the
// `scenarioOutputFields` annotation the host writes from the handler's [ScenarioWire] (see
// Vion.Dale.DevHost/Scenarios/ScenarioWireFields.cs). EMPTY means the command is a single value with no
// addressable field; null means the host could not describe it, so the editor offers no opinion.
export function contractOutputFields(config, ref) {
    const c = findContract(config, ref);
    const fields = c && c.annotations && c.annotations.scenarioOutputFields;
    return Array.isArray(fields) ? fields : null;
}

// The sibling `scenarioInputFields` annotation — the leaves of the inbound a serviceProviderSet delivers.
// Its PRESENCE is what makes a contract drivable at all (the runner's gate), so this returns null both for
// a contract with no declared inbound and for one this config does not carry; the caller distinguishes.
export function contractInputFields(config, ref) {
    const c = findContract(config, ref);
    const fields = c && c.annotations && c.annotations.scenarioInputFields;
    return Array.isArray(fields) ? fields : null;
}

// Resolve "Block.Property" (two-segment) to its member object (for schema / struct lookups). Ambiguous
// Block.Service.Property is out of scope for v1 enumeration (the picker emits the 2-seg form).
function findMember(config, path) {
    const [block, prop] = String(path).split('.');
    for (const lb of (config && config.logicBlocks) || []) {
        if (lb.name !== block) continue;
        for (const svc of lb.services || []) {
            const m = [...(svc.serviceProperties || []), ...(svc.serviceMeasuringPoints || [])].find(x => x.identifier === prop);
            if (m) return m;
        }
    }
    return null;
}
export { findMember };

// Flattened, alphabetically-sorted name paths for an autocomplete (datalist) picker. `mode` selects what
// the field is for, so a struct member expands the right way:
//   'set'    → writable WHOLE properties (a writable struct is set whole via the value editor — no leaves)
//   'assert' → every observable; a struct descends to its scalar FIELD leaves only (a whole struct is not
//              comparable — mirrors the runner's RejectWholeStructTarget), for expect / waitUntil
//   'watch'  → every observable: the whole property AND its struct field leaves (watch can sample either)
// Sorting is locale-aware so the long dropdowns the energy topologies produce read alphabetically.
export function pathOptions(config, mode) {
    const out = [];
    for (const path of propertyPaths(config, { writableOnly: mode === 'set' })) {
        const fields = structFieldPaths(config, path);
        if (!fields.length || mode === 'set') {
            out.push(path);
        }
        else {
            if (mode === 'watch') out.push(path);
            for (const f of fields) out.push(f);
        }
    }
    return out.sort((a, b) => a.localeCompare(b));
}

// ---------------------------------------------------------------------------
// Advisory mirror of ScenarioStep.StructuralErrors(setupOnlyShapes). The SERVER is authoritative (PUT
// Save re-runs the real thing); this is for inline editor feedback. `hasValue` distinguishes an explicit
// value (incl. null) from an absent one — the editor passes value !== undefined. `config` is optional and
// only enables the checks that need the host's view (today: the serviceProviderExpect field selector).
export function stepErrors(step, setupOnly, config) {
    const errors = [];
    const shapes = STEP_KIND_IDS.filter(id => step && step[id] != null);
    if (shapes.length !== 1) {
        errors.push('a step is exactly one of ' + STEP_KIND_IDS.join(' / '));
        return errors;
    }
    const kind = shapes[0];
    if (setupOnly && !KINDS[kind].setupOk) {
        errors.push('setup entries stage state (set / serviceProviderSet) — waits, expects, output asserts, and time steps belong in steps');
        return errors;
    }
    if (kind === 'set') {
        if (!String(step.set).trim()) errors.push('set: empty name path');
        if (step.value === undefined) errors.push('set requires value (use an explicit null to write null)');
    }
    if (kind === 'serviceProviderSet') {
        const r = step.serviceProviderSet || {};
        if (!r.logicBlock || !r.contract) errors.push('serviceProviderSet: logicBlock and contract are required');
        if (step.value === undefined) errors.push('serviceProviderSet requires value');
        driveErrors(r, config).forEach(e => errors.push(e));
    }
    if (kind === 'expect' || kind === 'waitUntil') {
        const a = step[kind] || {};
        if (!String(a.property || '').trim()) errors.push(kind + ': property is required');
    }
    if (kind === 'serviceProviderExpect') {
        const a = step.serviceProviderExpect || {};
        if (!a.logicBlock || !a.contract) errors.push('serviceProviderExpect: logicBlock and contract are required');
        if (a.field != null && String(a.field).split('.').some(seg => !seg.trim())) {
            errors.push('serviceProviderExpect.field is not a field path (a wire key, optionally dotted through a nested struct)');
        }
        else fieldErrors(a, config).forEach(e => errors.push(e));
    }
    return errors;
}

// The config-dependent half of the serviceProviderSet check, mirroring ScenarioResolver's drive gate: a
// contract is drivable exactly when its handler declares a [ScenarioWire] Inbound, which the host surfaces
// as `scenarioInputFields`. With no config, or a contract this config does not carry, the check stands down
// — the row is judged by the server on save.
function driveErrors(ref, config) {
    if (!config || !findContract(config, ref)) return [];
    if (contractInputFields(config, ref) !== null) return [];
    return [`serviceProviderSet: contract '${ref.contract}' cannot be driven — nothing declares an inbound wire struct for it; ` +
            'assert what the block writes on it with serviceProviderExpect'];
}

// The config-dependent half of the serviceProviderExpect check, mirroring ScenarioResolver's
// ResolveAssertField: a multi-field command must be asserted one scalar at a time (a whole command is not
// comparable — asserting it is what let notEquals pass having compared nothing), a single-value output takes
// no field, and a misspelled field is named against what is available. With no config, or a contract the
// host could not describe, the check stands down exactly as the resolver's does.
function fieldErrors(assert, config) {
    const available = config ? contractOutputFields(config, assert) : null;
    if (available === null) return [];
    const field = assert.field;
    if (field == null || field === '') {
        return available.length
            ? [`serviceProviderExpect: contract '${assert.contract}' writes a multi-field command \u2014 assert one scalar with 'field' (available: ${available.join(', ')})`]
            : [];
    }
    if (!available.length) {
        return [`serviceProviderExpect: contract '${assert.contract}' writes a single value \u2014 assert it directly, without 'field'`];
    }
    if (!available.some(f => f.toLowerCase() === String(field).toLowerCase())) {
        return [`serviceProviderExpect: contract '${assert.contract}' has no field '${field}' (available: ${available.join(', ')})`];
    }
    return [];
}

// ---------------------------------------------------------------------------
// Value-editor typing — schema-driven property controls + Q1 contract raw-JSON fallback
// ---------------------------------------------------------------------------

// Choose a value control from a member's value schema. Honors nullable/optional struct fields (#105 emits
// nullable record-struct fields as nullable+optional, so a struct field may be null/omitted).
export function valueEditorFor(schema) {
    if (!schema) return { control: 'rawJson' };
    if (Array.isArray(schema.enum)) return { control: 'enum', options: schema.enum };
    // Nullable members carry the union type form (e.g. ['object','null']); normalize it like format.js
    // effectiveType so a NULLABLE struct/number still classifies (RFC §7.3 / #105) — the control just lets the
    // value be null/omitted.
    const type = Array.isArray(schema.type) ? schema.type.find(t => t !== 'null') : schema.type;
    if (type === 'boolean') return { control: 'bool' };
    if (type === 'number' || type === 'integer') return { control: 'number' };
    if (type === 'object' && schema.properties) return { control: 'struct', fields: schema.properties };
    if (type === 'array') return { control: 'array', items: schema.items || {} };
    if (schema.format === 'duration' || type === 'string') return { control: 'text' };
    return { control: 'rawJson' };
}

// Q1 (UI-only stopgap): contracts carry only a type token, no value schema. Scalar families form-drive by
// convention; everything else (struct/array contracts) falls back to a raw-JSON editor. SCHEMA-PRESENCE-
// GATED so it auto-retires: if a contract value schema ever appears, callers pass it to valueEditorFor and
// this convention layer is bypassed — no other change. Token families per format.js contractTypeShort.
const SCALAR_CONTRACT = { DigitalInput: 'bool', DigitalOutput: 'bool', AnalogInput: 'number', AnalogOutput: 'number', TemperatureInput: 'number' };
export function contractValueEditor(contractType, valueSchema, value) {
    if (valueSchema) return valueEditorFor(valueSchema);              // future: backend exposes it → retire the fallback
    // An input's value with a fault beside it ({ value, fault }) is an object, which a scalar control shows as empty.
    if (value !== null && typeof value === 'object') return { control: 'rawJson' };
    const control = SCALAR_CONTRACT[contractType];
    return control ? { control } : { control: 'rawJson' };
}

// Whole-draft errors (topology required; per-section step errors; empty watch / judge entries) — mirrors
// ScenarioFile.StructuralErrors. Returns a flat list of `section[i]: message` strings.
export function scenarioErrors(draft, config) {
    const errors = [];
    if (!draft) return ['scenario is empty'];
    if (!String(draft.topology || '').trim()) errors.push('topology is required');
    (draft.setup || []).forEach((s, i) => stepErrors(s, true, config).forEach(e => errors.push(`setup[${i}]: ${e}`)));
    (draft.steps || []).forEach((s, i) => stepErrors(s, false, config).forEach(e => errors.push(`steps[${i}]: ${e}`)));
    (draft.watch || []).forEach((w, i) => { if (!String(w || '').trim()) errors.push(`watch[${i}]: empty name path`); });
    (draft.judge || []).forEach((j, i) => { if (!String((j && j.text) || '').trim()) errors.push(`judge[${i}]: text is required`); });
    return errors;
}
