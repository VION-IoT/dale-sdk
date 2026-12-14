---
slug: temperature-and-input-fault
status: in-flight          # proposed | in-flight | parked | archived
blocked-on: none           # for parked docs: what's blocking + ref
areas: IO, TKIT, SCEN
author: Jonas Bertsch (drafted in a Claude session)
created: 2026-12-14
updated: 2026-12-14
supersedes: none           # path of a superseded change doc, or none
---

# A temperature input of its own, a fault beside an input's value, and what an analog value means

> Change doc — one in-flight change. The `Spec delta` below is distilled into the current-truth
> pages under `docs/specs/` in the implementation PR, then this doc is archived
> (`spec-change.ps1 archive <slug>`). Process: `docs/spec-process.md`. Never put change narrative
> inline in a spec page — it lives here.

## At a glance

### Summary

- **Temperature** becomes a contract of its own: `TemperatureInput`, input only, in °C.
- **A temperature input and an analog input say when their value is not good**: a `fault` beside the
  value, absent while the value is good, that is either `OutOfRange` or `Error`.
- **An analog value is defined**: 0 to 1 of the signal's range, so a block no longer needs to know its
  terminal.

Nothing is built. The wire half is `vion-contracts`' and comes first; this repository follows.

### Spec implications

- [`io.md`](../specs/io.md) grows from two packages to three. The face table, the contract names, the
  mirror rule and the counts follow. It gains § The fault (`AC-IO-011.*`) and, as prose, what an analog
  value and a temperature mean. `AC-IO-001.1`, `005.3` and `007.1` are `MODIFIED`.
- [`testkit.md`](../specs/testkit.md): a third I/O kit. `AC-TKIT-006.1`, `007.1`, `007.2` and `007.3`
  are `MODIFIED`.
- [`scenarios.md`](../specs/scenarios.md): `AC-SCEN-008.3` is `MODIFIED`, because the wire codec would
  lose a fault between two paired blocks.
- [`spec-process.md`](../spec-process.md) § The roster: the `IO` row names the third package. No new
  area: the package is the same design again.

### Decisions

**(a) Ratified by the operator, 2026-12-12 to 2026-12-14.** `D6` to `D10` answer the question of the same
number below.

- `D1` — **Temperature is a contract of its own, input only, in °C.** The type fixes the unit.
- `D2` — **Validity stands beside the value on the temperature contract and on `hw/ai/state`.** On
  `hw/ai/state` it is an added field, absent while the value is good. `hw/ao` gets none.
- `D3` — **A reading past the range and a sensor or terminal error can be told apart.** Under and over
  range are one reason: the value beside it shows the side. This replaces the first wish for three.
- `D4` — **An analog value is 0 to 1 of the signal's range**, on inputs and outputs. The block says what
  0 and 1 mean.
- `D5` — **The provider has no setting for the range.** It normalizes over the terminal type's nominal
  range; a span that differs is a setting of the block.
- `D6` — **A reason, not a flag: `OutOfRange` or `Error`**, an enum, text on the wire. (question 1)
- `D7` — **A block reads it from a property `Fault`**, beside the unchanged `InputChanged`. (question 2)
- `D8` — **A range that runs through zero is −1 to 1**, with 0 staying 0. (question 3)
- `D9` — **A provider passes a reading past the range on and never clamps. Beside `Error` it sends 0.**
  (question 4)
- `D10` — **The permanent names**: `TemperatureInput`, `hw/ti`, `Vion.Dale.Sdk.TemperatureIo`. (question 5)

**(b) Decided here, each with its reason:**

- `D11` — **One shared enum, `Vion.Contracts.Hw.InputFault`**, for both payloads, and the SDK exposes
  that type. Precedent: `ModbusFunctionCode` in `Vion.Dale.Sdk.Modbus.Rtu/ActorMessages.cs:25`.
- `D12` — **`Error` wins when a terminal reports it together with a range bit.** A KL320x reports a
  shorted sensor as under range *and* error. `Error` is the stronger statement: do not use the value.
- `D13` — **The value is always sent, also beside a fault**, and is finite. A left-out value reads as 0
  (`AC-IO-005.2`'s prose). Beside `OutOfRange` it is the reading, or the range's end where the hardware
  clamps, so it always shows the side.
- `D14` — **The change event fires for a faulted state too.** `AC-IO-002.7` already says every message
  raises it. A block that does not look at `Fault` therefore sees a faulted value as a plain one, as
  every block does today.
- `D15` — **A reason can be added later: a name a runtime does not know reads as `Error`.** The enum has a
  converter of its own for that, beside `ModbusDataConverter`, because the standard one throws and the
  whole message is lost. A departure from how the other enums in `Hw/` are written.
- `D16` — **An output outside its range is refused by the provider, not clamped**, with `OutOfRange`, as
  `hal-unipi-neuron` does. The SDK keeps passing every finite value on (`AC-IO-007.2`).
- `D17` — **A digital input gets no fault.** Nothing read so far reports one, and nobody asked. The
  mirror rule wants the reason stated; `io.md` § The mirror lists the difference.
- `D18` — **No scaling helper.** `low + value * (high - low)` is one line, and
  [`sdk-surface-conventions.md`](../sdk-surface-conventions.md) § 1 keeps such sugar out.
- `D19` — **One document, here.** The platform's rule for work across two repositories is a spec in the
  architecture repository. The operator asked for a change doc; `vion-contracts` has no place for one,
  and most of the work is here.

### Reviewer's questions

All answered; nothing is open. Each with the recommendation first.

1. **(c) A flag or a reason?**
   - **(a) A reason (recommended).** First proposed as three, `UnderRange`, `OverRange` and `Error`.
   - (b) A flag. Simpler, but a reading just past its range and a broken sensor look the same.
   - OUTCOME 2026-12-14: (a), with two reasons, `OutOfRange` and `Error`, as an enum and not string
     constants.
2. **(c) How does a block see it?**
   - **(a) A property `Fault` on the input, next to the event (recommended).** Existing blocks keep
     compiling and running. A block can forget to look at it.
   - (b) A second event that hands over value and fault together. Harder to overlook, but an input then
     has two events for one message.
   - Changing the existing event is not open before 1.0: releases must stay binary-compatible
     (`SYS-API-003`).
   - OUTCOME 2026-12-14: (a), and the word is `Fault`. `Validity` and `Quality` would each need a value
     for "good", and this is absent while the value is good. BACnet counts a value out of range as a
     fault too.
3. **(c) What is a ±10 V signal?**
   - **(a) −1 to 1, with 0 V as 0 (recommended).** Setting an output to 0 then means 0 V. A 0 to 10 V
     sensor reads 0 to 1 on either terminal.
   - (b) 0 to 1, with 0 V as 0.5. One rule without an exception, but setting 0 drives −10 V.
   - OUTCOME 2026-12-14: (a), "probably as recommended", on the question whether a terminal delivers
     this. Beckhoff's KL3404 and KL3408 do, as −32768 to 32767 with 0 V as 0, and its KL4434 and KL4438
     take the same. None is known to be in use.
4. **(c) What does a provider send when the signal is past its range?**
   - **(a) What it measured, such as 1.02, never clamped by the provider (recommended).** A block that
     wants 0 to 1 clamps for itself. Only `fault` says a value is not good; the number alone never does.
   - (b) Always 0 to 1, clamped. Tidier numbers, but the reading is lost.
   - OUTCOME 2026-12-14: (a); beside an `Error` a constant 0.
5. **(c) The names, which can never change once a block is bound to them?**
   - **(a) Contract type `TemperatureInput`, topic `hw/ti/state`, package `Vion.Dale.Sdk.TemperatureIo`
     (recommended).** They follow `AnalogInput`, `hw/ai` and `AnalogIo`.
   - (b) The topic written out, `hw/temperature/state`. Easier to read in a broker, unlike its
     neighbours.
   - OUTCOME 2026-12-14: (a).

---

## Full design

### The wire (`vion-contracts`)

```json
{"value":0.5}
{"value":0,"fault":"OutOfRange"}
{"value":21.4}
{"value":0,"fault":"Error"}
```

The first two are `hw/ai/state`, the last two `hw/ti/state`.

| `fault` | means | the value beside it |
|---|---|---|
| absent | the value is good | the reading |
| `OutOfRange` | the signal is past its range | a reading to use with care, or the range's end where the hardware clamps |
| `Error` | the sensor or the terminal reports an error, or the terminal cannot be read | always 0, and not a measurement |

```csharp
namespace Vion.Contracts.Hw
{
    [JsonConverter(typeof(InputFaultConverter))]
    public enum InputFault { Error, OutOfRange }
}

namespace Vion.Contracts.Hw.Ai
{
    public record AiStatePayload(double Value,
                                 [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InputFault? Fault = null);
}

namespace Vion.Contracts.Hw.Ti
{
    public record TiStatePayload(double Value,
                                 [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InputFault? Fault = null);
}
```

- Topics: `Topics.Ti = "/hw/ti"` and `Topics.TiState = Ti + "/state"`. No other routing segment contains
  `hw/ti` or is contained in it. State is retained, as for every state on `hw/*`.
- `InputFaultConverter` writes the name and reads every name but `OutOfRange` as `Error`, by exact text.
- The ignore condition stands on the property, not on the context: `HwJsonContext` writes nulls
  elsewhere (`"errorMessage":null`), and that form stays.

Checked in a throwaway program, outside both repositories, with the shapes above and a source-generated
context:

| read or written | result |
|---|---|
| a good value | `{"value":0.5}`, unchanged from today |
| `fault` absent, or `null` | no fault |
| today's record reading a message with a fault | the value alone; the fault is ignored |
| a name it does not know, an empty one, or `outOfRange` in the wrong case | `Error` |
| a fault that is not text, such as `7` | `JsonException`: the handler drops the message |

That ran under the JIT. The NativeAOT binary is `Vion.Contracts.AotProof`'s to prove, in that repository's
pull request.

### What a value means

The definition belongs to `vion-contracts`, in the documentation of the three analog records and of
`TiStatePayload`. `io.md` § The value and the SDK's interfaces repeat what a block author needs.

**Analog, input and output.** 0 is the lower end of the signal's range and 1 its upper end. The range is
the nominal one of the terminal type, or of the mode it is in:

| signal | 0 | 1 |
|---|---|---|
| 0 to 10 V | 0 V | 10 V |
| 0 to 20 mA | 0 mA | 20 mA |
| 4 to 20 mA | 4 mA | 20 mA |
| −10 to 10 V (`D8`) | 0 V | 10 V; −1 is −10 V |

- The scale is linear in the signal. What 0 and 1 stand for, 0 to 10 bar or 0 to 100 %, is the block's.
- **A span that is not the terminal's is the block's setting** (`D5`): a 4 to 20 mA sensor on a 0 to 20 mA
  input reads 0.2 to 1, and no `OutOfRange` can be expected from it below 4 mA.
- **The number never stands for a fault** (`D9`). Many terminals clamp by default, so a signal below 4 mA
  may read exactly 0. Only `fault` tells it from a real 0.
- **The side of an `OutOfRange` is read off the value**: at or below the lower end, or at or above the
  upper one.
- **`OutOfRange` can be a broken wire.** A KL3458's manual names only the under-range bit for its 4 to
  20 mA input, so a wire off may look like a signal just under 4 mA. Whether it also sets the error bit is
  a test on the bench. A block for which that matters treats both reasons alike.
- **A signal resting on the end of its range is not a fault.** A 4 to 20 mA sensor at zero moves around
  4 mA. The provider says `OutOfRange` only beyond what its terminal's tolerance explains.
- **An output's state** is the value applied, on the same scale. A set outside the range is refused
  (`D16`).

**Temperature.** Degrees Celsius, as measured: not normalized, not clamped.

**Beside `Error`, 0.** What the hardware gives can mislead: a shorted sensor on a KL320x reads −3276.7 °C,
and past the upper limit it goes on calculating. A loose wire would also send a new value with every
jitter, and a terminal that cannot be read has none. The cost: a block that does not look at `Fault` takes
0 °C for a reading and may heat. The documentation's samples therefore always look at it.

**A fault is not a sign of life.** A provider that stops says nothing more, and its last retained state
stays. Its health is where that shows, as today.

### What a block sees

```csharp
public interface IAnalogInput
{
    event EventHandler<double>? InputChanged;

    /// <summary>Why the last value received is not good, or null while it is.</summary>
    InputFault? Fault { get => null; }
}

[PublicApi]
[ServiceProviderContractType("TemperatureInput")]
public interface ITemperatureInput
{
    event EventHandler<double>? InputChanged;

    InputFault? Fault { get; }
}
```

```csharp
Boiler.InputChanged += (_, celsius) =>
{
    if (Boiler.Fault != null)
    {
        Heater.Set(false);
        return;
    }

    BoilerTemperature = celsius;
};
```

- `Fault` is set before the event is raised, so a handler reads the fault of the value it was given. The
  next good state clears it. Before the first state it is null, and there is no value either.
- On `IAnalogInput` the member needs its default body, or package validation refuses the release
  (`CP0006`, [`releasing.md`](../releasing.md)). `ITemperatureInput` is new and needs none.
- Tried in a scratch clone with a stand-in enum, packing `Vion.Dale.Sdk.AnalogIo` against 0.17.2: the
  member with a default body and the init-only property on the message pass; the member without a body
  fails with `CP0006`, and so does giving `InputChanged` another type.

**The message between handler and block** keeps its one-parameter constructor:

```csharp
public readonly record struct AnalogInputChanged(double Value)
{
    public InputFault? Fault { get; init; }
}
```

A second constructor parameter would break binary compatibility. It would also turn every scenario that
drives an analog input with a bare number into an error: the DevHost takes a bare value only for a struct
with one constructor parameter (`ScenarioWireCodec.Decode`). `TemperatureInputChanged` has the same shape.

### The temperature package

`Vion.Dale.Sdk.TemperatureIo` copies the input half of `Vion.Dale.Sdk.AnalogIo`, file by file:

| file | carries |
|---|---|
| `Input/ITemperatureInput.cs`, `Input/TemperatureInput.cs` | the face a block binds, and its implementation |
| `Input/TemperatureInputHandler.cs` | subscribes `hw/ti/state`; refuses a foreign label, drops what does not decode, forwards value and fault |
| `Input/ITemperatureInputProvider.cs`, `Input/TemperatureInputProvider.cs`, `Input/TemperatureInputProviderHandler.cs` | the simulator's side, development only |
| `Input/ActorMessages.cs` | `TemperatureInputChanged` |
| `ConfigureServices.cs`, `AssemblyAttributes.cs`, `PublicApiConfig.cs` | registration, shared assembly, published namespace |

An input accepts any number of readers. There is no output half and no empty `Output` folder.

### Simulators and the DevHost

Both input provider faces can drive a fault:

```csharp
void Drive(double value);
void Drive(double value, InputFault fault);
```

On `IAnalogInputProvider` the second one needs a default body. It throws `NotSupportedException`: falling
back to `Drive(value)` would turn a fault into a good value without a word.

**The codec would lose that fault.** Paired blocks exchange a value as JSON
(`ServiceProviderContractHandler.Capture`, then `Forward`), and a struct with one constructor parameter is
written as its bare value, so `Fault` is gone before the peer sees it. The codec therefore writes the bare
value while nothing else on the struct is set, and an object otherwise. It already reads both.

- Scenarios that drive or expect a bare number stay as they are.
- A scenario drives a fault with an object: `"value": { "value": 0, "fault": "Error" }`.
- `serviceProviderExpect` on a provider face cannot address the fault by `field`. A scenario checks it on
  the block that reads the input.
- The DevHost's page gets `TemperatureInput` as a number field and `TI` as its badge. Driving a fault from
  the page is not part of this change.

### The test kit

`Vion.Dale.Sdk.TemperatureIo.TestKit` mirrors the analog kit's input half:

- `RaiseInputChanged(value)` and `RaiseInputChanged(value, fault)` on `ITemperatureInput`;
- `VerifyTemperatureInputDriven(provider, value, tolerance, times)`.

The analog kit gains the same overload with a fault. It is an overload, not an optional parameter, which
would break binary compatibility. Neither verification looks at the fault: a test that cares uses the core
kit's `VerifyContractMessageSent<AnalogInputChanged>` with its own condition.

### Order of releases

1. **`vion-contracts`, a minor release.** The shape only grows. The meaning of the analog number changes
   under the same name; the operator settled that on 2026-12-12, since no block uses the contract.
2. **`dale-sdk`, the next minor.** It moves `Vion.Contracts` from 11.4.0 across the 12.0 major.
   A scratch clone with only that version changed, to 12.3.1, builds with 0 errors, and its 36 test
   projects pass.
3. **`dale`, taking both, before any library built on this SDK is deployed.** A library's `AnalogIo` runs
   against the host's `Vion.Contracts` (`PluginLoadContext.GetSharedAssemblyNames`). On an older host the
   handler would ask today's record for a fault it does not have, and every analog input on that gateway
   would stop, for blocks that never look at `Fault` too (inferred from the code, not tried). The load
   check only warns.
4. **Providers, any time after 1.** An older runtime ignores the fault and hands over the value as good;
   it does not subscribe `hw/ti` at all.

### Who has to follow

Each in its own repository and its own change; nothing is filed.

| who | what |
|---|---|
| `service-provider-sdk-dotnet` | the new `Vion.Contracts`; `hw/ti/state` in its list of untraced topics (`ServiceProviderClient.cs`, `UntracedTopics`) |
| `hal-unipi-neuron` | values become 0 to 1, with deadband and range check on that scale; its contracts per mode, `AI010V` and `AI020mA`, are looked at again; a fault where its input can tell |
| `hal-sim` | its free number follows the definition; a temperature channel and a fault to set by hand |
| `hal-twincat` | temperature terminals on `hw/ti`; analog terminals divide by 32767; status bits into `fault` (`D12`), 0 beside `Error`; its contract check pins the exact JSON |
| `hal-raspberry`, `hal-waveshare-ipcbox` | nothing: digital and Modbus only |
| `dale` | the two package versions; no code (inferred) |
| `cloud-api`, `mesh`, `dashboard` | nothing found: the contract type is a free string there (`git grep`, 2026-12-14) |
| `documentation` | `sdk/services.md`: the interface table, which shows a temperature sensor as an analog input, and the sample that does the same. `sdk/service-provider-protocol.md`: contract types, topics, records, the meaning of a value, the fault. Every sample looks at `Fault`. `sdk/testing.md`: the kit. `sdk/scenarios.md`: driving a fault |
| `architecture` | `concepts/hardware-abstraction-layer.md` (five families; "`{"value":…}` and nothing else"), `concepts/service-providers.md`, `libraries/vion-contracts.md` (the same sentence), `libraries/dale-sdk.md`; a decision record for `D1` to `D4` |

### Alternatives considered

- **Temperature as an analog input carrying °C.** Set aside by the operator: one contract cannot be
  normalized and carry a unit.
- **`ITemperatureInput` inside `Vion.Dale.Sdk.AnalogIo`.** No new package, but a block author looks for a
  temperature where its name is, and each family has its own package.
- **A temperature event that carries value and fault together.** Open for the new contract, and harder to
  overlook. Two inputs that work differently for the same thing cost more.
- **`value` left out, or null, beside an error.** Today's runtime reads a left-out value as 0 and drops a
  null.
- **Three reasons, under and over range apart.** The value already shows the side, as OPC UA keeps one
  code and gives the side separately.
- **String constants in place of an enum.** A misspelt one compiles, and a block cannot tell a name that is
  new from one that is wrong.
- **What the hardware gives, or the last good value, beside an `Error`.** The first can look plausible; the
  second hides the failure.

---

## Drift checkpoints

> One line per divergence discovered during implementation:
> `YYYY-MM-DD: <what changed and why>`. Never inline in a spec page. A checkpoint that fixes a
> CLASS bug states the sibling sweep (done / N/A / handed off).

- 2026-12-14: in `vion-contracts`, the two payloads name `InputFaultConverter` on their `Fault` property too,
  beside the one on the enum. Options that carry a `JsonStringEnumConverter`, as `JsonSerialization.DefaultOptions`
  does, override the enum's own, and that converter throws on an unknown name.
- 2026-12-14: `AnalogInputChanged` and `TemperatureInputChanged` do not name it. The handlers read the wire
  through `HwJsonContext`, where the enum's own converter counts. Only the DevHost's codec decodes the two
  messages, through `DefaultOptions`, and there a misspelt fault in a scenario is to be refused, not read as
  `Error`.
- 2026-12-14: the converter passed in the NativeAOT binary, in `vion-contracts`' `aot-proof` check.
- 2026-12-14: the codec finds out whether another member is set by building the struct from the scalar alone
  and comparing, so a member whose unset state is not null or zero is judged right too.
- 2026-12-14: the SmokeHost reads the temperature in a block and a topology of their own, `BoilerBlock`,
  `TemperatureSensorSimBlock` and `sensor-fault`, not in `IoBlock`: a golden topology pins `IoBlock`'s contracts.
- 2026-12-14: the DevHost's page takes the number out of a value that carries a fault, and its scenario
  editor shows such a value as JSON. Both showed an empty field. The analog field had the same gap and is
  fixed with it; no other scalar contract carries a second member.
- 2026-12-14: the page's number field drives on a change and no longer on leaving the field. It sends a bare
  number, so tabbing through a faulted input made its value good.
- 2026-12-14: the fault's criteria are `AC-IO-011.*`, not `010.*` as first drafted: `AC-IO-010.1` was published
  with another meaning and removed in `2026-09-06-unify-tier2`.
- 2026-12-14: "No block uses the contract" (Order of releases) does not hold for `Vion.Examples.Energy`.
  `BatterySimulation` and `PhotovoltaicsSimulation` set an analog output from 0 to 100. Siblings handed off: they
  build against the published SDK and a merged example is uploaded, so they follow with the example bump after
  the release.

---

## Spec delta (to distill)

> What an analog value means mints no criterion: the SDK interprets no value, so no test here could prove
> it. It is prose on the page, and `AC-IO-007.2` proves that a value past the range passes unaltered. How an
> unknown reason reads is `vion-contracts`' to test, where the converter is.

- MODIFIED AC-IO-001.1 -> docs/specs/io.md : THE SYSTEM SHALL give each face exactly the members its direction needs — an input face one change event and no operation, an output face one command and one change event, an input provider face one operation and no event, and an output provider face one command event and one confirmation — and SHALL give an analog and a temperature input face, beyond that, the fault of the last state received, and their provider faces the same operation with a fault.
- MODIFIED AC-IO-005.3 -> docs/specs/io.md : THE SYSTEM SHALL read a state message's value, on an analog and a temperature input also its fault, and no other field of its payload, taking the contract identity from the topic.
- MODIFIED AC-IO-007.1 -> docs/specs/io.md : THE SYSTEM SHALL carry one bare value on each message of a face — a truth value on a digital face, a real number on an analog or a temperature one — with no unit, range, scale, deadband or timestamp alongside it, and SHALL carry a fault alongside it on an analog and a temperature input alone.
- ADDED AC-IO-011.1 -> docs/specs/io.md : WHEN a state carrying a fault reaches an analog or a temperature input THE SYSTEM SHALL raise the face's change event with the state's value, the face already reporting that fault when the event is raised.
- ADDED AC-IO-011.2 -> docs/specs/io.md : WHEN a state carrying no fault reaches an analog or a temperature input THE SYSTEM SHALL report no fault on the face, whatever it reported before, a state whose fault is null included.
- ADDED AC-IO-011.3 -> docs/specs/io.md : WHILE an analog or a temperature input has received no state THE SYSTEM SHALL report no fault on the face.
- ADDED AC-IO-011.4 -> docs/specs/io.md : WHEN an analog or a temperature input provider drives a value with a fault THE SYSTEM SHALL deliver both to the paired input.
- MODIFIED AC-SCEN-008.3 -> docs/specs/scenarios.md : THE SYSTEM SHALL round-trip a single-parameter wire struct as its bare scalar in both directions while no other member of it is set, and as a JSON object carrying the members that are set otherwise, and SHALL report it as having no addressable field leaf.
- MODIFIED AC-TKIT-006.1 -> docs/specs/testkit.md : THE SYSTEM SHALL raise on an input face, an output face and an output provider face the event that face declares, carrying the given value, in every I/O kit whose package has that face, SHALL let a test raise an analog and a temperature input with a fault beside the value, and SHALL offer no raise helper for an input provider face.
- MODIFIED AC-TKIT-007.1 -> docs/specs/testkit.md : THE SYSTEM SHALL assert that an output face was set, an output provider confirmed or an input provider drove a value, in every I/O kit whose package has that face, treating an omitted face as any face of that kind and an omitted value as any value, and SHALL refuse a face that is not the implementation the SDK ships.
- MODIFIED AC-TKIT-007.2 -> docs/specs/testkit.md : THE SYSTEM SHALL compare a digital value for equality and an analog or a temperature value within an inclusive tolerance defaulting to zero, and SHALL match an analog or a temperature value that is bit-identical to the expected one at any tolerance, a non-number and both infinities included.
- MODIFIED AC-TKIT-007.3 -> docs/specs/testkit.md : WHEN an analog or a temperature verification is given a tolerance that is not a finite number of at least zero THE SYSTEM SHALL refuse it, naming the tolerance.

---

## Tasks

> One-commit tasks, each tagged with ≥1 AC id. They live and die with this change doc.

**In `vion-contracts`, first, its own pull request and release:** `InputFault` and its converter, the field
on `AiStatePayload`, `TiStatePayload`, the two topics, the entries in `HwJsonContext`, the exact-JSON tests,
the round-trips in `Vion.Contracts.AotProof` with an unknown reason among them, the definition on the three
analog records, and that repository's `CLAUDE.md`, which says a state payload is `{"value":…}` and nothing
more.

**Here:**

- `T-001` (`AC-IO-007.2`): take the new `Vion.Contracts`; the definition on `IAnalogInput`,
  `IAnalogOutput` and their provider faces.
- `T-002` (`AC-SCEN-008.3`): the codec keeps a set member beside a single-parameter struct's value.
- `T-003` (`AC-IO-001.1`, `005.3`, `007.1`, `011.1`–`011.4`): the fault through the analog input, its
  handler and its provider face.
- `T-004` (the same, with the temperature rows of `AC-IO-001.*` to `009.*`): `Vion.Dale.Sdk.TemperatureIo`
  and its tests; the solution, the release roster (`SYS-REL-001`, `scripts/set-version.ps1`), the
  analyzer-wiring tests and the DevHost's reference.
- `T-005` (`AC-TKIT-006.1`, `007.1`–`007.3`): the temperature kit and its tests, and the analog kit's
  overload.
- `T-006` (`AC-IO-011.4`, `AC-SCEN-008.3`): the SmokeHost reads a temperature and drives a fault through a
  pair, with a committed scenario; `IoBlock`'s level loses its unit `V`; the DevHost page's field and badge.
- `T-007`: distill the delta, with [`simulator-authoring.md`](../simulator-authoring.md)'s table of faces,
  the `README.md` package table and `releasing.md`'s package list, then archive.
