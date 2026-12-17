# NavLink v1: protocol specification (Phase S / R0, 2026-12-17)

**Status: FROZEN as v1.0 for off-device prototyping.** Changes after this point are either additive within v1 (section 11) or a new major version. Nothing here has been run on a VP2 or over a real PCF link. The transport assumptions come from doc 19 (12.x static analysis). The unit's own LIVE 5.9.6 host is unanalysed.

Reference implementations (off-device, this project): C# core `navlink/core/` (unit side), Python simulator and second validator `navlink/sim/` (phone side). Shared conformance corpus: `navlink/spec/examples/` and `navlink/spec/maneuvers.tsv`. See doc 21.

Key words MUST, SHOULD and MAY have their RFC 2119 meaning.

## 1. Roles and scope

- **Phone** (Android): owns GPS, maps, routing, voice guidance. It runs the NavLink **server**.
- **Unit** (VP2 plugin): display and input endpoint only. It is the **client**, polls the phone, and never sends commands, vehicle data or audio.
- One phone serves one unit. No authentication in v1: the link is the paired Bluetooth PCF session (doc 19 §1). A wider exposure would need v2.
- Out of scope for v1: map images, lane guidance, voice, POI search, phone-to-unit push, unit-to-phone commands.

## 2. Design rules

1. **No clock synchronisation.** No message carries an absolute timestamp that the other side must interpret. Freshness uses the phone-measured `age` plus the unit's own round-trip measurement (section 6.3).
2. **Small, flat JSON**, integers only (no fractions or exponents in known fields), short keys, UTF-8.
3. **Unit-initiated short polling** (no long-poll in v1). The poll *is* the heartbeat.
4. **Fail safe:** when in doubt the unit withdraws guidance rather than show old data as current.
5. **Icons are never transmitted.** The unit maps a stable manoeuvre id to a locally stored PNG (section 7).

## 3. Protocol version

- Protocol version is an integer `v`, 1..255. This document defines **v = 1**.
- The unit announces the range it supports in the hello request (`min`, `max`). The phone picks the highest version both support and returns it in `hello.v`.
- Every `hello` and `state` message carries `v`. Within a session `v` MUST NOT change.
- The `err` message format is **version-independent and frozen**, so a phone of any future version can tell an old unit that it is incompatible.

## 4. HTTP binding

| Item | Value |
|---|---|
| Transport | HTTP/1.1 GET over the PCF virtual network (doc 19 §1, §5); off-device: any host/port |
| Server | phone, `192.168.1.1:80` on the PCF link (INFERRED from 12.x; unverified) |
| Client | unit plugin (doc 19: `BasicPcfConnection`/`JsonRequest` pattern) |
| Outstanding requests | **at most one** at a time |
| Request timeout | 2 500 ms (client) |
| Response | `Content-Type: application/json; charset=utf-8`, `Content-Length` present, `Cache-Control: no-store` |
| Request URL | ≤ 128 bytes; unknown query parameters MUST be ignored by the phone |

Paths (no version in the path, so any phone can answer the handshake):

| Request | Purpose | Success | Errors |
|---|---|---|---|
| `GET /navlink/hello?min=<a>&max=<b>` | handshake, version negotiation | 200 `hello` | 426 VERSION, 400 BADREQ |
| `GET /navlink/state?v=<v>&sid=<sid>` | poll the current navigation state | 200 `state` | 410 SESSION, 426 VERSION, 503 BUSY, 400 BADREQ |
| anything else | | | 404 (no body required) |

HTTP status to error mapping. The client uses the `err.code` from the body when the body is a valid `err` message; otherwise it maps the status:

| Status | Code | Client action (section 5) |
|---|---|---|
| 400 | BADREQ | drop the session, back off, re-handshake |
| 404 | (none) | **No NavLink service** on the phone: retry the handshake every 30 s |
| 410 | SESSION | re-handshake **immediately** (link is alive) |
| 426 | VERSION | **Incompatible**: stop polling, retry the handshake every 30 s |
| 503 | BUSY | wait `retry` ms (default 1 000), keep the session |
| other 5xx / any other | INTERNAL | back off, keep the session |

## 5. Connection, heartbeat and reconnection (client behaviour)

```
            ┌──────────┐ hello OK ┌──────────┐ state 200 every poll ┌──────────┐
 start ───► │HANDSHAKE ├─────────►│ POLLING  │◄────────────────────►│ (same)   │
            └────┬─────┘          └────┬─────┘                      └──────────┘
                 │426/VERSION          │ transport error / timeout / 5xx: back off 1, 2, 3, 3 … s,
                 ▼                     │   then poll again WITH THE SAME sid
         ┌──────────────┐              │ 410 SESSION: handshake at once (new sid)
         │ INCOMPATIBLE │◄──404 (NoService variant)  3 consecutive invalid replies: drop sid, back off, handshake
         │ retry 30 s   │              │ 5 consecutive out-of-order seq: drop sid, handshake
         └──────────────┘
```

| Parameter | v1 value | Note |
|---|---|---|
| Poll interval | `hello.poll` (default 1 000 ms, allowed 250..10 000), clamped by the client to ≥ 500 ms | polls are scheduled from the previous *send* time |
| Request timeout | 2 500 ms | a late reply after the timeout is ignored |
| Backoff after failures | 1 000, 2 000, 3 000 ms, then 3 000 ms | reset by any valid reply |
| Link considered **lost** | no valid reply for > 5 000 ms | |
| Data **ageing** (stale marker) | data age > 3 000 ms | guidance dimmed, "No update N s" |
| Data **expired** | data age > 10 000 ms | guidance withdrawn |
| Incompatible / no-service retry | 30 000 ms | no hammering |
| Max consecutive invalid replies | 3 | then a new handshake |
| Max consecutive out-of-order replies | 5 | protects against a phone that reset `seq` but kept `sid` (a phone bug) |

- **Heartbeat:** every successful poll reply (including a repeat of an unchanged `seq`) proves the link is alive. There is no separate heartbeat message.
- **Phone sleep and disconnection** look the same to the unit (transport errors or timeouts). It keeps polling with backoff and resumes the **same session** when the phone answers again.
- **Phone restart** (service or app restart, phone reboot): the phone has a new `sid`, so the old `sid` gets 410 SESSION, and the unit re-handshakes at once and accepts the new session's `seq` from 1.
- The unit MAY also react to host link events (12.x `PcfChanged`) by treating them as a transport failure (`OnLinkDown`).

## 6. Sessions, sequence numbers and freshness

### 6.1 Session identifier
- `sid`: exactly 8 lowercase hex digits (`^[0-9a-f]{8}$`), random (32 bits) and chosen by the phone **each time the NavLink service starts**. It identifies that service instance; the phone does not expire it while running.
- A `hello` returns the current `sid`. Repeating `hello` within the same service instance returns the same `sid`.
- `state` requests carry the `sid`; a mismatch is answered with 410 SESSION.
- A `state` reply whose `sid` or `v` differs from the client's session is **invalid** and is discarded.

### 6.2 Sequence number
- `seq`: integer 1..2 147 483 647, per session, **incremented by one for every new navigation sample** the phone takes. A sample is a reading from the navigation source, or a re-confirmation that the current source data is still valid (section 6.3). It is not incremented merely because a poll arrived.
- At the maximum, the phone MUST start a new session (new `sid`) instead of wrapping. At 1 Hz that is 68 years.
- Client rules, per session:
  - `seq` > last accepted: **accept** (render). Gaps are normal (the unit polls slower than the phone samples).
  - `seq` = last accepted: **duplicate**. The link is alive, nothing is re-rendered, and the age bound is **not** refreshed. A different payload under the same `seq` is a phone bug: counted and ignored.
  - `seq` < last accepted: **out-of-order**. Discarded silently (counted).
  - After a new handshake, tracking restarts (the first `seq` is always accepted).

### 6.3 Message age and staleness (no clock sync)
- `age` (ms, 0..3 600 000): measured **by the phone** at the moment it serialises the reply, as the time elapsed since the phone obtained the sample from the navigation source.
- The phone MUST take a fresh sample (new `seq`, age ≈ 0) at least once per second while the navigation source is known to be alive. For event-driven sources such as a notification, a re-check that the guidance notification is still posted counts as a sample. If the source stops (navigation app frozen or killed), the phone MUST keep answering with the old sample and a growing `age`.
- The unit converts `age` into a conservative **local** bound using its own monotonic clock: `source_time ≥ t_receive − RTT − age`, so `data_age(now) ≤ now − (t_receive − RTT − age)`. RTT is the unit-measured request round-trip, which bounds the one-way delay. Delayed messages therefore only make data look **older**, never fresher.
- Duplicates never tighten the bound. Otherwise a replayed or cached copy would keep old data looking fresh; the co-simulation found this and the rule was fixed (doc 21 §5).
- Thresholds: fresh ≤ 3 000 ms; **ageing** 3 000–10 000 ms (dimmed, "No update N s"); **expired** > 10 000 ms (guidance removed; a "navigation data stale" screen if the link is up, "phone disconnected" if not).
- With 1 s sampling and 1 s polling the expected worst-case age is about 2 s plus RTT (simulated: ≤ 2.1 s on a clean link).

## 7. Manoeuvre identifiers

Stable table, `navlink/spec/maneuvers.tsv` (authoritative). Ids are **never renumbered or reused**; unknown or reserved ids (0..255) MUST be shown with the icon of id 0 (`generic`), so the table can grow without a version change.

| Id | Name | Id | Name |
|---|---|---|---|
| 0 | UNKNOWN (generic) | 13 / 14 | MERGE_LEFT / MERGE_RIGHT |
| 1 | DEPART | 15 / 16 | RAMP_LEFT / RAMP_RIGHT |
| 2 | STRAIGHT | 17 | FERRY |
| 3 / 4 / 5 | SLIGHT_LEFT / LEFT / SHARP_LEFT | 18 / 19 / 20 | ARRIVE / ARRIVE_LEFT / ARRIVE_RIGHT |
| 6 / 7 / 8 | SLIGHT_RIGHT / RIGHT / SHARP_RIGHT | 21 | WAYPOINT |
| 9 / 10 | UTURN_LEFT / UTURN_RIGHT | 30, 31–38 | RB_ENTER, RB_EXIT_1..8 (counter-clockwise, right-hand traffic; 38 = exit 8 or later) |
| 11 / 12 | KEEP_LEFT / KEEP_RIGHT | 40, 41–48 | RBCW_ENTER, RBCW_EXIT_1..8 (clockwise, left-hand traffic) |

Reserved: 22–29, 39, 49–255. The mapping from Android sources (Google Navigation SDK `Maneuver`, OsmAnd `TurnType`) to this table is the phone's job (doc 23 §4).

## 8. Messages

All messages are one JSON object (RFC 8259), UTF-8 (a BOM is tolerated), **≤ 1 024 bytes**, nesting depth ≤ 4 (containers only; the top level counts as 1), ≤ 32 members per object or array. Keys are case-sensitive; **duplicate keys are invalid**. Unknown members (any JSON type) MUST be ignored. Known numeric fields MUST be JSON integers (`5`, not `5.0` or `5e0`).

Strings: counted in Unicode code points after unescaping. Control characters (U+0000–U+001F, U+007F–U+009F) and unpaired surrogates are invalid. The unit replaces glyphs its font lacks; that is a display concern, not a protocol one.

### 8.1 `hello` (phone → unit, reply to the handshake)

| Key | Type | Req | Range / default | Meaning |
|---|---|---|---|---|
| `t` | string | yes | `"hello"` | |
| `v` | int | yes | 1..255 | chosen version |
| `sid` | string | yes | 8 lowercase hex | session id |
| `poll` | int | no | 250..10 000, **default 1 000** | suggested poll interval, ms |
| `srv` | string | no | ≤ 32 chars, default `""` | phone app name/version (logs only) |

### 8.2 `state` (phone → unit, reply to a poll)

| Key | Type | Req | Range / default | Meaning |
|---|---|---|---|---|
| `t` | string | yes | `"state"` | |
| `v` | int | yes | = session version | |
| `sid` | string | yes | = session sid | |
| `seq` | int | yes | 1..2 147 483 647 | section 6.2 |
| `age` | int | yes | 0..3 600 000 ms | section 6.3 |
| `st` | int | yes | 0..4 | route status: 0 no route, 1 guiding, 2 recalculating, 3 arrived, 4 no position (phone has no GPS fix). Values outside 0..4 are invalid in v1 |
| `man` | int | if st=1 | 0..255 | next manoeuvre id (section 7) |
| `dist` | int | if st=1 | 0..1 000 000 m | distance to the next manoeuvre |
| `rd` | int | if st=1 | 0..5 000 000 m | remaining distance to destination |
| `rt` | int | if st=1 | 0..360 000 s | remaining journey time |
| `eta` | int | if st=1 | 0..14 399 | ETA as **minutes after the phone's local midnight** of the day the reply is produced; ≥ 1 440 means a later day (shown as `HH:MM +N`). The phone computes it in its own time zone, so the unit's clock is irrelevant |
| `road` | string | no | ≤ 64 chars, default `""` | road **after** the next manoeuvre ("onto") |
| `cur` | string | no | ≤ 64 chars, default `""` | road currently driven |
| `spd` | int | no | 0..300 km/h; absent = unknown | phone-measured speed (not displayed in v1 UI) |
| `lim` | int | no | 0..300 km/h; 0 = no limit; absent = unknown | speed limit |
| `dn` | int | no | 0 auto (default), 1 day, 2 night | display theme preference; `auto` follows the unit's own hint |

When `st ≠ 1` the guidance fields are optional and, if present, are range-checked but not used for display (except `road` on the arrived screen).

### 8.3 `err` (phone → unit; version-independent)

| Key | Type | Req | Meaning |
|---|---|---|---|
| `t` | string | yes | `"err"` |
| `code` | string | yes | `VERSION`, `SESSION`, `BADREQ`, `BUSY`, `INTERNAL`; any other value is invalid |
| `msg` | string | no | ≤ 128 chars, diagnostic only |
| `min`, `max` | int | VERSION only, optional | versions the phone supports |
| `retry` | int | BUSY only, optional | 0..60 000 ms |

## 9. Validation errors (unit side)

A body is checked in this order; the first failure decides the code (names as in `ValidationError`, used by both implementations and by `examples/invalid/expected.tsv`):

`Empty` → `TooLarge` (> 1 024 bytes) → `BadUtf8` → `BadJson` (syntax, trailing data, leading zeros, NaN, unquoted keys…) / `DuplicateKey` / `TooDeep` / `TooManyMembers` → `NotObject` → `MissingField` (incl. missing `t`) → `UnknownType` → per field: `WrongType`, `OutOfRange`, `BadString` (length or forbidden characters), `BadSid`.

An invalid reply is discarded and counted; three in a row trigger a new handshake (section 5). It never changes the displayed data.

## 10. Examples

Valid (all in `navlink/spec/examples/valid/`):
```json
{"t":"hello","v":1,"sid":"9f2c41d0","poll":1000,"srv":"NavLinkSim/0.1"}
{"t":"state","v":1,"sid":"9f2c41d0","seq":1842,"age":120,"st":1,"man":7,"dist":350,"road":"Via Roma","cur":"Corso Italia","rd":9800,"rt":1260,"eta":1062,"spd":47,"lim":50,"dn":1}
{"t":"state","v":1,"sid":"9f2c41d0","seq":2,"age":0,"st":1,"man":2,"dist":1200,"rd":5000,"rt":300,"eta":600}
{"t":"state","v":1,"sid":"9f2c41d0","seq":77,"age":300,"st":2,"spd":30}
{"t":"state","v":1,"sid":"9f2c41d0","seq":5,"age":0,"st":1,"man":4,"dist":80,"rd":800,"rt":90,"eta":61,"lane":[{"d":3,"r":true}],"x_future":1.5}
{"t":"err","code":"VERSION","min":2,"max":3,"msg":"unsupported protocol version"}
{"t":"err","code":"BUSY","retry":2000}
```
(The fifth shows forward compatibility: unknown `lane` and `x_future` are ignored.)

Malformed (35 files in `examples/invalid/`, expected code in `expected.tsv`). A selection:

| Body | Rejected as |
|---|---|
| *(empty)* | Empty |
| 1 068-byte state with padding | TooLarge |
| `…"road":"Via \xC3\x28"…` (bad UTF-8 bytes) | BadUtf8 |
| `{"t":"state","v":1,…,"seq":1,` (truncated) | BadJson |
| `{"t":"state","v":01,…}` / `"seq":NaN` / `{t:"state"}` | BadJson |
| `{…,"seq":1,"seq":2,…}` | DuplicateKey |
| `{…,"x":[[[[[1]]]]]}` | TooDeep |
| state without `seq` / guiding state without `dist` | MissingField |
| `"seq":"1"` / `"seq":1.0` | WrongType |
| `"seq":0` / `"dist":-5` / `"st":9` / `"man":256` / `"eta":14400` / `"age":3600001` | OutOfRange |
| `"road"` of 65 characters / containing `\u0007` / a lone `\ud83d` | BadString |
| `"sid":"9F2C41D0"` / `"sid":"abc"` | BadSid |
| `{"t":"map","v":1}` | UnknownType |
| `{"t":"err","code":"TEAPOT"}` | OutOfRange |

## 11. Evolution rules

- **Within v1** (no version change): new *optional* fields, new manoeuvre ids in reserved ranges, new `srv` values. Old units ignore them.
- **New major version** for: new `st` values, changed meaning or range of an existing field, new required fields, a new transport (long-poll, push), authentication, map tiles.
- A v2 phone SHOULD keep answering `min=1&max=1` handshakes with v1 for as long as old units exist, or else return 426 VERSION so the unit shows "incompatible".

## 12. Limits summary

| Item | Limit |
|---|---|
| Body | ≤ 1 024 bytes (simulated state replies: 125–202 B, mean 188 B; hello 71 B) |
| Road names (`road`, `cur`) | ≤ 64 code points (the phone MUST truncate) |
| Depth / members | ≤ 4 / ≤ 32 |
| Integers | as per field tables; all fit in signed 32-bit |
| Poll rate | ≥ 500 ms at the unit (≤ 2 req/s); default 1 req/s ≈ 0.3–0.6 KB/s including HTTP headers (THEORETICAL; real PCF overhead UNKNOWN) |
