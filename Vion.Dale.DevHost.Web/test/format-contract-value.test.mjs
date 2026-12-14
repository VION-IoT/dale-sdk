// Unit tests for how format.js reads a service-provider contract in the wiring panel: its badge and the number
// its field shows. Dev-time only (`node --test Vion.Dale.DevHost.Web/test/format-contract-value.test.mjs`);
// sits above wwwroot so the embed glob never bundles it.

import { test } from 'node:test';
import assert from 'node:assert/strict';

globalThis.window ??= {};
const { contractNumber, contractTypeShort } = await import('../wwwroot/format.js');

test('each built-in family has its own badge and every other contract is SP', () => {
    const badges = ['DigitalInput', 'DigitalOutput', 'AnalogInput', 'AnalogOutput', 'TemperatureInput', 'TemperatureInputProvider', 'GridDemand']
        .map(contractTypeShort);

    assert.deepEqual(badges, ['DI', 'DO', 'AI', 'AO', 'TI', 'SP', 'SP']);
});

test('a bare value is shown as it is', () => {
    assert.equal(contractNumber(21.4), 21.4);
    assert.equal(contractNumber(0), 0);
});

test('a value with a fault beside it shows its number', () => {
    assert.equal(contractNumber({ value: 1.02, fault: 'OutOfRange' }), 1.02);
    assert.equal(contractNumber({ value: 0, fault: 'Error' }), 0);
});

test('no value yet shows 0', () => {
    assert.equal(contractNumber(undefined), 0);
    assert.equal(contractNumber(null), 0);
});
