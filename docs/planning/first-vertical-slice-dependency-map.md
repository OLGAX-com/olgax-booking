# Olgax Book — First Vertical-Slice Dependency Map (CP-1.4)

**Project:** Olgax Book (`OLGAXBOOK`)  
**Verified Plane Snapshot:** `76` work items · `176` dependency edges · `0` cycles  
**Current State Totals:** `3 Done` (`OLGAXBOOK-1, 2, 5`), `2 In Progress` (`OLGAXBOOK-6, 8`), `71 Backlog`  
**Note:** No live Plane dependencies were modified during CP-1.4 planning.

---

## 1. Root Task Verification (`blocked_by = []`)

Live inspection of the 176-edge graph confirms **exactly 5 root tasks** with zero incoming `blocked_by` edges:

| Root Issue | Task ID & Title | Owner | Live Status | Direct Downstream (`blocks`) | Role in First Vertical Slice |
|---|---|---|---|---|---|
| **`OLGAXBOOK-1`** | `[T-SF01-1]` OlgaxBookDbContext Base Conventions | Mohamed H *(Unassigned)* | **Done** | `OLGAXBOOK-2` (**Done**) | Completed in `CP-0`; unlocked `001_PlatformBaseline`. |
| **`OLGAXBOOK-3`** | `[T-SF02-1]` Auth Middleware & `ICurrentUser` | Mohamed H *(Unassigned)* | **Backlog** | `4`, `12`, `17` | **Wave 0 Critical Root.** Unlocks `SF-03`, Integration harness, and Login API. |
| **`OLGAXBOOK-5`** | `[T-SF04-1]` Global ProblemDetails & Validation Error Pipeline | Mohamed H *(Unassigned)* | **Done** | `6`, `8`, `12`, `15` | Completed in `CP-0`; immediately allows finishing `6` & `8` and starting `15`. |
| **`OLGAXBOOK-7`** | `[T-SF06-1]` In-Process Event Dispatcher & Contracts | Lakshika | **Backlog** | `34`, `42`, `44`, `55`, `65`, `69`, `24`, `25`, `63`, `df5bf1ec` (`41`) | **Wave 0 Critical Root.** Unlocks `55` (Mailpit), `65` (M5 Settings), and `34` (Booking command). |
| **`OLGAXBOOK-11`** | `[T-ENG-01]` Scaffold `OlgaxBook.UnitTests` Project | Pavan | **Backlog** | `12`, `14`, `31`, `60` | **Wave 0 Critical Root.** Unlocks Integration harness (`12`), sequential matcher tests (`31`), payment summary tests (`60`), and CI (`14`). |

---

## 2. Module Unblocking Matrix

What specifically unblocks each module for the First Vertical Slice?

| Module / Track | Direct Wave 0 Prerequisites | Cross-Module Prerequisites | First Tasks Unlocked |
|---|---|---|---|
| **M1 (Mohamed H)** | `OLGAXBOOK-2` *(Done)*, `5` *(Done)*, `3` (`SF-02`), `9` (`SF-08-1`), `10` (`SF-08-2`), `13` (`T-ENG-03`) | None outside Wave 0 | `15` (immediately once assigned!), `17` (needs `3`+`15`), `21` (needs `17`), `16` (needs `15`+`9`), `18` (needs `17`+`13`), `19`/`22` (need `10`) |
| **M5 Settings & Hours (Senu)** | `OLGAXBOOK-2` *(Done)*, `4` (`SF-03`), `7` (`SF-06`), `10` (`SF-08-2` for UI) | `OLGAXBOOK-21` (M1 Business Creation) | `65` (`BusinessSetting` API) → `67` (`OperatingHours`/`Holidays` API) + `66`/`68` UI |
| **M3 Catalog, Staff, Customers (Pavan)** | `OLGAXBOOK-2` *(Done)*, `4` (`SF-03`), `6` (`SF-05`), `10` (`SF-08-2` for UI) | `OLGAXBOOK-21` (for `45`, `47`; note `52` depends only on `2, 4, 6` and can start right after Wave 0!) | `52` (as soon as `4`+`6` merge), `45` & `47` (once `21`+`4`+`6` merge) → `46, 48, 49, 50, 51` |
| **M4 Mailpit & Cash Payments (Lakshika)** | `OLGAXBOOK-2` *(Done)*, `7` (`SF-06`), `4` (`SF-03`), `6` (`SF-05`), `11` (`UnitTests`), `10` (`AppShell`) | `OLGAXBOOK-34` (M2 Booking Command), `65` (M5 notification toggle), `40` (for `62` detail wiring) | `55` (Mailpit — immediate after `7`!), `59`→`60`→`61` (after `34`), `56` (Phase 1 `AppointmentCreated` after `34`+`55`+`65`), `62` (after `40`+`61`) |
| **M2 Public Booking & Detail (Aakil)** | `OLGAXBOOK-4` (`SF-03`), `6` (`SF-05`), `7` (`SF-06`), `8` (`SF-07`), `9` (`SF-08-1`), `10`, `11`, `13` | **Step 1–2 UI (`29`):** M3 `45, 47, 49`<br>**Availability (`30`):** M3 `50, 51` + M5 `65, 67`<br>**Booking (`34`):** M3 `52` | `29`, `30`→`31`→`32`→`33`, `34`→`35`→`36`, `38`→`39`/`40` |
| **M5 Overview Dashboard (Senu)** | `OLGAXBOOK-4` (`SF-03`), `10` (`SF-08-2`) | M2 `38`, M3 `45, 47, 52`, M4 `60` | `71` (`Dashboard Overview API`) → `72` (`DashboardPage UI`) |

---

## 3. End-to-End Dependency Visualization (Waves 0–5)

```mermaid
flowchart TD
    %% Completed CP-0
    N1["OLGAXBOOK-1 Done: DbContext Base"] --> N2["OLGAXBOOK-2 Done: 001_PlatformBaseline"]
    N5["OLGAXBOOK-5 Done: ProblemDetails"] --> N6["OLGAXBOOK-6 InProgress: SF-05 Helpers"]
    N5 --> N8["OLGAXBOOK-8 InProgress: SF-07 OpenAPI/RateLimit"]
    N5 --> N15["OLGAXBOOK-15: M1 Register API"]

    %% Wave 0 Roots & Test Infra
    N3["OLGAXBOOK-3 Root: SF-02 Auth & ICurrentUser"] --> N4["OLGAXBOOK-4: SF-03 Membership Guard"]
    N3 --> N17["OLGAXBOOK-17: M1 Login & /me API"]
    N11["OLGAXBOOK-11 Root: UnitTests Project"] --> N12["OLGAXBOOK-12: IntegrationTests Harness"]
    N3 --> N12
    N12 --> N13["OLGAXBOOK-13: Postgres Test Fixture"]
    N2 --> N13
    N7["OLGAXBOOK-7 Root: SF-06 Event Dispatcher"] --> N55["OLGAXBOOK-55: M4 Mailpit & Templates"]
    N8 --> N9["OLGAXBOOK-9: FE Router & apiClient"]
    N9 --> N10["OLGAXBOOK-10: FE Auth/Workspace Shell"]

    %% Wave 1 (M1 Onboarding)
    N15 --> N17 --> N21["OLGAXBOOK-21: Business Creation API"]
    N17 --> N18["OLGAXBOOK-18: Logout/Refresh & Auth Tests"]
    N13 --> N18 --> N19["OLGAXBOOK-19: Login UI"]
    N10 --> N19
    N21 --> N22["OLGAXBOOK-22: Business Onboarding UI"] --> N23["OLGAXBOOK-23: Workspace Selector"]

    %% Wave 2 (M5 & M3 Parallel)
    N21 --> N65["OLGAXBOOK-65: M5 Settings API"]
    N7 --> N65
    N4 --> N65
    N65 --> N67["OLGAXBOOK-67: M5 Operating Hours & Holidays API"]
    N65 --> N66["OLGAXBOOK-66: Settings UI"]
    N67 --> N68["OLGAXBOOK-68: Hours/Holidays UI"]

    N21 --> N45["OLGAXBOOK-45: M3 Services API"]
    N21 --> N47["OLGAXBOOK-47: M3 Staff API"]
    N4 --> N52["OLGAXBOOK-52: M3 Customers & Dedup Contract"]
    N6 --> N52
    N45 --> N49["OLGAXBOOK-49: M3 StaffServices"]
    N47 --> N48["OLGAXBOOK-48: Staff UI"] --> N49
    N48 --> N50["OLGAXBOOK-50: M3 Staff Schedules"] --> N51["OLGAXBOOK-51: M3 Exceptions"]

    %% Wave 3 (M2 Booking)
    N67 --> N30["OLGAXBOOK-30: M2 Timezone Interval Resolver"]
    N51 --> N30
    N30 --> N31["OLGAXBOOK-31: M2 Sequential Matcher + Tests"]
    N11 --> N31
    N31 --> N32["OLGAXBOOK-32: M2 Availability Endpoints"]
    N45 --> N29["OLGAXBOOK-29: Public Booking Steps 1-2 UI"]
    N49 --> N29
    N29 --> N33["OLGAXBOOK-33: Slot Picker UI"]
    N32 --> N33
    N31 --> N34["OLGAXBOOK-34: M2 Booking Command & Snapshots"]
    N52 --> N34
    N34 --> N35["OLGAXBOOK-35: D5 Concurrency Lock & Tests"]
    N13 --> N35
    N35 --> N36["OLGAXBOOK-36: Public Booking API & Guest Checkout UI"]
    N33 --> N36

    %% Wave 4 (M4 & M2 Read)
    N34 --> N56["OLGAXBOOK-56 Phase 1: AppointmentCreated Email Handler"]
    N55 --> N56
    N65 --> N56
    N34 --> N59["OLGAXBOOK-59: M4 Manual Payment API"] --> N60["OLGAXBOOK-60: IPaymentSummaryService"]
    N34 --> N38["OLGAXBOOK-38: M2 Appointments List API"] --> N40["OLGAXBOOK-40: Appointment Detail + PaymentSummary"]
    N60 --> N40
    N60 --> N61["OLGAXBOOK-61: Payments UI"] --> N62["OLGAXBOOK-62: Deposit/Balance Wiring"]
    N40 --> N62

    %% Wave 5 (M5 Dashboard)
    N38 --> N71["OLGAXBOOK-71: M5 Dashboard Overview API"]
    N60 --> N71
    N52 --> N71
    N71 --> N72["OLGAXBOOK-72: M5 Dashboard Overview UI"]
```

---

## 4. Complete Transitive Closure of First Vertical Slice (`54` Issues in Live Closure)

Querying `blocked_by` transitively over all target issues yields **54 issues** (`3` Done + `2` In Progress + `47` Slice Backlog + `2` over-coupled non-slice items `OLGAXBOOK-42, 44` flagged in Section 6), plus two optional adjacent items (`14` CI Pipeline, `63` Refund API):

| Plane ID | Wave | Status | Owner | Live `blocked_by` (Sequence IDs) | Relevant Slice Downstream (`blocks`) |
|---|---|---|---|---|---|
| `OLGAXBOOK-1` | CP-0 | **Done** | Mohamed H *(Unassigned)* | `—` (Root) | `2` |
| `OLGAXBOOK-2` | CP-0 | **Done** | Mohamed H *(Unassigned)* | `1` | `4, 13, 15, 21, 30, 45, 47, 52, 55, 59, 65` |
| `OLGAXBOOK-3` | Wave 0 | Backlog | Mohamed H *(Unassigned)* | `—` (Root) | `4, 12, 17` |
| `OLGAXBOOK-4` | Wave 0 | Backlog | Mohamed H *(Unassigned)* | `2, 3` | `32, 38, 45, 47, 50, 52, 59, 65, 71` |
| `OLGAXBOOK-5` | CP-0 | **Done** | Mohamed H *(Unassigned)* | `—` (Root) | `6, 8, 12, 15` |
| `OLGAXBOOK-6` | Wave 0 | **In Progress** | Pavan | `5` | `38, 45, 47, 52, 59` |
| `OLGAXBOOK-7` | Wave 0 | Backlog | Lakshika | `—` (Root) | `34, 42, 44, 55, 65` |
| `OLGAXBOOK-8` | Wave 0 | **In Progress** | Aakil | `5` | `9, 32, 36` |
| `OLGAXBOOK-9` | Wave 0 | Backlog | Aakil | `8` | `10, 16, 29` |
| `OLGAXBOOK-10` | Wave 0 | Backlog | Mohamed H *(Unassigned)* | `9` | `19, 22, 39, 46, 48, 61, 66, 72` |
| `OLGAXBOOK-11` | Wave 0 | Backlog | Pavan | `—` (Root) | `12, 31, 60` *(+ `14`)* |
| `OLGAXBOOK-12` | Wave 0 | Backlog | Mohamed H *(Unassigned)* | `3, 5, 11` | `13` |
| `OLGAXBOOK-13` | Wave 0 | Backlog | Aakil | `2, 12` | `18, 35` *(+ `14`)* |
| `OLGAXBOOK-15` | Wave 1 | Backlog | Mohamed H *(Unassigned)* | `2, 5` *(Already unblocked!)* | `16, 17` |
| `OLGAXBOOK-16` | Wave 1 | Backlog | Mohamed H *(Unassigned)* | `15, 9` | `—` (UI leaf) |
| `OLGAXBOOK-17` | Wave 1 | Backlog | Mohamed H *(Unassigned)* | `15, 3` | `18, 21` |
| `OLGAXBOOK-18` | Wave 1 | Backlog | Mohamed H *(Unassigned)* | `17, 13` | `19` |
| `OLGAXBOOK-19` | Wave 1 | Backlog | Mohamed H *(Unassigned)* | `18, 10` | `—` (UI leaf) |
| `OLGAXBOOK-21` | Wave 1 | Backlog | Mohamed H *(Unassigned)* | `2, 17` | `22, 45, 47, 65` |
| `OLGAXBOOK-22` | Wave 1 | Backlog | Mohamed H *(Unassigned)* | `21, 10` | `23` |
| `OLGAXBOOK-23` | Wave 1 | Backlog | Mohamed H *(Unassigned)* | `22` | `—` (Recommended Step 1 shell integration) |
| `OLGAXBOOK-29` | Wave 3 | Backlog | Aakil | `9, 45, 47, 49` | `33` |
| `OLGAXBOOK-30` | Wave 3 | Backlog | Aakil | `2, 50, 51, 65, 67` | `31` |
| `OLGAXBOOK-31` | Wave 3 | Backlog | Aakil | `30, 11` | `32, 34` |
| `OLGAXBOOK-32` | Wave 3 | Backlog | Aakil | `31, 4, 8` | `33` *(+ `42`)* |
| `OLGAXBOOK-33` | Wave 3 | Backlog | Aakil | `29, 32` | `36` |
| `OLGAXBOOK-34` | Wave 3 | Backlog | Aakil | `31, 52, 7` | `35, 38, 56, 59` |
| `OLGAXBOOK-35` | Wave 3 | Backlog | Aakil | `34, 13` | `36` *(+ `42`)* |
| `OLGAXBOOK-36` | Wave 3 | Backlog | Aakil | `35, 33, 8` | `—` (Slice Step 3 Demo Endpoint + UI) |
| `OLGAXBOOK-38` | Wave 4 | Backlog | Aakil | `34, 4, 6` | `39, 40, 71` |
| `OLGAXBOOK-39` | Wave 4 | Backlog | Aakil | `38, 10` | `—` |
| `OLGAXBOOK-40` | Wave 4 | Backlog | Aakil | `38, 60` | `62` *(+ `42, 44`)* |
| `OLGAXBOOK-45` | Wave 2 | Backlog | Pavan | `2, 4, 6, 21` | `29, 46, 49, 71` |
| `OLGAXBOOK-46` | Wave 2 | Backlog | Pavan | `45, 10` | `—` |
| `OLGAXBOOK-47` | Wave 2 | Backlog | Pavan | `2, 4, 6, 21` | `29, 48, 71` |
| `OLGAXBOOK-48` | Wave 2 | Backlog | Pavan | `47, 10` | `49, 50` |
| `OLGAXBOOK-49` | Wave 2 | Backlog | Pavan | `45, 48` | `29` |
| `OLGAXBOOK-50` | Wave 2 | Backlog | Pavan | `48, 4` | `30, 51` |
| `OLGAXBOOK-51` | Wave 2 | Backlog | Pavan | `50` | `30` |
| `OLGAXBOOK-52` | Wave 2 | Backlog | Pavan | `2, 4, 6` | `34, 71` |
| `OLGAXBOOK-55` | Wave 1–2 | Backlog | Lakshika | `2, 7` | `56` |
| `OLGAXBOOK-56` | Wave 4 | Backlog | Lakshika | `55, 34, 42*, 44*, 65` | `—` (*See §6 regarding `42`/`44`*) |
| `OLGAXBOOK-59` | Wave 4 | Backlog | Lakshika | `2, 34, 4, 6` | `60` |
| `OLGAXBOOK-60` | Wave 4 | Backlog | Lakshika | `59, 11` | `40, 61, 71` |
| `OLGAXBOOK-61` | Wave 4 | Backlog | Lakshika | `60, 10` | `62` |
| `OLGAXBOOK-62` | Wave 4 | Backlog | Lakshika | `61, 40` | `—` (Step 4 Deposit E2E) |
| `OLGAXBOOK-65` | Wave 2 | Backlog | Senu | `2, 4, 7, 21` | `30, 56, 66, 67` |
| `OLGAXBOOK-66` | Wave 2 | Backlog | Senu | `65, 10` | `68` |
| `OLGAXBOOK-67` | Wave 2 | Backlog | Senu | `65` | `30, 68` |
| `OLGAXBOOK-68` | Wave 2 | Backlog | Senu | `67, 66` | `—` |
| `OLGAXBOOK-71` | Wave 5 | Backlog | Senu | `38, 45, 47, 52, 60, 4` | `72` |
| `OLGAXBOOK-72` | Wave 5 | Backlog | Senu | `71, 10` | `—` (Step 5 E2E Complete) |
| *Pulled in:* `42`, `44` | Over-coupled | Backlog | Aakil | `42`: `[32,35,40,7]`; `44`: `[40,7]` | Only pulled into closure via `56` |
| *Optional:* `14`, `63` | Infra / Refund | Backlog | Senu / Lakshika | `14`: `[11,12,13]`; `63`: `[60,4,7,13]` | `14` = CI checks on PRs; `63` = Refund API |

---

## 5. Critical Path vs. Safe Parallelism

### Primary Sequential Critical Path
The longest unbreakable sequential path determining end-to-end completion speed is:
1. **`OLGAXBOOK-3` (`SF-02` Auth Middleware)** → `17` (`Login API`) → `21` (`Business Creation API`)
2. From `21`:
   - Path A (M3 Staff/Schedules): `47` → `48` → `50` (`StaffSchedule`) → `51` (`Exceptions`)
   - Path B (M5 Hours): `65` (`Settings`) → `67` (`OperatingHours`/`Holidays`)
3. Path A + B converge at **`30` (`Availability Interval Resolver`)** → `31` → `34` (`Booking Command`) → `35` (`Concurrency Guard`) → **`36` (`Public Booking API & UI`)**
4. Converges into **`38` / `59` → `60` (`PaymentSummary`)** → **`71` (`Dashboard Overview API`)** → **`72` (`Dashboard UI`)**.

### Parallel Test Infrastructure Path
`OLGAXBOOK-11` (`UnitTests`) → `12` (`IntegrationTests`, also needs `3`) → `13` (`PostgresTestFixture`) → `18` (`Auth Integration Tests`) → `19` (`Login UI`). Starting `11` on Day 1 alongside `3` prevents `13` from stalling `18` and `35`!

### High-Value Safe Parallel Work (Run Immediately in Waves 0–1)
- **Pavan:** Finish `6` (`SF-05` sorting/validation) + create `11` (`UnitTests`), then immediately build `52` (`BusinessCustomer` + `IBusinessCustomerService`) as soon as `4` & `6` merge (doesn't even need `21`).
- **Lakshika:** Build `7` (`SF-06` Event Dispatcher), then immediately start `55` (Mailpit adapter, `compose.yaml`, confirmation template).
- **Aakil:** Finish `8` (`/auth/*` & `/public/*` rate limits + OpenAPI schemas) → `9` (FE Router, `apiClient`, `format.ts`, enum mappers), then help Mohamed/Pavan unblock `12`/`13` and prototype pure `30`/`31` interval math.
- **Mohamed:** Complete `3` (`SF-02`) → `4` (`SF-03`), while implementing `15` (`Register` — **already unblocked today by `2` & `5`!**).
- **Senu:** Prepare `14` (CI workflow template) once `11`–`13` appear, and finalize M5 `IBusinessSettingsReader` / `IBusinessOperatingHoursReader` C# interfaces with Aakil & Lakshika so `65` & `67` drop straight in once `21` merges.

---

## 6. Outdated or Inconsistent Dependency Findings (No Plane Edits Made)

Inspection of the live `176`-edge Plane graph vs. `develop` (`14cf581`) and `docs/architecture/` found **five dependency/metadata discrepancies** to address cleanly (without blocking Slice 1):

1. **`OLGAXBOOK-56` (`[T-M4F01-2]` Event Handlers) bundles `42` (Reschedule) and `44` (Cancel) with `34` (Create):**  
   Because Plane links all 3 email events into one issue, `56` appears blocked by `42` and `44`. **Planning ruling:** Implement the `AppointmentCreated` confirmation email subscriber as **Slice 1 / Phase 1** of `OLGAXBOOK-56` immediately after `34`, `55`, and `65` — do not drag Reschedule (`42`) and Cancel (`44`) into Slice 1.
2. **`OLGAXBOOK-49` (`StaffService`) and `OLGAXBOOK-50` (`StaffSchedule`) are blocked by `OLGAXBOOK-48` (`Staff Directory UI`):**  
   Frontend UI delays (`10` AppShell → `48`) artificially block backend endpoints and M2 (`30`). **Planning ruling:** Split implementation internally so Pavan delivers the **backend APIs** for `49`, `50`, `51` immediately after `47` (`Staff API`), unblocking `Aakil` (`29`, `30`), while finishing the Settings/Staff UI tabs once `48` is ready.
3. **11 Slice Issues Retain Obsolete Schema-Gate / `Migration M-2` / `Migration M-3` Labels:**  
   `OLGAXBOOK-34, 45, 47, 49, 50, 51, 52, 55, 59, 65, 67` still reference `Migration M-2`/`M-3` or `Blocked by Schema Gate`. Per `physical-database-schema.md` §17 and merged `OLGAXBOOK-2` (`Done`), **all 26 tables already exist in `001_PlatformBaseline`**. Treat schema creation on those tasks as verified/satisfied.
4. **Missing Plane Issues / Spec Minor Drift:**
   - Proposed `GET /api/v1/public/businesses/by-slug/{slug}` (`D10`, `api-conventions-and-dto-standards.md` §4.3) has no dedicated issue; resolve whether `OLGAXBOOK-21` or `29` owns it (or pass `{businessId}` in Slice 1).
   - `compose.yaml` does not yet include Mailpit (`axllent/mailpit`) referenced in `OLGAXBOOK-55`.
   - `OLGAXBOOK-60` description mentions 6 kebab-case payment statuses (`unpaid / pending / partially-paid / paid / failed / refunded`) — follow authoritative **`D4`/`Q16`** (all **7 `camelCase`** JSON statuses including `partiallyRefunded`, mapped to kebab-case in FE `src/lib/`).
5. **Unassigned M1 Owner:** `OLGAXBOOK-1`–`5`, `10`, `12`, `15`–`19`, `21`–`23` remain unassigned until `HABEEBULLA MOHAMED` is added to project `OLGAXBOOK`.
