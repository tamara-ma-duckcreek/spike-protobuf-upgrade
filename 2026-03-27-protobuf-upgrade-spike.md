# Protobuf Upgrade Spike Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a console app in `spike-protobuf-upgrade/` that validates the Level200 → Level240 migration path for the data-migration-tool codebase, demonstrating that attribute handling and the dual-`RuntimeTypeModel` approach work correctly across three key event type categories.

**Architecture:** Single console app. Two shared `RuntimeTypeModel` instances (`Model200` / `Model240`) as static fields in `Program.cs`. Test types in `Models.cs`. One static method per scenario. Entry point runs all 3 scenarios and prints a pass/fail summary.

**Tech Stack:** .NET 9, protobuf-net 3.2.30

---

## File Map

| File | Responsibility |
|------|---------------|
| `spike-protobuf-upgrade/ProtobufMigrationSpike.csproj` | Project definition, NuGet reference |
| `spike-protobuf-upgrade/Models.cs` | All `[ProtoContract]` types used across the 3 scenarios |
| `spike-protobuf-upgrade/Program.cs` | Entry point, shared model setup, helpers, all 3 scenario methods |

---

### Task 1: Project scaffolding

**Files:**
- Create: `spike-protobuf-upgrade/ProtobufMigrationSpike.csproj`

- [x] **Step 1: Create the project file**

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net9.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <RootNamespace>ProtobufMigrationSpike</RootNamespace>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="protobuf-net" Version="3.2.30" />
  </ItemGroup>
</Project>
```

- [x] **Step 2: Restore packages**

```bash
cd spike-protobuf-upgrade && dotnet restore
```

Expected: `Restore complete.`

---

### Task 2: Define test models

**Files:**
- Create: `spike-protobuf-upgrade/Models.cs`

- [x] **Step 1: Create Models.cs**

Three event types representing the real-world categories in CV/OM:

```csharp
using ProtoBuf;
using ProtoBuf.Meta;

namespace ProtobufMigrationSpike;

// Shared nested type used in all scenarios
[ProtoContract]
public class MigrationEventAddress
{
    [ProtoMember(1)] public string Street { get; set; } = "";
    [ProtoMember(2)] public string City { get; set; } = "";
    [ProtoMember(3)] public DateTime? VerifiedAt { get; set; }
}

// Scenario 1 — no CompatibilityLevel attribute; model DefaultCompatibilityLevel applies
[ProtoContract]
public class MigrationEvent
{
    [ProtoMember(1)]  public int Id { get; set; }
    [ProtoMember(2)]  public string Name { get; set; } = "";
    [ProtoMember(3)]  public bool IsActive { get; set; }
    [ProtoMember(4)]  public long Counter { get; set; }
    [ProtoMember(5)]  public double Amount { get; set; }
    [ProtoMember(6)]  public byte[] Payload { get; set; } = [];
    [ProtoMember(7)]  public DateTime CreatedAt { get; set; }
    [ProtoMember(8)]  public TimeSpan Duration { get; set; }
    [ProtoMember(9)]  public Guid CorrelationId { get; set; }
    [ProtoMember(10)] public decimal Price { get; set; }
    [ProtoMember(11)] public DateTime? UpdatedAt { get; set; }
    [ProtoMember(12)] public TimeSpan? Timeout { get; set; }
    [ProtoMember(13)] public MigrationEventAddress? Address { get; set; }
    [ProtoMember(14)] public List<MigrationEventAddress> Locations { get; set; } = [];
}

// Scenario 2 — [CompatibilityLevel(Level240)] at type level
[ProtoContract]
[CompatibilityLevel(CompatibilityLevel.Level240)]
public class MigrationEventTypeLevelCompat
{
    [ProtoMember(1)]  public int Id { get; set; }
    [ProtoMember(2)]  public string Name { get; set; } = "";
    [ProtoMember(3)]  public bool IsActive { get; set; }
    [ProtoMember(4)]  public long Counter { get; set; }
    [ProtoMember(5)]  public double Amount { get; set; }
    [ProtoMember(6)]  public byte[] Payload { get; set; } = [];
    [ProtoMember(7)]  public DateTime CreatedAt { get; set; }
    [ProtoMember(8)]  public TimeSpan Duration { get; set; }
    [ProtoMember(9)]  public Guid CorrelationId { get; set; }
    [ProtoMember(10)] public decimal Price { get; set; }
    [ProtoMember(11)] public DateTime? UpdatedAt { get; set; }
    [ProtoMember(12)] public TimeSpan? Timeout { get; set; }
    [ProtoMember(13)] public MigrationEventAddress? Address { get; set; }
    [ProtoMember(14)] public List<MigrationEventAddress> Locations { get; set; } = [];
}

// Scenario 3 — [CompatibilityLevel(Level240)] at property level on breaking fields only
[ProtoContract]
public class MigrationEventPropertyLevelCompat
{
    [ProtoMember(1)]  public int Id { get; set; }
    [ProtoMember(2)]  public string Name { get; set; } = "";
    [ProtoMember(3)]  public bool IsActive { get; set; }
    [ProtoMember(4)]  public long Counter { get; set; }
    [ProtoMember(5)]  public double Amount { get; set; }
    [ProtoMember(6)]  public byte[] Payload { get; set; } = [];
    [ProtoMember(7),  CompatibilityLevel(CompatibilityLevel.Level240)] public DateTime CreatedAt { get; set; }
    [ProtoMember(8),  CompatibilityLevel(CompatibilityLevel.Level240)] public TimeSpan Duration { get; set; }
    [ProtoMember(9)]  public Guid CorrelationId { get; set; }
    [ProtoMember(10)] public decimal Price { get; set; }
    [ProtoMember(11), CompatibilityLevel(CompatibilityLevel.Level240)] public DateTime? UpdatedAt { get; set; }
    [ProtoMember(12), CompatibilityLevel(CompatibilityLevel.Level240)] public TimeSpan? Timeout { get; set; }
    [ProtoMember(13)] public MigrationEventAddress? Address { get; set; }
    [ProtoMember(14)] public List<MigrationEventAddress> Locations { get; set; } = [];
}
```

- [x] **Step 2: Build models only to check for compile errors**

```bash
cd spike-protobuf-upgrade && dotnet build
```

Expected: `Build succeeded.`

---

### Task 3: Console app implementation

**Files:**
- Create: `spike-protobuf-upgrade/Program.cs`

- [x] **Step 1: Create Program.cs with the full implementation**

See actual Program.cs in spike folder. Key structure:
- Two `RuntimeTypeModel` instances: Model200 (Level200), Model240 (Level240)
- Three scenario methods (Scenario01, Scenario02, Scenario03)
- Helpers for serialization, deserialization, and field-by-field logging
- Entry point runs all 3 scenarios, prints pass/fail summary

- [x] **Step 2: Build the full project**

```bash
cd spike-protobuf-upgrade && dotnet build
```

Expected: `Build succeeded.`

---

### Task 4: Run and verify

**Files:** none (read-only verification)

- [x] **Step 1: Run the console app**

```bash
cd spike-protobuf-upgrade && dotnet run
```

Expected output:
```
=== Protobuf-net Level200 → Level240 Migration Spike ===
Prerequisites:
  - All records persisted with default serializer (no CompatibilityLevel set)
  - All DateTime values are assumed to be UTC

Scenario 01: No CompatibilityLevel on model — read at default/200, write at 240
  ...
  → PASS

Scenario 02: Type-level [CompatibilityLevel(Level240)] — read at default/200, write at 240
  ...
  → PASS

Scenario 03: Property-level [CompatibilityLevel(Level240)] — read at default/200, write at 240
  ...
  → PASS

=== Results: 3 passed, 0 failed out of 3 ===
```

- [x] **Step 2: Interpret results**

For each scenario, check:
- **PASS** = the test validated both the problem and the fix (migration path works, attribute behavior correct, data integrity preserved)
- **FAIL** = either the problem wasn't demonstrable or the fix didn't work
- **EXCEPTION** = a hard deserialization error — indicates a compatibility issue

Key things to verify:
- **Scenario 01:** Forward migration (Level200 → Level240) preserves all field values; backward reading (Level240 with Model200) corrupts DateTime/TimeSpan
- **Scenario 02:** Type-level attribute is permanent; Model200 correctly applies Level240 decoding when attribute is present; attribute does not cascade to nested types
- **Scenario 03:** Property-level attributes work independently; DateTime/TimeSpan fields locked at Level240, other fields flexible; selective attribution is safe

---

## Execution Status

- [x] Task 1: Project scaffolding — **Complete**
- [x] Task 2: Define test models — **Complete**
- [x] Task 3: Console app implementation — **Complete**
- [x] Task 4: Run and verify — **Complete, all 3 scenarios passed**

**Overall Status:** ✓ **Spike Complete**

**Deliverables:**
- `spike-protobuf-upgrade/` folder with working console app
- `spike-protobuf-upgrade/protobuf_spike_findings.md` — comprehensive findings report
