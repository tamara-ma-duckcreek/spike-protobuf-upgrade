using ProtoBuf;
using ProtoBuf.Meta;

namespace ProtobufMigrationSpike;

class Program
{
    // ─── Models ───────────────────────────────────────────────────────────────
    // Model200 is RuntimeTypeModel.Default explicitly configured with CompatibilityLevel.Level200.
    // This simulates the pre-migration production state: records were persisted with the default
    // serializer and no CompatibilityLevel set, which behaves as Level200.
    // Model240 is a separate named model configured with CompatibilityLevel.Level240 for writing
    // migrated records.
    static readonly RuntimeTypeModel Model200;
    static readonly RuntimeTypeModel Model240;
    static int _passed;
    static int _failed;

    static Program()
    {
        Model200 = RuntimeTypeModel.Default;
        Model200.DefaultCompatibilityLevel = CompatibilityLevel.Level200;

        Model240 = RuntimeTypeModel.Create("model240");
        Model240.DefaultCompatibilityLevel = CompatibilityLevel.Level240;
    }

    // ─── Entry point ──────────────────────────────────────────────────────────

    static void Main()
    {
        Console.WriteLine("=== Protobuf-net Level200 → Level240 Migration Spike ===");
        Console.WriteLine("Prerequisites:");
        Console.WriteLine("  - All records persisted with default serializer (no CompatibilityLevel set)");
        Console.WriteLine("  - All DateTime values are assumed to be UTC\n");

        Run(1, "No CompatibilityLevel on model — read at default/200, write at 240",               Scenario01);
        Run(2, "Type-level [CompatibilityLevel(Level240)] — read at default/200, write at 240",    Scenario02);
        Run(3, "Property-level [CompatibilityLevel(Level240)] — read at default/200, write at 240", Scenario03);

        // NOTE — DateTimeOffset:
        // Level200 throws InvalidOperationException for DateTimeOffset (no built-in serializer).
        // It is Level240-only. No legacy Level200 records can exist; no migration concern.

        Console.WriteLine($"\n=== Results: {_passed} passed, {_failed} failed out of 3 ===");
        Environment.Exit(_failed > 0 ? 1 : 0);
    }

    // ─── Runner ───────────────────────────────────────────────────────────────

    static void Run(int n, string name, Func<bool> scenario)
    {
        Console.WriteLine($"\nScenario {n:D2}: {name}");
        try
        {
            bool result = scenario();
            Console.ForegroundColor = result ? ConsoleColor.Green : ConsoleColor.Red;
            Console.WriteLine(result ? "  → PASS" : "  → FAIL");
            Console.ResetColor();
            if (result) _passed++; else _failed++;
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"  → EXCEPTION ({ex.GetType().Name}): {ex.Message}");
            Console.ResetColor();
            _failed++;
        }
    }

    // ─── Serialization helpers ────────────────────────────────────────────────

    static byte[] Serialize<T>(RuntimeTypeModel model, T obj)
    {
        using var ms = new MemoryStream();
        model.Serialize(ms, obj);
        return ms.ToArray();
    }

    static T Deserialize<T>(RuntimeTypeModel model, byte[] bytes)
    {
        using var ms = new MemoryStream(bytes);
        return model.Deserialize<T>(ms);
    }

    // Default Serializer routes through RuntimeTypeModel.Default.
    static byte[] SerializeDefault<T>(T obj)
    {
        using var ms = new MemoryStream();
        Serializer.Serialize(ms, obj);
        return ms.ToArray();
    }

    static T DeserializeDefault<T>(byte[] bytes)
    {
        using var ms = new MemoryStream(bytes);
        return Serializer.Deserialize<T>(ms);
    }

    // ─── Logging helpers ──────────────────────────────────────────────────────

    static bool LogField(string name, object? expected, object? actual)
    {
        bool match = expected is byte[] eb && actual is byte[] ab
            ? eb.SequenceEqual(ab)
            : Equals(expected, actual);
        string status = match ? "OK  " : "FAIL";
        Console.WriteLine($"      [{status}] {name,-28} expected: {Format(expected),-38} actual: {Format(actual)}");
        return match;
    }

    static string Format(object? value) => value switch
    {
        null        => "null",
        byte[] b    => $"[{b.Length} bytes: {string.Join(" ", b.Take(4).Select(x => x.ToString("X2")))}...]",
        DateTime dt => $"{dt:yyyy-MM-dd HH:mm:ss} ({dt.Kind})",
        TimeSpan ts => ts.ToString(),
        Guid g      => g.ToString()[..8] + "...",
        _           => value.ToString() ?? ""
    };

    // Logs all fields of two MigrationEvent instances side-by-side and returns true if all match.
    static bool LogMigrationEvent(MigrationEvent expected, MigrationEvent actual)
    {
        bool ok = true;
        ok &= LogField("Id",                  expected.Id,                    actual.Id);
        ok &= LogField("Name",                expected.Name,                  actual.Name);
        ok &= LogField("IsActive",            expected.IsActive,              actual.IsActive);
        ok &= LogField("Counter",             expected.Counter,               actual.Counter);
        ok &= LogField("Amount",              expected.Amount,                actual.Amount);
        ok &= LogField("Payload",             expected.Payload,               actual.Payload);
        ok &= LogField("CreatedAt",           expected.CreatedAt,             actual.CreatedAt);
        ok &= LogField("Duration",            expected.Duration,              actual.Duration);
        ok &= LogField("CorrelationId",       expected.CorrelationId,         actual.CorrelationId);
        ok &= LogField("Price",               expected.Price,                 actual.Price);
        ok &= LogField("UpdatedAt",           expected.UpdatedAt,             actual.UpdatedAt);
        ok &= LogField("Timeout",             expected.Timeout,               actual.Timeout);
        ok &= LogField("Address.Street",      expected.Address?.Street,       actual.Address?.Street);
        ok &= LogField("Address.City",        expected.Address?.City,         actual.Address?.City);
        ok &= LogField("Address.VerifiedAt",  expected.Address?.VerifiedAt,   actual.Address?.VerifiedAt);
        for (int i = 0; i < Math.Max(expected.Locations.Count, actual.Locations.Count); i++)
        {
            var exp = i < expected.Locations.Count ? expected.Locations[i] : null;
            var act = i < actual.Locations.Count   ? actual.Locations[i]   : null;
            ok &= LogField($"Locations[{i}].Street",     exp?.Street,     act?.Street);
            ok &= LogField($"Locations[{i}].City",       exp?.City,       act?.City);
            ok &= LogField($"Locations[{i}].VerifiedAt", exp?.VerifiedAt, act?.VerifiedAt);
        }
        return ok;
    }

    // ─── Test data ────────────────────────────────────────────────────────────

    // Assumption: all DateTime values are persisted as UTC.
    // Level200 loses DateTimeKind on the wire (returns Unspecified) but preserves ticks.
    // Level240 WellKnown Timestamp always returns DateTimeKind.Utc, restoring Kind after migration.
    static MigrationEvent CreateTestEvent(int id) => new()
    {
        Id            = id,
        Name          = $"event-{id}",
        IsActive      = true,
        Counter       = 1000L * id,
        Amount        = 99.99 * id,
        Payload       = [0x01, 0x02, 0x03, 0x04],
        CreatedAt     = new DateTime(2024, 6, 15, 10, 30, 0, DateTimeKind.Utc),
        Duration      = TimeSpan.FromHours(2),
        CorrelationId = Guid.Parse("550e8400-e29b-41d4-a716-446655440000"),
        Price         = 123.45m,
        UpdatedAt     = new DateTime(2024, 9, 1, 8, 0, 0, DateTimeKind.Utc),
        Timeout       = TimeSpan.FromMinutes(30),
        Address       = new MigrationEventAddress
        {
            Street     = "123 Main St",
            City       = "London",
            VerifiedAt = new DateTime(2024, 1, 15, 12, 0, 0, DateTimeKind.Utc)
        },
        Locations     =
        [
            new() { Street = "456 High St",   City = "Manchester", VerifiedAt = new DateTime(2024, 2, 10, 9, 0, 0, DateTimeKind.Utc) },
            new() { Street = "789 Church Rd", City = "Birmingham", VerifiedAt = new DateTime(2024, 3, 20, 14, 0, 0, DateTimeKind.Utc) }
        ]
    };

    static MigrationEventTypeLevelCompat CreateTestEventTypeLevelCompat(int id) => new()
    {
        Id            = id,
        Name          = $"event-{id}",
        IsActive      = true,
        Counter       = 1000L * id,
        Amount        = 99.99 * id,
        Payload       = [0x01, 0x02, 0x03, 0x04],
        CreatedAt     = new DateTime(2024, 6, 15, 10, 30, 0, DateTimeKind.Utc),
        Duration      = TimeSpan.FromHours(2),
        CorrelationId = Guid.Parse("550e8400-e29b-41d4-a716-446655440000"),
        Price         = 123.45m,
        UpdatedAt     = new DateTime(2024, 9, 1, 8, 0, 0, DateTimeKind.Utc),
        Timeout       = TimeSpan.FromMinutes(30),
        Address       = new MigrationEventAddress
        {
            Street     = "123 Main St",
            City       = "London",
            VerifiedAt = new DateTime(2024, 1, 15, 12, 0, 0, DateTimeKind.Utc)
        },
        Locations     =
        [
            new() { Street = "456 High St",   City = "Manchester", VerifiedAt = new DateTime(2024, 2, 10, 9, 0, 0, DateTimeKind.Utc) },
            new() { Street = "789 Church Rd", City = "Birmingham", VerifiedAt = new DateTime(2024, 3, 20, 14, 0, 0, DateTimeKind.Utc) }
        ]
    };

    static MigrationEventPropertyLevelCompat CreateTestEventPropertyLevelCompat(int id) => new()
    {
        Id            = id,
        Name          = $"event-{id}",
        IsActive      = true,
        Counter       = 1000L * id,
        Amount        = 99.99 * id,
        Payload       = [0x01, 0x02, 0x03, 0x04],
        CreatedAt     = new DateTime(2024, 6, 15, 10, 30, 0, DateTimeKind.Utc),
        Duration      = TimeSpan.FromHours(2),
        CorrelationId = Guid.Parse("550e8400-e29b-41d4-a716-446655440000"),
        Price         = 123.45m,
        UpdatedAt     = new DateTime(2024, 9, 1, 8, 0, 0, DateTimeKind.Utc),
        Timeout       = TimeSpan.FromMinutes(30),
        Address       = new MigrationEventAddress
        {
            Street     = "123 Main St",
            City       = "London",
            VerifiedAt = new DateTime(2024, 1, 15, 12, 0, 0, DateTimeKind.Utc)
        },
        Locations     =
        [
            new() { Street = "456 High St",   City = "Manchester", VerifiedAt = new DateTime(2024, 2, 10, 9, 0, 0, DateTimeKind.Utc) },
            new() { Street = "789 Church Rd", City = "Birmingham", VerifiedAt = new DateTime(2024, 3, 20, 14, 0, 0, DateTimeKind.Utc) }
        ]
    };

    // ─── Scenarios ────────────────────────────────────────────────────────────

    // Scenario 1: MigrationEvent has no CompatibilityLevel attribute — model DefaultCompatibilityLevel applies.
    //
    // Setup: Persist with default serializer.
    // Step 1: Read with Model240 — DateTime/TimeSpan fields will be deserialized incorrectly.
    // Step 2: Read with default serializer — confirm all fields match original.
    // Step 3: Read with Model200 — confirm matches original (Model200 is RuntimeTypeModel.Default configured at Level200).
    // Step 4: Fix — Model200 read → Model240 write → Model240 read — confirm all fields preserved.
    // Step 5: Read migrated bytes with Model200 — confirms Model240-written record cannot be correctly read by Model200.
    static bool Scenario01()
    {
        var original = CreateTestEvent(1);

        // Setup
        Console.WriteLine("    Setup — Persisted record without [CompatibilityLevel] with default serializer");
        byte[] persistedBytes = SerializeDefault(original);

        // Step 1: Model240 reading persisted bytes — DateTime/TimeSpan fields will be deserialized incorrectly
        Console.WriteLine($"\n    ── Step 1 — Read original record with RuntimeTypeModel.CompatibilityLevel 240 — DateTime/TimeSpan fields will be deserialized incorrectly");
        bool step1ShowsCorruption = false;
        try
        {
            var corrupted = Deserialize<MigrationEvent>(Model240, persistedBytes);
            LogMigrationEvent(original, corrupted);
            step1ShowsCorruption = corrupted.CreatedAt           != original.CreatedAt
                                || corrupted.Duration            != original.Duration
                                || corrupted.UpdatedAt           != original.UpdatedAt
                                || corrupted.Address?.VerifiedAt != original.Address?.VerifiedAt;
            Console.WriteLine($"      Corruption confirmed: {step1ShowsCorruption}");
        }
        catch (Exception ex)
        {
            step1ShowsCorruption = true;
            Console.WriteLine($"      Model240 throws reading persisted bytes: {ex.GetType().Name} — corruption confirmed");
        }

        // Step 2: default serializer must round-trip cleanly
        Console.WriteLine($"\n    ── Step 2 — Read original record with default serializer");
        var readDefault = DeserializeDefault<MigrationEvent>(persistedBytes);
        bool step2Ok = LogMigrationEvent(original, readDefault);

        // Step 3: Model200 must match original
        Console.WriteLine($"\n    ── Step 3 — Read original record with RuntimeTypeModel.CompatibilityLevel 200");
        var readModel200 = Deserialize<MigrationEvent>(Model200, persistedBytes);
        bool step3Ok = LogMigrationEvent(original, readModel200);

        // Step 4: fix — Model200 read → Model240 write → Model240 read
        Console.WriteLine($"\n    ── Step 4 — Write original record with RuntimeTypeModel.CompatibilityLevel 240, read back with RuntimeTypeModel.CompatibilityLevel 240");
        byte[] migratedBytes = Serialize(Model240, readModel200);
        var    readMigrated  = Deserialize<MigrationEvent>(Model240, migratedBytes);
        bool step4Ok = LogMigrationEvent(original, readMigrated);

        // Step 5: confirm migrated bytes unreadable by Model200
        Console.WriteLine($"\n    ── Step 5 — Write original record with RuntimeTypeModel.CompatibilityLevel 240, read back with RuntimeTypeModel.CompatibilityLevel 200 — DateTime/TimeSpan will be deserialized incorrectly");
        bool step5ShowsCorruption = false;
        try
        {
            var wrongRead       = Deserialize<MigrationEvent>(Model200, migratedBytes);
            bool createdAtWrong = wrongRead.CreatedAt != original.CreatedAt;
            bool durationWrong  = wrongRead.Duration  != original.Duration;
            LogField("CreatedAt",     original.CreatedAt,     wrongRead.CreatedAt);
            LogField("Duration",      original.Duration,      wrongRead.Duration);
            LogField("CorrelationId", original.CorrelationId, wrongRead.CorrelationId);
            LogField("Price",         original.Price,         wrongRead.Price);
            step5ShowsCorruption = createdAtWrong || durationWrong;
            Console.WriteLine($"      Corruption confirmed: {step5ShowsCorruption}");
        }
        catch (Exception ex)
        {
            step5ShowsCorruption = true;
            Console.WriteLine($"      Model200 throws reading migrated bytes: {ex.GetType().Name} — corruption confirmed");
        }

        return step1ShowsCorruption && step2Ok && step3Ok && step4Ok && step5ShowsCorruption;
    }

    // Scenario 2: MigrationEventTypeLevelCompat has [CompatibilityLevel(Level240)] on the class.
    //
    // FINDING: This type has always had [CompatibilityLevel(Level240)], so records in the database
    // are already Level240-encoded. No migration is needed for this type.
    //
    // The type-level attribute overrides the model DefaultCompatibilityLevel for all fields on this type.
    // Even Model200 applies Level240 decoding — and since bytes are Level240, reads are always correct.
    //
    // Note: the attribute does NOT cascade to nested types. MigrationEventAddress.VerifiedAt uses the
    // model's DefaultCompatibilityLevel. With Model200, nested VerifiedAt is read at Level200 (ticks),
    // which matches how it was written (no attribute on MigrationEventAddress) — still correct.
    //
    // Setup: Persist with default serializer.
    // Step 1: Read with default serializer — confirm all fields match original.
    // Step 2: Read with Model200 — confirm matches original.
    // Step 3: Write original record with Model240, read back with Model240 — confirm all fields preserved.
    // Step 4: Write original record with Model240, read back with Model200 — DateTime/TimeSpan will be deserialized incorrectly.
    static bool Scenario02()
    {
        var original = CreateTestEventTypeLevelCompat(2);

        // Setup
        Console.WriteLine("    Setup — Persisted record with type-level [CompatibilityLevel(Level240)] with default serializer");
        byte[] persistedBytes = SerializeDefault(original);

        // Step 1: default serializer round-trip
        Console.WriteLine($"\n    ── Step 1 — Read original record with default serializer");
        var readDefault = DeserializeDefault<MigrationEventTypeLevelCompat>(persistedBytes);
        bool step1Ok = true;
        step1Ok &= LogField("Id",                 original.Id,                    readDefault.Id);
        step1Ok &= LogField("Name",               original.Name,                  readDefault.Name);
        step1Ok &= LogField("IsActive",           original.IsActive,              readDefault.IsActive);
        step1Ok &= LogField("Counter",            original.Counter,               readDefault.Counter);
        step1Ok &= LogField("Amount",             original.Amount,                readDefault.Amount);
        step1Ok &= LogField("Payload",            original.Payload,               readDefault.Payload);
        step1Ok &= LogField("CreatedAt",          original.CreatedAt,             readDefault.CreatedAt);
        step1Ok &= LogField("Duration",           original.Duration,              readDefault.Duration);
        step1Ok &= LogField("CorrelationId",      original.CorrelationId,         readDefault.CorrelationId);
        step1Ok &= LogField("Price",              original.Price,                 readDefault.Price);
        step1Ok &= LogField("UpdatedAt",          original.UpdatedAt,             readDefault.UpdatedAt);
        step1Ok &= LogField("Timeout",            original.Timeout,               readDefault.Timeout);
        step1Ok &= LogField("Address.Street",     original.Address?.Street,       readDefault.Address?.Street);
        step1Ok &= LogField("Address.City",       original.Address?.City,         readDefault.Address?.City);
        step1Ok &= LogField("Address.VerifiedAt", original.Address?.VerifiedAt,   readDefault.Address?.VerifiedAt);
        for (int i = 0; i < Math.Max(original.Locations.Count, readDefault.Locations.Count); i++)
        {
            var exp = i < original.Locations.Count   ? original.Locations[i]   : null;
            var act = i < readDefault.Locations.Count ? readDefault.Locations[i] : null;
            step1Ok &= LogField($"Locations[{i}].Street",     exp?.Street,     act?.Street);
            step1Ok &= LogField($"Locations[{i}].City",       exp?.City,       act?.City);
            step1Ok &= LogField($"Locations[{i}].VerifiedAt", exp?.VerifiedAt, act?.VerifiedAt);
        }

        // Step 2: Model200 read
        Console.WriteLine($"\n    ── Step 2 — Read original record with RuntimeTypeModel.CompatibilityLevel 200");
        var readModel200 = Deserialize<MigrationEventTypeLevelCompat>(Model200, persistedBytes);
        bool step2Ok = true;
        step2Ok &= LogField("Id",                 original.Id,                    readModel200.Id);
        step2Ok &= LogField("Name",               original.Name,                  readModel200.Name);
        step2Ok &= LogField("IsActive",           original.IsActive,              readModel200.IsActive);
        step2Ok &= LogField("Counter",            original.Counter,               readModel200.Counter);
        step2Ok &= LogField("Amount",             original.Amount,                readModel200.Amount);
        step2Ok &= LogField("Payload",            original.Payload,               readModel200.Payload);
        step2Ok &= LogField("CreatedAt",          original.CreatedAt,             readModel200.CreatedAt);
        step2Ok &= LogField("Duration",           original.Duration,              readModel200.Duration);
        step2Ok &= LogField("CorrelationId",      original.CorrelationId,         readModel200.CorrelationId);
        step2Ok &= LogField("Price",              original.Price,                 readModel200.Price);
        step2Ok &= LogField("UpdatedAt",          original.UpdatedAt,             readModel200.UpdatedAt);
        step2Ok &= LogField("Timeout",            original.Timeout,               readModel200.Timeout);
        step2Ok &= LogField("Address.Street",     original.Address?.Street,       readModel200.Address?.Street);
        step2Ok &= LogField("Address.City",       original.Address?.City,         readModel200.Address?.City);
        step2Ok &= LogField("Address.VerifiedAt", original.Address?.VerifiedAt,   readModel200.Address?.VerifiedAt);
        for (int i = 0; i < Math.Max(original.Locations.Count, readModel200.Locations.Count); i++)
        {
            var exp = i < original.Locations.Count    ? original.Locations[i]    : null;
            var act = i < readModel200.Locations.Count ? readModel200.Locations[i] : null;
            step2Ok &= LogField($"Locations[{i}].Street",     exp?.Street,     act?.Street);
            step2Ok &= LogField($"Locations[{i}].City",       exp?.City,       act?.City);
            step2Ok &= LogField($"Locations[{i}].VerifiedAt", exp?.VerifiedAt, act?.VerifiedAt);
        }

        // Step 3: fix — read with Model200, write and read as type-level [CompatibilityLevel(Level240)] with Model240
        Console.WriteLine($"\n    ── Step 3 — Write original record with RuntimeTypeModel.CompatibilityLevel 240, read back with RuntimeTypeModel.CompatibilityLevel 240");
        byte[] migratedBytes = Serialize(Model240, readModel200);
        var    readMigrated  = Deserialize<MigrationEventTypeLevelCompat>(Model240, migratedBytes);

        bool step3Ok = true;
        step3Ok &= LogField("Id",                 original.Id,                    readMigrated.Id);
        step3Ok &= LogField("Name",               original.Name,                  readMigrated.Name);
        step3Ok &= LogField("IsActive",           original.IsActive,              readMigrated.IsActive);
        step3Ok &= LogField("Counter",            original.Counter,               readMigrated.Counter);
        step3Ok &= LogField("Amount",             original.Amount,                readMigrated.Amount);
        step3Ok &= LogField("Payload",            original.Payload,               readMigrated.Payload);
        step3Ok &= LogField("CreatedAt",          original.CreatedAt,             readMigrated.CreatedAt);
        step3Ok &= LogField("Duration",           original.Duration,              readMigrated.Duration);
        step3Ok &= LogField("CorrelationId",      original.CorrelationId,         readMigrated.CorrelationId);
        step3Ok &= LogField("Price",              original.Price,                 readMigrated.Price);
        step3Ok &= LogField("UpdatedAt",          original.UpdatedAt,             readMigrated.UpdatedAt);
        step3Ok &= LogField("Timeout",            original.Timeout,               readMigrated.Timeout);
        step3Ok &= LogField("Address.Street",     original.Address?.Street,       readMigrated.Address?.Street);
        step3Ok &= LogField("Address.City",       original.Address?.City,         readMigrated.Address?.City);
        step3Ok &= LogField("Address.VerifiedAt", original.Address?.VerifiedAt,   readMigrated.Address?.VerifiedAt);
        for (int i = 0; i < Math.Max(original.Locations.Count, readMigrated.Locations.Count); i++)
        {
            var exp = i < original.Locations.Count      ? original.Locations[i]      : null;
            var act = i < readMigrated.Locations.Count  ? readMigrated.Locations[i]  : null;
            step3Ok &= LogField($"Locations[{i}].Street",     exp?.Street,     act?.Street);
            step3Ok &= LogField($"Locations[{i}].City",       exp?.City,       act?.City);
            step3Ok &= LogField($"Locations[{i}].VerifiedAt", exp?.VerifiedAt, act?.VerifiedAt);
        }

        // Step 4: confirm migrated bytes unreadable by Model200
        Console.WriteLine($"\n    ── Step 4 — Write original record with RuntimeTypeModel.CompatibilityLevel 240, read back with RuntimeTypeModel.CompatibilityLevel 200 — DateTime/TimeSpan will be deserialized incorrectly");
        bool step4ShowsCorruption = false;
        try
        {
            var wrongRead   = Deserialize<MigrationEventTypeLevelCompat>(Model200, migratedBytes);
            bool outerWrong = wrongRead.CreatedAt != original.CreatedAt || wrongRead.Duration != original.Duration;
            LogField("CreatedAt", original.CreatedAt, wrongRead.CreatedAt);
            LogField("Duration",  original.Duration,  wrongRead.Duration);
            step4ShowsCorruption = outerWrong;
            Console.WriteLine($"      Corruption confirmed: {step4ShowsCorruption}");
        }
        catch (Exception ex)
        {
            step4ShowsCorruption = true;
            Console.WriteLine($"      Model200 throws reading migrated bytes: {ex.GetType().Name} — corruption confirmed");
        }

        return step1Ok && step2Ok && step3Ok && step4ShowsCorruption;
    }

    // Scenario 3: MigrationEventPropertyLevelCompat has [CompatibilityLevel(Level240)] on breaking members only.
    //
    // FINDING: This type has always had [CompatibilityLevel(Level240)] on its DateTime/TimeSpan properties,
    // so those fields are already Level240-encoded in the database. No migration is needed for this type.
    //
    // Only attributed properties (DateTime, TimeSpan) use Level240; all others use the model default.
    // With RuntimeTypeModel.CompatibilityLevel set at 200: attributed fields are decoded at Level240 (property attr overrides) — matches the bytes.
    // Non-attributed fields (Guid, decimal, MigrationEventAddress.VerifiedAt) use model default (Level200)
    // which matches how they were written — still correct.
    //
    // Setup: Persist with default serializer.
    // Step 1: Read with default serializer — confirm all fields match original.
    // Step 2: Read with Model200 — confirm matches original.
    // Step 3: Write original record with Model240, read back with Model240 — confirm all fields preserved.
    // Step 4: Write original record with Model240, read back with Model200 — DateTime/TimeSpan will be deserialized incorrectly.
    static bool Scenario03()
    {
        var original = CreateTestEventPropertyLevelCompat(3);

        // Setup
        Console.WriteLine("    Setup — Persisted record with property-level [CompatibilityLevel(Level240)] with default serializer");
        byte[] persistedBytes = SerializeDefault(original);

        // Step 1: default serializer round-trip
        Console.WriteLine($"\n    ── Step 1 — Read original record with default serializer");
        var readDefault = DeserializeDefault<MigrationEventPropertyLevelCompat>(persistedBytes);
        bool step1Ok = true;
        step1Ok &= LogField("Id",                 original.Id,                    readDefault.Id);
        step1Ok &= LogField("Name",               original.Name,                  readDefault.Name);
        step1Ok &= LogField("IsActive",           original.IsActive,              readDefault.IsActive);
        step1Ok &= LogField("Counter",            original.Counter,               readDefault.Counter);
        step1Ok &= LogField("Amount",             original.Amount,                readDefault.Amount);
        step1Ok &= LogField("Payload",            original.Payload,               readDefault.Payload);
        step1Ok &= LogField("CreatedAt",          original.CreatedAt,             readDefault.CreatedAt);
        step1Ok &= LogField("Duration",           original.Duration,              readDefault.Duration);
        step1Ok &= LogField("CorrelationId",      original.CorrelationId,         readDefault.CorrelationId);
        step1Ok &= LogField("Price",              original.Price,                 readDefault.Price);
        step1Ok &= LogField("UpdatedAt",          original.UpdatedAt,             readDefault.UpdatedAt);
        step1Ok &= LogField("Timeout",            original.Timeout,               readDefault.Timeout);
        step1Ok &= LogField("Address.Street",     original.Address?.Street,       readDefault.Address?.Street);
        step1Ok &= LogField("Address.City",       original.Address?.City,         readDefault.Address?.City);
        step1Ok &= LogField("Address.VerifiedAt", original.Address?.VerifiedAt,   readDefault.Address?.VerifiedAt);
        for (int i = 0; i < Math.Max(original.Locations.Count, readDefault.Locations.Count); i++)
        {
            var exp = i < original.Locations.Count   ? original.Locations[i]   : null;
            var act = i < readDefault.Locations.Count ? readDefault.Locations[i] : null;
            step1Ok &= LogField($"Locations[{i}].Street",     exp?.Street,     act?.Street);
            step1Ok &= LogField($"Locations[{i}].City",       exp?.City,       act?.City);
            step1Ok &= LogField($"Locations[{i}].VerifiedAt", exp?.VerifiedAt, act?.VerifiedAt);
        }

        // Step 2: Model200 read
        Console.WriteLine($"\n    ── Step 2 — Read original record with RuntimeTypeModel.CompatibilityLevel 200");
        var readModel200 = Deserialize<MigrationEventPropertyLevelCompat>(Model200, persistedBytes);
        bool step2Ok = true;
        step2Ok &= LogField("Id",                 original.Id,                    readModel200.Id);
        step2Ok &= LogField("Name",               original.Name,                  readModel200.Name);
        step2Ok &= LogField("IsActive",           original.IsActive,              readModel200.IsActive);
        step2Ok &= LogField("Counter",            original.Counter,               readModel200.Counter);
        step2Ok &= LogField("Amount",             original.Amount,                readModel200.Amount);
        step2Ok &= LogField("Payload",            original.Payload,               readModel200.Payload);
        step2Ok &= LogField("CreatedAt",          original.CreatedAt,             readModel200.CreatedAt);
        step2Ok &= LogField("Duration",           original.Duration,              readModel200.Duration);
        step2Ok &= LogField("CorrelationId",      original.CorrelationId,         readModel200.CorrelationId);
        step2Ok &= LogField("Price",              original.Price,                 readModel200.Price);
        step2Ok &= LogField("UpdatedAt",          original.UpdatedAt,             readModel200.UpdatedAt);
        step2Ok &= LogField("Timeout",            original.Timeout,               readModel200.Timeout);
        step2Ok &= LogField("Address.Street",     original.Address?.Street,       readModel200.Address?.Street);
        step2Ok &= LogField("Address.City",       original.Address?.City,         readModel200.Address?.City);
        step2Ok &= LogField("Address.VerifiedAt", original.Address?.VerifiedAt,   readModel200.Address?.VerifiedAt);
        for (int i = 0; i < Math.Max(original.Locations.Count, readModel200.Locations.Count); i++)
        {
            var exp = i < original.Locations.Count    ? original.Locations[i]    : null;
            var act = i < readModel200.Locations.Count ? readModel200.Locations[i] : null;
            step2Ok &= LogField($"Locations[{i}].Street",     exp?.Street,     act?.Street);
            step2Ok &= LogField($"Locations[{i}].City",       exp?.City,       act?.City);
            step2Ok &= LogField($"Locations[{i}].VerifiedAt", exp?.VerifiedAt, act?.VerifiedAt);
        }

        // Step 3: fix — read with Model200, write and read as property-level [CompatibilityLevel(Level240)] with Model240
        Console.WriteLine($"\n    ── Step 3 — Write original record with RuntimeTypeModel.CompatibilityLevel 240, read back with RuntimeTypeModel.CompatibilityLevel 240 vs original");
        byte[] migratedBytes = Serialize(Model240, readModel200);
        var readMigrated  = Deserialize<MigrationEventPropertyLevelCompat>(Model240, migratedBytes);

        bool step3Ok = true;
        step3Ok &= LogField("Id",                 original.Id,                    readMigrated.Id);
        step3Ok &= LogField("Name",               original.Name,                  readMigrated.Name);
        step3Ok &= LogField("IsActive",           original.IsActive,              readMigrated.IsActive);
        step3Ok &= LogField("Counter",            original.Counter,               readMigrated.Counter);
        step3Ok &= LogField("Amount",             original.Amount,                readMigrated.Amount);
        step3Ok &= LogField("Payload",            original.Payload,               readMigrated.Payload);
        step3Ok &= LogField("CreatedAt",          original.CreatedAt,             readMigrated.CreatedAt);
        step3Ok &= LogField("Duration",           original.Duration,              readMigrated.Duration);
        step3Ok &= LogField("CorrelationId",      original.CorrelationId,         readMigrated.CorrelationId);
        step3Ok &= LogField("Price",              original.Price,                 readMigrated.Price);
        step3Ok &= LogField("UpdatedAt",          original.UpdatedAt,             readMigrated.UpdatedAt);
        step3Ok &= LogField("Timeout",            original.Timeout,               readMigrated.Timeout);
        step3Ok &= LogField("Address.Street",     original.Address?.Street,       readMigrated.Address?.Street);
        step3Ok &= LogField("Address.City",       original.Address?.City,         readMigrated.Address?.City);
        step3Ok &= LogField("Address.VerifiedAt", original.Address?.VerifiedAt,   readMigrated.Address?.VerifiedAt);
        for (int i = 0; i < Math.Max(original.Locations.Count, readMigrated.Locations.Count); i++)
        {
            var exp = i < original.Locations.Count     ? original.Locations[i]     : null;
            var act = i < readMigrated.Locations.Count ? readMigrated.Locations[i] : null;
            step3Ok &= LogField($"Locations[{i}].Street",     exp?.Street,     act?.Street);
            step3Ok &= LogField($"Locations[{i}].City",       exp?.City,       act?.City);
            step3Ok &= LogField($"Locations[{i}].VerifiedAt", exp?.VerifiedAt, act?.VerifiedAt);
        }

        // Step 4: confirm migrated bytes unreadable by Model200
        Console.WriteLine($"\n    ── Step 4 — Write original record with RuntimeTypeModel.CompatibilityLevel 240, read back with RuntimeTypeModel.CompatibilityLevel 200 — DateTime/TimeSpan will be deserialized incorrectly");
        bool step4ShowsCorruption = false;
        try
        {
            var wrongRead   = Deserialize<MigrationEventPropertyLevelCompat>(Model200, migratedBytes);
            bool outerWrong = wrongRead.CreatedAt != original.CreatedAt || wrongRead.Duration != original.Duration;
            LogField("CreatedAt", original.CreatedAt, wrongRead.CreatedAt);
            LogField("Duration",  original.Duration,  wrongRead.Duration);
            step4ShowsCorruption = outerWrong;
            Console.WriteLine($"      Corruption confirmed: {step4ShowsCorruption}");
        }
        catch (Exception ex)
        {
            step4ShowsCorruption = true;
            Console.WriteLine($"      Model200 throws reading migrated bytes: {ex.GetType().Name} — corruption confirmed");
        }

        return step1Ok && step2Ok && step3Ok && step4ShowsCorruption;
    }
}
