import assert from 'node:assert/strict';
import { KINDS, kindOf, STEP_KIND_IDS, SETUP_KIND_IDS } from './wwwroot/scenario-forms.js';
import { stepErrors } from './wwwroot/scenario-forms.js';
import { propertyPaths, contractRefs, structFieldPaths, pathOptions } from './wwwroot/scenario-forms.js';
import { valueEditorFor, contractValueEditor } from './wwwroot/scenario-forms.js';
import { contractOutputFields } from './wwwroot/scenario-forms.js';

// The seven closed shapes, the four-vocabulary-sites source of truth (ScenarioStep.Kind).
assert.deepEqual(STEP_KIND_IDS, ['set', 'serviceProviderSet', 'serviceProviderExpect', 'waitUntil', 'expect', 'advance', 'settle']);
// setup is drive-only (StructuralErrors setupOnlyShapes).
assert.deepEqual(SETUP_KIND_IDS, ['set', 'serviceProviderSet']);
// Each kind has a label + a discriminator field name.
assert.equal(KINDS.set.label, 'set');
assert.equal(KINDS.set.field, 'set');
assert.equal(KINDS.serviceProviderExpect.field, 'serviceProviderExpect');
// kindOf reads the discriminator off a step object (mirrors ScenarioStep.Kind).
assert.equal(kindOf({ set: 'A.B', value: 1 }), 'set');
assert.equal(kindOf({ advance: { seconds: 5 } }), 'advance');
assert.equal(kindOf({ label: 'x' }), 'unknown');
console.log('task1 ok');

// exactly-one-shape (StructuralErrors: shapes != 1)
assert.ok(stepErrors({}, false).some(e => /exactly one of/.test(e)));
assert.ok(stepErrors({ set: 'A.B', value: 1, advance: { seconds: 1 } }, false).some(e => /exactly one of/.test(e)));
// setup is drive-only (setupOnlyShapes)
assert.ok(stepErrors({ expect: { property: 'A.B', equals: 1 } }, true).some(e => /setup entries stage state/.test(e)));
assert.deepEqual(stepErrors({ set: 'A.B', value: 1 }, true), []);
// set requires a value (Value.ValueKind == Undefined)
assert.ok(stepErrors({ set: 'A.B' }, false).some(e => /set requires value/.test(e)));
// empty name path
assert.ok(stepErrors({ set: '   ', value: 1 }, false).some(e => /empty name path/.test(e)));
// a valid expect passes
assert.deepEqual(stepErrors({ expect: { property: 'A.B', equals: 1 } }, false), []);
console.log('task2 ok');

// Wire shape confirmed against ConfigurationOutput.cs + components.js:
//   - lb.contracts (LogicBlockContract) is on the LogicBlock, NOT inside a Service
//   - contract wire field is matchingContractType (not contractType)
//   - serviceProperties / serviceMeasuringPoints / schema.readOnly all confirmed
const cfg = { logicBlocks: [ { name: 'Grid', services: [ {
    serviceProperties: [
        { identifier: 'Setpoint', schema: { readOnly: false } },
        { identifier: 'Reading',  schema: { readOnly: true } },
        { identifier: 'Phases',   schema: { readOnly: false, type: 'object', properties: { l1: {}, l2: {}, l3: {} } } },
    ],
    serviceMeasuringPoints: [ { identifier: 'Reading', schema: { readOnly: true } } ], // dual-annotated w/ the property
} ], contracts: [ { identifier: 'Demand', matchingContractType: 'GridDemand' } ] } ] };
// writable-only for set, de-duped (Reading appears once across prop+measuring, excluded as read-only)
assert.deepEqual(propertyPaths(cfg, { writableOnly: true }), ['Grid.Setpoint', 'Grid.Phases']);
// all observable for expect/watch, Reading de-duped to a single entry
assert.deepEqual(propertyPaths(cfg, { writableOnly: false }), ['Grid.Setpoint', 'Grid.Reading', 'Grid.Phases']);
// struct fields drill: Block.Property.Field
assert.deepEqual(structFieldPaths(cfg, 'Grid.Phases'), ['Grid.Phases.l1', 'Grid.Phases.l2', 'Grid.Phases.l3']);
// contracts -> {logicBlock, contract}
assert.deepEqual(contractRefs(cfg), [{ logicBlock: 'Grid', contract: 'Demand' }]);
console.log('task3 ok');

// property value editor is schema-driven
assert.equal(valueEditorFor({ readOnly: false, enum: ['A', 'B'] }).control, 'enum');
assert.equal(valueEditorFor({ type: 'boolean' }).control, 'bool');
assert.equal(valueEditorFor({ type: 'number' }).control, 'number');
assert.equal(valueEditorFor({ type: 'object', properties: { l1: {} } }).control, 'struct');
assert.equal(valueEditorFor({ type: 'array', items: {} }).control, 'array');
// nullable members carry the union type form (#105) — still classify (not rawJson)
assert.equal(valueEditorFor({ type: ['object', 'null'], properties: { l1: {} } }).control, 'struct');
assert.equal(valueEditorFor({ type: ['number', 'null'] }).control, 'number');
// contract values: scalar families form-drive by convention; non-scalar -> raw JSON (Q1 UI-only stopgap)
assert.equal(contractValueEditor('DigitalInput').control, 'bool');
assert.equal(contractValueEditor('AnalogInput').control, 'number');
assert.equal(contractValueEditor('TemperatureInput').control, 'number');
assert.equal(contractValueEditor('AnalogInput', null, 0.5).control, 'number');
assert.equal(contractValueEditor('AnalogInput', null, null).control, 'number');
assert.equal(contractValueEditor('AnalogInput', null, { value: 0, fault: 'Error' }).control, 'rawJson'); // value with its fault
assert.equal(contractValueEditor('GridDemand').control, 'rawJson'); // no value schema → fallback
console.log('task4 ok');

// pathOptions: flattened, alphabetically-sorted name paths for the autocomplete picker (energy review).
// 'set' → writable WHOLE props (a struct stays whole — it's set via the value editor, no leaves), sorted
assert.deepEqual(pathOptions(cfg, 'set'), ['Grid.Phases', 'Grid.Setpoint']);
// 'assert' → all observables; a struct descends to its scalar field leaves (a whole struct is not comparable)
assert.deepEqual(pathOptions(cfg, 'assert'), ['Grid.Phases.l1', 'Grid.Phases.l2', 'Grid.Phases.l3', 'Grid.Reading', 'Grid.Setpoint']);
// 'watch' → all observables: the whole property AND its struct field leaves
assert.deepEqual(pathOptions(cfg, 'watch'), ['Grid.Phases', 'Grid.Phases.l1', 'Grid.Phases.l2', 'Grid.Phases.l3', 'Grid.Reading', 'Grid.Setpoint']);
console.log('task5 ok');

// ── VION-71: the serviceProviderExpect `field` selector ──────────────────────────────────────────────
// The host describes each output contract's addressable command leaves as the `scenarioOutputFields`
// annotation; EMPTY means a single-value command, ABSENT means it could not be described.
const spCfg = { logicBlocks: [ { name: 'Grid', services: [], contracts: [
    { identifier: 'Setpoint', matchingContractType: 'GridSetpoint',
      annotations: { scenarioOutputFields: ['enforced', 'scope', 'limits.activePowerW', 'issuedAt'] } },
    { identifier: 'ActiveOutput', matchingContractType: 'DigitalOutput', annotations: { scenarioOutputFields: [] } },
    { identifier: 'Opaque', matchingContractType: 'Whatever', annotations: {} },
] } ] };
assert.deepEqual(contractOutputFields(spCfg, { logicBlock: 'Grid', contract: 'ActiveOutput' }), []);
assert.equal(contractOutputFields(spCfg, { logicBlock: 'Grid', contract: 'Opaque' }), null);

const spExpect = (contract, field) => ({ serviceProviderExpect: { logicBlock: 'Grid', contract, ...(field === undefined ? {} : { field }) }, equals: true });
// a multi-field command is not comparable whole — assert one scalar, and the error names them
const whole = stepErrors(spExpect('Setpoint'), false, spCfg);
assert.equal(whole.length, 1);
assert.match(whole[0], /multi-field command/);
assert.match(whole[0], /limits\.activePowerW/);
// a valid field (case-insensitive, dotted through the nested struct) is clean
assert.deepEqual(stepErrors(spExpect('Setpoint', 'limits.activePowerW'), false, spCfg), []);
assert.deepEqual(stepErrors(spExpect('Setpoint', 'Limits.ActivePowerW'), false, spCfg), []);
// a misspelled one is named against what is available
assert.match(stepErrors(spExpect('Setpoint', 'enforcd'), false, spCfg)[0], /has no field 'enforcd'/);
// a single-value output takes no field, and is clean without one
assert.match(stepErrors(spExpect('ActiveOutput', 'value'), false, spCfg)[0], /writes a single value/);
assert.deepEqual(stepErrors(spExpect('ActiveOutput'), false, spCfg), []);
// an empty segment is a malformed path, and an undescribable contract draws no opinion either way
assert.match(stepErrors(spExpect('Setpoint', 'limits.'), false, spCfg)[0], /not a field path/);
assert.deepEqual(stepErrors(spExpect('Opaque', 'anything'), false, spCfg), []);
// with no config the check stands down entirely (the server stays authoritative)
assert.deepEqual(stepErrors(spExpect('Setpoint'), false), []);
console.log('vion-71 ok');
