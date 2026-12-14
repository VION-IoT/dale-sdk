---
trace: enforced
---

# I/O: the faces a block binds, the ones a simulator binds, and what carries them

What the SDK guarantees a logic-block author who reads an input or drives an output. Three packages —
`Vion.Dale.Sdk.DigitalIo`, `Vion.Dale.Sdk.AnalogIo` and `Vion.Dale.Sdk.TemperatureIo` — ship one
design, differing in the value each carries: a truth value on a digital face, a real number on an
analog one, degrees Celsius on a temperature one. The digital and the analog package each hold four
contract faces (the two a block binds and the two a simulator binds on the far side), four handlers
that carry them, and a registration class. The temperature package holds the input half of that and
no output. Area code `IO`. Process: [`../spec-process.md`](../spec-process.md).

The spine is the order an author meets the machinery: the faces and what each carries, the four
round-trips between them, what a face does with a message it sends and with one it does not carry,
the handler on the wire (registration, decode, publish), the value contract, the fault beside an
input's value, the multiplicity and development-only declarations, dependency injection and the
published surface, the mirror, and the test discipline.

Cited rather than restated: [`contracts.md`](contracts.md) for the binding attributes, for what
`LogicBlockContractBase` does with a write on an unmapped or unlinked contract, and for the five
arms of `ServiceProviderHandlerBase` (`AC-BIND-009.*`, `014.*`, `015.*`, `016.*`);
[`plugin-loading.md`](plugin-loading.md) for what `[assembly: DaleSharedAssembly]` does to a type's
identity (`AC-PLUG-005.*`); [`introspection.md`](introspection.md) for the development-only
exclusion (`AC-INTRO-002.6`) and for what a binding's multiplicity, consumer limit and handler-actor
name reach the document as (`AC-INTRO-015.6`); [`scenarios.md`](scenarios.md) for how the
development host pairs a consumer face to a provider face (`AC-SCEN-014.*`);
[`analyzers.md`](analyzers.md) for the standing proof that these packages' declarations are judged
by the Dale analyzers (`AC-ANLZ-018.4`); [`block-lifecycle.md`](block-lifecycle.md) for what an
actor does with a handler that throws (`AC-LIFE-014.2`). Architecture decisions
[`0014`](../../architecture/decisions/0014-third-party-contract-types-and-sp-deployment.md) (these
contract types are a VION packaging convenience, not a surface third parties must mirror),
[`0021`](../../architecture/decisions/0021-contract-link-multiplicity.md) (an output accepts one
consumer, an input any number) and
[`0139`](../../architecture/decisions/0139-service-provider-simulation-tiers.md) (a provider face is
the logic-level simulation tier, and carries both development-only declarations) are the design
authority for the declarations below and are cited, never re-argued.

`Vion.Contracts` owns the MQTT topic constants, the JSON payload records this area writes and reads,
and the source-generation context they are serialized through. They are carried, not specified here;
a rename in that package is a wire change with its own readers.

## The faces

A face is what a logic block declares a property of and binds. Each carries exactly the members its
direction needs and nothing else — there is no read-back on an input, no confirmation to send from a
consumer, and no state to poll anywhere.

| Face | The block calls | The block observes |
|---|---|---|
| `IDigitalInput` | — | `InputChanged` |
| `IAnalogInput` / `ITemperatureInput` | — | `InputChanged`, and `Fault` beside it |
| `IDigitalOutput` / `IAnalogOutput` | `Set(value)` | `OutputChanged` |
| `IDigitalInputProvider` | `Drive(value)` | — |
| `IAnalogInputProvider` / `ITemperatureInputProvider` | `Drive(value)`, `Drive(value, fault)` | — |
| `IDigitalOutputProvider` / `IAnalogOutputProvider` | `Confirm(value)` | `SetReceived` |

The `…Provider` faces are the **provider** side: a simulator binds one to stand in for equipment that
is not there, and each is the inverse of the consumer face it is named after.
[`../simulator-authoring.md`](../simulator-authoring.md) is the recipe; the shipped pair is the
worked example it points at.

- `AC-IO-001.1` (Ubiquitous): THE SYSTEM SHALL give each face exactly the members its direction
  needs — an input face one change event and no operation, an output face one command and one change
  event, an input provider face one operation and no event, and an output provider face one command
  event and one confirmation — and SHALL give an analog and a temperature input face, beyond that,
  the fault of the last state received, and their provider faces the same operation with a fault.
- `AC-IO-001.2` (Ubiquitous): THE SYSTEM SHALL carry a pair's two directions on one set of message
  types, a provider face reusing its consumer face's rather than declaring its own.
- `AC-IO-001.3` (Ubiquitous): THE SYSTEM SHALL name each face's contract type on the face itself, as
  the identifier a platform matches a binding to its handler through.

`AC-IO-001.2` is what makes a pair bridgeable at all: the development host re-delivers one side's
captured outbound as the other side's declared inbound and transforms nothing, so a copy of a message
type on either side would leave the two sides unpairable
([`scenarios.md`](scenarios.md), `AC-SCEN-014.5`).

`AC-IO-001.3`'s ten names — `DigitalInput`, `DigitalOutput`, `DigitalInputProvider`,
`DigitalOutputProvider`, the analog four, `TemperatureInput` and `TemperatureInputProvider` — are
stable identifiers, not labels. [`../identifier-stability.md`](../identifier-stability.md) is the
practical companion; renaming one is a platform-visible break in the same class as renaming a
service member.

## The four round-trips

Everything a block or a simulator observes on a face arrives as a message its handler declares. There
are four such trips, and they are the whole of a family's behaviour. The temperature family has the
two that end at an input.

- `AC-IO-002.1` (Event-driven): WHEN a block sets an output THE SYSTEM SHALL raise the paired output
  provider's command event carrying that value.
- `AC-IO-002.2` (Event-driven): WHEN an output provider confirms a value THE SYSTEM SHALL raise the
  paired output's change event carrying that value.
- `AC-IO-002.3` (Event-driven): WHEN an input provider drives a value THE SYSTEM SHALL raise the
  paired input's change event carrying that value.
- `AC-IO-002.4` (Event-driven): WHEN a state message arrives for a mapped contract THE SYSTEM SHALL
  raise the bound face's change event carrying the value the message held.
- `AC-IO-002.5` (Ubiquitous): THE SYSTEM SHALL carry on a confirmation the value the far side reports
  it applied, which need not be the value commanded.
- `AC-IO-002.6` (Ubiquitous): THE SYSTEM SHALL leave an output's change event silent until the far
  side confirms, offering no timeout and no default.
- `AC-IO-002.7` (Ubiquitous): THE SYSTEM SHALL raise a face's event on every message it receives,
  including one carrying the value already reported.

`AC-IO-002.4` and `AC-IO-002.2` are the same event reached two ways. Off a bench the provider face
raises it; on a device the state topic does. A block cannot tell them apart, which is what makes a
paired topology a faithful rehearsal of production.

`AC-IO-002.5` and `AC-IO-002.6` are what a confirmation is *for*. A simulator that applies a command
and reports its inverse is modelling an echo fault; one that applies it and answers nothing is
modelling hardware that does not report. Both are legitimate, so neither the SDK nor the block may
assume a command took effect: a block that needs to know compares its own last command against the
confirmation, and a block that needs a deadline runs its own timer.

`AC-IO-002.7` is the difference between a face and a service property. A property's emission is
throttled and deadbanded ([`emission.md`](emission.md)); a face's event is not, so a value repeated on
the wire is raised again. A block that wants edges compares for itself — which is what a simulator
driving an input on a timer must do, or a paired loop never quiesces
([`../devhost-conventions.md`](../devhost-conventions.md)).

## What a face does with a message

A block always holds every face it declares, whether or not the configuration mapped one to a service
provider. What differs is what a write does.

- `AC-IO-003.1` (Ubiquitous): THE SYSTEM SHALL address a face's messages to the handler actor named
  on the contract, by that handler's class name.
- `AC-IO-003.2` (Event-driven): WHEN a block writes on a face the configuration mapped nothing to THE
  SYSTEM SHALL drop the write, leaving the block nothing to observe.
- `AC-IO-003.3` (Ubiquitous): THE SYSTEM SHALL ignore a contract message a face or a handler does
  not carry, raising nothing and publishing nothing.
- `AC-IO-003.4` (Event-driven): WHEN a block writes on a face the configuration mapped and the
  runtime linked THE SYSTEM SHALL send that face's own message carrying the value to the linked
  handler actor.

`AC-IO-003.2` is the sharpest edge on this page for a block author, and it is silent by design: the
drop is `LogicBlockContractBase`'s (`contracts.md`, `AC-BIND-009.*`), the warning that a contract went
unmapped is issued once at start-up, and after that a `Set` on an unwired output is indistinguishable
from a `Set` on a wired one. **There is no way to ask.** A block whose own diagnostics depend on
knowing — a heat pump that must report an unwired contact rather than pretend — has no supported
answer today; VION-130 carries what it would take. A face that *is* mapped but not yet
linked is the other case and is not silent: it refuses the write, naming the contract and
when writing becomes legal (`AC-BIND-009.*`).

`AC-IO-003.3` holds on every face. An input face given an output's message raises nothing and an
output face given an input's does the same. An input's handler given any contract message publishes
nothing, because an input carries no command in either direction; an output's handler tests for the
one command type it carries and does nothing for any other (`DigitalOutputHandler.cs:94` and
`AnalogOutputHandler.cs:94`, an `if` with no else); and a provider face's handler, whose body is
empty, publishes nothing for any of them. Only a mis-declared `[ScenarioWire]` can deliver a message
to the wrong quadrant, which is why the rule is silence and not a refusal.

`AC-IO-003.4` is the positive `AC-IO-003.2` is the absence of, and the two are indistinguishable from
inside the block: one call either sends the face's own message to the actor `AC-IO-003.1` names or
drops it, with no answer either way.

## The handler on the wire

Each hardware face has a handler actor that carries it between the block and MQTT. The provider faces
have handlers too, but only as declarations — see *Development surface* below.

### Registration

- `AC-IO-004.1` (Ubiquitous): THE SYSTEM SHALL subscribe each hardware face's handler to that
  family's state topic under the service-provider wildcard prefix, and SHALL claim that family's
  topic prefix as its routing key.
- `AC-IO-004.2` (Event-driven): WHEN a registration request arrives THE SYSTEM SHALL derive and send
  its registration afresh and answer the request, however many have come before.
- `AC-IO-004.3` (Ubiquitous): THE SYSTEM SHALL have a provider face's handler subscribe to no topic,
  claim an empty routing key and decode nothing from an MQTT message that reaches it, while still
  answering a registration request.

An output's handler subscribes the **state** topic and publishes to the **set** topic; it never
subscribes what it publishes. `AC-IO-004.2` is the re-subscribe path: a handler holds no registration
state, so a runtime re-issuing the request after a broker reconnect gets a fresh registration and
nothing goes stale. `AC-IO-004.3` is why the development-only marking is load-bearing rather than
cosmetic — the empty routing key a provider handler would claim poisons a routing table matched by
prefix (`contracts.md`, `AC-BIND-015.2`). Its decode arm is empty rather than defensive: subscribing
nothing is what keeps a message away, and the empty body is what makes the consumer handlers the
whole of this area's decode surface.

### Decode

- `AC-IO-005.1` (Event-driven): WHEN a state message arrives THE SYSTEM SHALL deliver its value to
  every logic-block contract mapped to the service-provider contract the topic names.
- `AC-IO-005.2` (Event-driven): WHEN a state message's payload is not one the schema accepts THE
  SYSTEM SHALL drop the message, delivering nothing to any block.
- `AC-IO-005.3` (Ubiquitous): THE SYSTEM SHALL read a state message's value, on an analog and a
  temperature input also its fault, and no other field of its payload, taking the contract identity
  from the topic.
- `AC-IO-005.4` (Event-driven): WHEN a state message names a service-provider contract no logic-block
  contract is mapped to THE SYSTEM SHALL drop it, and SHALL replay nothing when a mapping later
  arrives.
- `AC-IO-005.5` (Event-driven): WHEN a state message is not labelled with the schema name of the
  payload type its topic carries THE SYSTEM SHALL drop the message, delivering nothing to any block,
  a message carrying no label at all included.

`AC-IO-005.2` is what the payload's own decode buys. It refuses an empty payload, one truncated
anywhere, one that is not JSON at all, a bare `null` document, and a value of a type the member does
not hold — a real number on a digital topic; a truth value, a quoted number, or a quoted `NaN`,
`Infinity` or `-Infinity` on an analog or a temperature one; a fault that is not text. A fault whose
name the payload library does not know is not refused: it reads as `Error`, so a reason added later
never costs a block the message. What it accepts is a document carrying no `value` member at all,
which reads as the member's default and is delivered; the wire cannot distinguish that from a
publisher that meant the default.

`AC-IO-005.5` names the payload type rather than inspecting it, and it is judged **before** the
decode, so a foreign payload is refused by name rather than by whatever the decode happens to make of
it. Every publisher on this wire sets the payload type's name as the message's schema user property,
and the service-provider side of the same wire refuses a message whose label is missing or names
another type; this side refuses on the same two grounds, which is why a message with no label is
refused rather than admitted on the strength of its bytes.

The two checks overlap without either being redundant. A neighbouring family's document is
refused twice over — by its label here, and by its value's type at `AC-IO-005.2` had it carried this
topic's label — but only the label can refuse a *sibling* payload of the same shape, a `DoStatePayload`
on a `di/state` topic, whose document is byte-for-byte what this topic's own payload would be.

The drop is **reported at warning level**, which is what keeps it from trading one silence for
another: the bound blocks hold their last value for as long as the mislabelling lasts, and no other
part of the system reports that. Nothing routine reaches the arm — the topic carries one payload type,
every publisher labels it, and the volume is the publisher's own state-change rate. `AC-IO-005.2`'s
refusal stays at debug for the opposite reason: state is published retained, so a retained-clear
reaches it on a topic nothing is wrong with. Neither level is a criterion, log text being no contract
([`../testing-conventions.md`](../testing-conventions.md) § 15).

`AC-IO-005.3` is a rule about the topic: a member of a state document that the criterion does not
name is ignored, whatever endpoint it names — a fault on a digital state included — so the identity
a captured message is interpretable against is the topic's alone. `AC-IO-005.4` fixes a block's
first value: this area issues no read of its own, so a block sees the next state message after its
contract is linked, and one that arrives before is dropped. Both hardware abstraction layers publish
state retained, which is what makes that first value arrive at all.

### Publish

- `AC-IO-006.1` (Event-driven): WHEN a block sets an output THE SYSTEM SHALL publish the command
  through the MQTT client actor to that output's set topic under the service-provider contract's
  identity, naming a response topic under the runtime's own identifier.
- `AC-IO-006.2` (Ubiquitous): THE SYSTEM SHALL publish each command under a correlation identifier of
  its own, labelled with its payload type's schema name and the JSON content type, not
  retained, and carrying that payload type's encoding of the commanded value and nothing else.
- `AC-IO-006.3` (Ubiquitous): THE SYSTEM SHALL publish one command for each service-provider contract
  the block's output is mapped to.
- `AC-IO-006.4` (Event-driven): WHEN a block sets an output mapped to no service-provider contract
  THE SYSTEM SHALL drop the command, leaving the block nothing to observe.
- `AC-IO-006.5` (Ubiquitous): THE SYSTEM SHALL build a command's topic once per service-provider
  contract and keep it for the life of the handler, so the topic a contract is commanded on is the
  one the installation topic yielded when that contract was first commanded.

`AC-IO-006.2`'s schema label is not decoration: the far side dispatches on it, and this area reads the
one a state message carries (`AC-IO-005.5`), so the label is load-bearing in both directions.

`AC-IO-006.1`'s response topic is where a service provider answers a command — including where it
answers that the command **failed**. Nothing in the runtime subscribes it. So a set that the far side
refused is invisible to the block, and the only evidence a command took effect is the retained state
that follows a successful one, arriving as `AC-IO-002.4`. Subscribing it would be a new wire
behaviour: a new message type, a new arm, and a decision about what a block observes.

`AC-IO-006.4` leaves the *block* nothing to observe, which is the criterion; it does not leave the
*operator* nothing. Once the handler holds a link map, it reports the first drop per logic-block
contract at warning level, and stays quiet for that contract until the next link map arrives — a block
drives its output on every state change, so reporting each one would bury the log. Before the first
link map the drop is silent, because the runtime links the block actors before it links the contracts,
so a block that writes from `Ready()` reaches the arm on a correctly mapped gateway and an unmapped one
alike. None of this is what makes an absent mapping visible: a contract the configuration maps to
nothing never reaches the handler at all, its write being dropped a layer earlier, and the warning an
operator sees for it is the block's own at start-up (`contracts.md`, `AC-BIND-009.*`). Like
`AC-IO-007.3`'s refusal, the line is a trace and not a criterion: nothing may depend on its text, its
level or its once-ness.

`AC-IO-006.5` states both halves of the cache deliberately. A handler is resolved per actor, so its
cache lives as long as that actor and holds an entry for every contract it has ever commanded — the
map being replaced does not release one. The growth is bounded by the configuration and is not the
interesting half; the interesting half is the asymmetry with the inbound side. A command's topic is
built once and kept, while the prefix a *received* message is matched against is recomputed from the
installation topic on every message (`Vion.Dale.Sdk/Mqtt/MqttMessageExtensions.cs:163`), and the topics
a handler subscribes are re-prefixed each time it registers *(inferred — the prefixing is applied by
the MQTT client outside this repository, which `Vion.Dale.Sdk/Mqtt/MqttHandlerActorExtensions.cs:25-28`
documents)*. A face could therefore receive under one installation while commanding another — except
that the installation topic cannot move under it: the setter keeps the first value it is given and
silently ignores every later one (`Vion.Dale.Sdk/Mqtt/MqttConfiguration.cs:33-41`, `BIND`'s surface,
cited not restated). So the pinning is a bound worth knowing and not a hazard, and the two sides
cannot diverge.

## The value

- `AC-IO-007.1` (Ubiquitous): THE SYSTEM SHALL carry one bare value on each message of a face — a
  truth value on a digital face, a real number on an analog or a temperature one — with no unit,
  range, scale, deadband or timestamp alongside it, and SHALL carry a fault alongside it on an
  analog and a temperature input alone.
- `AC-IO-007.2` (Ubiquitous): THE SYSTEM SHALL carry any finite value its type can hold unaltered in
  both directions, rejecting and clamping none of them.
- `AC-IO-007.3` (Event-driven): WHEN a block commands an analog output with a value that is not finite
  THE SYSTEM SHALL publish no command.

`AC-IO-007.1` is a contract, not an omission. Units, ranges and presentation belong to the block's own
service properties ([`emission.md`](emission.md)); scaling and engineering conversion belong to the
block. Nothing here interprets a value, so what a number means is an agreement between the block and
the provider, and no criterion can prove it here:

- **An analog value is a share of the signal's nominal range**, on inputs and outputs: 0 is its lower
  end and 1 its upper end, linear in the signal. On a 4 to 20 mA input 0 is 4 mA and 1 is 20 mA. A
  range through zero keeps 0 at zero, so −10 to 10 V is −1 to 1. What 0 and 1 stand for, 0 to 10 bar
  or 0 to 100 %, is the block's to know, and so is a sensor whose span is not the terminal's: 4 to
  20 mA on a 0 to 20 mA input reads 0.2 to 1.
- **A temperature is in degrees Celsius, as measured.** The contract type fixes the unit.
- **A reading past the range arrives as measured**, such as 1.02. A block that wants 0 to 1 clamps for
  itself. An output commanded outside its range is the provider's to refuse.

`AC-IO-007.2` has one asymmetry worth stating once so nobody re-derives it. Outbound, every command
writes its value member whatever the value is, so `-0.0` reaches the far side as `-0` and a `false`
command is distinguishable from one that was never sent. Inbound the distinction is the publisher's
to make and not this area's: a document carrying no value member reads as the member's default, so a
publisher that omits it is indistinguishable from one that meant `false` or `0`. The two halves are
one rule and are tested as one, with the digital rows being the whole of a truth value's domain and
the analog and the temperature rows the extremes a `double` reaches.

`AC-IO-007.3` exists because JSON has no number for a non-number or either infinity, so no document
can carry one. The block observes nothing, as with any command the far side never acts on
(`AC-IO-006.1`); the handler reports the drop at warning level, which is a trace and not a criterion.
The inbound counterpart needs no rule of its own: a document spelling such a value as a string is a
value of a type the member does not hold, which `AC-IO-005.2` refuses.

## The fault

An analog and a temperature input say when their value is not good. The fault stands beside the value
and is absent while the value is good; it is `Vion.Contracts`' `InputFault`, one of two reasons.

| `Fault` | Means | The value beside it |
|---|---|---|
| `null` | the value is good, or none has arrived | the reading |
| `OutOfRange` | the signal is past its range | a reading to use with care, or the range's end where the hardware clamps; it shows the side |
| `Error` | the sensor or the terminal reports an error, or the terminal cannot be read | 0, and not a measurement |

- `AC-IO-011.1` (Event-driven): WHEN a state carrying a fault reaches an analog or a temperature
  input THE SYSTEM SHALL raise the face's change event with the state's value, the face already
  reporting that fault when the event is raised.
- `AC-IO-011.2` (Event-driven): WHEN a state carrying no fault reaches an analog or a temperature
  input THE SYSTEM SHALL report no fault on the face, whatever it reported before, a state whose
  fault is null included.
- `AC-IO-011.3` (State-driven): WHILE an analog or a temperature input has received no state THE
  SYSTEM SHALL report no fault on the face.
- `AC-IO-011.4` (Event-driven): WHEN an analog or a temperature input provider drives a value with a
  fault THE SYSTEM SHALL deliver both to the paired input.

`AC-IO-011.1` orders the two so that a handler of `InputChanged` reads the fault of the value it was
given. The event fires for a faulted state as for any other (`AC-IO-002.7`), so **a block that does
not look at `Fault` takes a faulted value for a good one** — beside `Error` it takes 0, and a block
reading a temperature may heat on it. The number alone never says that it is not good: hardware that
clamps reads exactly 0 for a signal below its range.

`AC-IO-011.2` makes the fault a property of the last state and not a latch. A block that wants to hold
a fault, or to wait before it trusts a value again, does so itself.

`AC-IO-011.3`'s null is the same one a good value gives. A block that must tell "good" from "nothing
yet" notes that an event came. A fault is no sign of life either: a provider that stops says nothing
more, and its last state stays.

`AC-IO-011.4` is the simulator's side. `IAnalogInputProvider` was published without the operation, so
there it has a default body, and an implementation that does not override it throws
`NotSupportedException`: driving the value alone would turn a fault into a good value without a word.

## Multiplicity and development surface

- `AC-IO-008.1` (Ubiquitous): THE SYSTEM SHALL declare an output face and every provider face to
  accept at most one consumer, and SHALL leave an input face unconstrained.
- `AC-IO-008.2` (Ubiquitous): THE SYSTEM SHALL declare every provider face development surface on the
  face and on its handler alike, and no hardware face on either.
- `AC-IO-008.3` (Ubiquitous): THE SYSTEM SHALL declare on every handler the message types its
  contract carries, a provider face's declaration being its consumer's with the directions exchanged.

`AC-IO-008.1` is decision `0021`'s rule, not an oversight: an output is single-writer because two
blocks commanding one contactor is a configuration error, and any number of blocks may read one input.
The SDK declares and never enforces it; enforcement is the cloud's at activation
(`contracts.md`, `AC-BIND-014.*`), and what reaches the introspection document is
`introspection.md`'s `AC-INTRO-015.6` — which omits the unconstrained default, so an input face's
absence of a consumer limit is the declaration.

`AC-IO-008.2` is two declarations with no compiler-enforced link between them (`AC-BIND-015.1`), so
this area's suites are what hold the ten in step. Each does different work: the contract type's
keeps a block that binds one out of the packed document (`AC-INTRO-002.6`) and is what the production
runtime refuses a configuration on; the handler's is what a production host's type scan filters on
(`AC-BIND-015.3`).

`AC-IO-008.3`'s declarations are read by the development host alone (`AC-SCEN-014.*`). This page
states that all ten are present and that the provider five mirror the consumer five; what the host
does with them is `scenarios.md`'s.

## Registration and the published surface

- `AC-IO-009.1` (Ubiquitous): THE SYSTEM SHALL register each package's hardware-face handlers with a
  host's service container and no others, one instance per actor.
- `AC-IO-009.2` (Ubiquitous): THE SYSTEM SHALL classify every public type either package ships as
  published or internal surface.

`AC-IO-009.1`'s omission is the point: a provider face's handler is registered by nothing and
constructed by nobody. A production host's scan drops it before it would resolve one
(`AC-BIND-015.3`), and the development host discovers it by its wire declaration and stands a generic
handler up under its class name instead (`AC-SCEN-014.*`). The three method bodies of each provider
handler therefore never run on any host — they exist so that the type carries its declarations and its
name. The per-actor lifetime is what `AC-IO-006.5`'s bound rests on.

All three packages carry `[assembly: DaleSharedAssembly]`, so every plugin binding them shares one
instance and one type identity (`plugin-loading.md`, `AC-PLUG-005.*`). That is not optional here:
the message types of `AC-IO-001.2` cross the plugin boundary on every round-trip.

`AC-IO-009.2` is author discipline with a partial gate behind it. All three packages carry the
analyzer reference, so `DALE014` judges a public type that carries neither mark — but only inside a
namespace the package declares as published surface, and each package declares its face namespaces
and not its root. A public type in the root escapes the diagnostic, which is how the registration
class went unmarked; it is marked now. The same shape elsewhere in the SDK is decision
[`0145`](../../architecture/decisions/0145-public-api-ratchet-covers-every-shipped-package.md)'s to
close, which arms a declaration rather than marking one type.

The classification is also what the API manifest is drawn from: a `[PublicApi]` type takes a row in
`docs/snapshots/publicapi-manifest.json` and an `[InternalApi]` one is deliberately kept off it,
which is why marking the registration class internal changed no row. The rows this area holds are
seven each for the digital and the analog package — the four faces and the three message types — and
four for each of their TestKits; the temperature package has three, its two faces and its message
type, and its TestKit two. The manifest is regenerated and diffed by `.github/workflows/publish.yml`
(the `drift-and-docs` job's "Generate API reference and manifest" step generates it; its "Regenerate
snapshots" step regenerates it, and the steps after it commit a drift onto the pull request head or
warn on `main`). The manifest rule itself is `SYS-API-*` in [`_invariants.md`](_invariants.md),
which this page cites rather than restating.

## The mirror

The packages ship one design, each file's counterpart differing only in the value type it carries
and in what that value type implies. That is a rule about how the packages are *changed*, not
something a consumer can observe of either one, so it mints no criterion
([`../spec-process.md`](../spec-process.md) § IDs & EARS) — and it is a contract on every change,
not an observation about today: a fix applied to one package is applied to the others in the same
commit, or the change doc says why not.

**Digital against analog.** What the diff legitimately still shows, after normalising
`Digital`/`Analog` and the payload type names, is the value type itself, `bool` against `double`;
the fault on the analog input, its message, its handler and its provider face (`AC-IO-011.*`), which
a digital input has none of because no known hardware reports one; what the analog
documentation says a value means; the analog output handler's refusal of a non-finite command
(`AC-IO-007.3`), which a truth value has no counterpart for; the English article each package's noun
takes; each package's `using` block sorted by its own namespace names, which puts
`Vion.Dale.Sdk.Core` in a different place in each `ConfigureServices.cs`; and the wire's own
abbreviations `DI`/`DO` and `AI`/`AO` inside log templates.

**Analog against temperature.** The temperature package is the analog one's input half; it has no
output, since nothing commands a temperature through this contract. What the diff still shows, after
normalising `Analog`/`Temperature` and `Ai`/`Ti`, is the missing output registration, the English
article, what the documentation says a value means, and the two default bodies on the analog faces:
`Fault` and `Drive(value, fault)` joined interfaces that were already published, and the temperature
faces had them from the start.

Nothing else survives the normalisation, and anything that does is a residue to fix or to add to
these lists.

## Test discipline

Each package has its own test suite, `Vion.Dale.Sdk.DigitalIo.Test`, `Vion.Dale.Sdk.AnalogIo.Test`
and `Vion.Dale.Sdk.TemperatureIo.Test`, mirror projects in the solution. A handler is driven through
its own message loop — `HandleMessageAsync` against a mocked actor context — because everything a
handler does outwardly is what it hands that context. Inbound payloads are written as the literal
JSON a hardware-abstraction layer puts on the wire rather than serialized through the context the
handler decodes with, so an arrangement cannot inherit the naming policy it exists to check;
outbound assertions are the exact document. **No test in this area reaches a broker, the development
host or a device**, and none asserts on a log call
([`../testing-conventions.md`](../testing-conventions.md) § 15): where the behaviour is a refusal,
the assertion is that nothing reached a block.

One criterion states one rule, with the digital, the analog and the temperature member of a family as
its rows — the packages are one design, so a criterion per package would multiply the page and say no
more.

One suite outside this area proves criteria of it and is cited, never copied: the development host's
SmokeHost scenarios, which drive the four round-trips and a fault through a pair over a live host at
Tier 1 (`AC-SCEN-*`) while the suites here own the in-process half. The packages' TestKit test
projects are **not** cited here. What they assert is that the TestKit's raise-and-verify helpers
pair up over a fixture block — the helpers' own contract, not a rule this page declares — and citing
one would additionally hold it to the gated test style, which is the rewrite the TestKit area's own
pass owns. Cross-citing them is that pass's call, not this one's.
