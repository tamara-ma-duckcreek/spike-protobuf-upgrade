# Protobuf-net Level200 → Level240 Migration Spike Report

**Date:** March 27, 2026
**Status:** Complete
**Spike Code:** `Program.cs`, `Models.cs`

---

## Objective

Validate whether it's safe to migrate existing protobuf-net Level200 serialized records to Level240 format, and determine the compatibility implications across the data-migration-tool codebase.

---

## Background & Context

### Current Serialization (CV & OM)

- **Serializer:** `ProtoBuf.Serializer` (default serializer via `RuntimeTypeModel.Default`)
- **Current Level:** Level200 (implicit default)
- **Impact:** DateTime/TimeSpan fields encoded as ticks; cannot be read by Level240 deserializers

### Breaking Changes: Level200 → Level240

| Type | Level200 | Level240 | Impact |
|------|----------|----------|--------|
| `DateTime`, `TimeSpan` | Ticks (8 bytes) | WellKnown proto (seconds + nanos) | Format change; one-way incompatibility |
| `Guid`, `decimal`, primitives | Unchanged | Unchanged | Safe to migrate |
| `DateTimeOffset` | Not supported | Level240-only | No legacy records exist |

**Key Point:** Once migrated, Level240 records cannot be read by Level200 deserializers.

### Event Types in Codebase

**Three categories tested:**

1. **Without `[CompatibilityLevel]` attribute (majority)** — Persisted at Level200; need re-encoding
2. **With type-level `[CompatibilityLevel(Level240)]`** — Already Level240-encoded; attribute overrides model default
3. **With property-level `[CompatibilityLevel(Level240)]`** — DateTime/TimeSpan at Level240; other fields flexible

---

## Test Scenarios Executed

### Scenario 01: No Attribute (Baseline Migration)

| Step | Action | Result |
|------|--------|--------|
| 1-4 | Persist, read with Model240/Model200/default | ✓ Model200 correct; ✗ Model240 corrupts DateTime/TimeSpan |
| 5 | Migrate (Model200 read → Model240 write → Model240 read) | ✓ All fields preserved |
| 6 | Read migrated bytes with Model200 | ✗ DateTime/TimeSpan corrupt (one-way incompatibility) |

**Result:** ✓ PASS — Migration path works; data integrity preserved; one-way lock confirmed.

---

### Scenario 02: Type-Level Attribute

| Step | Action | Result |
|------|--------|--------|
| 1-3 | Persist, read with default/Model200/Model240 | ✓ All correct (attribute overrides Model200 default) |
| 4-5 | Migrate and read | ✓ All fields preserved; attribute remains enforced |

**Key Finding:** Type-level attribute is permanent; bytes already Level240-format.

**Result:** ✓ PASS — Attributes work as expected; safe to read with unified Model200 path.

---

### Scenario 03: Property-Level Attribute

| Step | Action | Result |
|------|--------|--------|
| 1-3 | Persist, read with default/Model200 | ✓ All correct (property attributes override model default) |
| 4-5 | Migrate and read | ✓ All fields preserved; property attributes enforced |

**Key Finding:** Property-level attributes on DateTime/TimeSpan work independently; other fields flexible.

**Result:** ✓ PASS — Selective attribution works; safe to read with unified Model200 path.

---

## Key Findings

### 1. Type Compatibility

**Stable:** int, long, double, bool, string, byte[], Guid, decimal — encoding unchanged across levels.

**Breaking:** DateTime, TimeSpan — encode differently (ticks vs. WellKnown); one-way incompatibility after migration.

### 2. Unified Deserialization & Re-serialization Path

**All types (with or without attributes) can use the same flow:**

```csharp
// Read with Model200 (safe for all; attributes override model default)
var record = Model200.Deserialize<T>(bytes);

// Re-serialize with Model240 (safe for all; attributes preserved)
byte[] level240Bytes = Model240.Serialize(record);

// Write to v2 container
await WriteToV2Container(level240Bytes);
```

**Why it works:**
- Types without attributes: Model200 reads Level200 bytes; Model240 re-encodes to Level240
- Types with attributes (type-level or property-level): Attribute overrides Model200 at deserialization; attribute preserved during Model240 re-serialization

### 3. Attribute Behavior

- **Type-level attribute:** Overrides model's `DefaultCompatibilityLevel` for entire type; does not cascade to nested types
- **Property-level attribute:** Overrides model default for specific fields only
- **Both are permanent:** Once set, they enforce the specified level regardless of deserializer model configuration

---

## Implications for Data-Migration-Tool

### Unified Runtime Pattern

No special-case logic needed. Single deserialization/re-serialization path works for all event types:

1. Deserialize with Model200 — safe for types with or without `[CompatibilityLevel]` attributes
2. Re-serialize with Model240 — safe for all types; attributes are preserved
3. Write events to v2 container

### Recommendations

1. **Audit Event Types:** Identify which types already have `[CompatibilityLevel(Level240)]` attributes. These are already at target level.

2. **Configure Dual Models:** Register both Model200 and Model240 in DI. Use `IEventStoreMigrationModeProvider.CurrentMode` to select:
   - `MigratingHistoricalEvents`: Read with Model200 (handle legacy Level200 bytes)
   - `SyncingLatestEvents`: Read and write with Model240

3. **Validate DateTime Assumptions:** Spike assumes all DateTime values are UTC. Verify against actual data before migration.

4. **Plan Rollback:** Level240 records cannot be read by Level200. Checkpoint pipeline design (via `AggregateMessageLog` and `DataMigration.RequeueTool`) handles reversal.

5. **Verify Stable Types:** Confirm Guid and decimal are stable in your protobuf-net version.

---

## Technical Notes

- **WellKnown Types in Level240:** DateTime = Timestamp (seconds + nanos + timezone); TimeSpan = Duration (seconds + nanos)
- **DateTimeKind:** Level200 loses it (returns Unspecified); Level240 restores as Utc
- **Nested Types:** Attributes don't cascade; each nested type uses its own or model's default

---

## Spike Code Location

```bash
dotnet run --project spike-protobuf-upgrade
# Expected: 3 passed, 0 failed
```

- **Program.cs** — Three scenarios with validation logic
- **Models.cs** — MigrationEvent variants (no attr, type-level attr, property-level attr)
- **ProtobufMigrationSpike.csproj** — Standalone test harness
