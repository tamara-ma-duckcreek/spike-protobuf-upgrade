using ProtoBuf;
using ProtoBuf.Meta;

namespace ProtobufMigrationSpike;

// Nested type used across all three MigrationEvent variants.
// Contains DateTime? to verify that cross-level behaviour applies to nested object fields.
// Has no CompatibilityLevel attribute — always uses the model's DefaultCompatibilityLevel.
[ProtoContract]
public class MigrationEventAddress
{
    [ProtoMember(1)] public string Street { get; set; } = "";
    [ProtoMember(2)] public string City { get; set; } = "";
    [ProtoMember(3)] public DateTime? VerifiedAt { get; set; }
}

// Scenario 1 — no CompatibilityLevel attribute; model DefaultCompatibilityLevel applies.
// Stable types: int, string, bool, long, double, byte[] — unaffected by level changes.
// Breaking types: DateTime, TimeSpan — encoding changes between Level200 (ticks) and Level240 (WellKnown).
// Guid, decimal — confirmed unchanged across levels (no cross-level migration concern).
[ProtoContract]
public class MigrationEvent
{
    // Stable across levels
    [ProtoMember(1)]  public int Id { get; set; }
    [ProtoMember(2)]  public string Name { get; set; } = "";
    [ProtoMember(3)]  public bool IsActive { get; set; }
    [ProtoMember(4)]  public long Counter { get; set; }
    [ProtoMember(5)]  public double Amount { get; set; }
    [ProtoMember(6)]  public byte[] Payload { get; set; } = [];

    // Breaking types
    [ProtoMember(7)]  public DateTime CreatedAt { get; set; }
    [ProtoMember(8)]  public TimeSpan Duration { get; set; }
    [ProtoMember(9)]  public Guid CorrelationId { get; set; }
    [ProtoMember(10)] public decimal Price { get; set; }

    // Nullable breaking types
    [ProtoMember(11)] public DateTime? UpdatedAt { get; set; }
    [ProtoMember(12)] public TimeSpan? Timeout { get; set; }

    // Nested object
    [ProtoMember(13)] public MigrationEventAddress? Address { get; set; }

    // Array of nested objects — verifies collection serialization across level migration
    [ProtoMember(14)] public List<MigrationEventAddress> Locations { get; set; } = [];
}

// Scenario 2 — [CompatibilityLevel(Level240)] at type level.
// The class attribute overrides the model DefaultCompatibilityLevel for all fields on this type.
// Even Model200 will apply Level240 decoding — cannot be used to read Level200-encoded bytes.
// Note: the attribute does not cascade to nested types. MigrationEventAddress.VerifiedAt
//       will still use the model's DefaultCompatibilityLevel, not the outer type's Level240.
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

// Scenario 3 — [CompatibilityLevel(Level240)] at property level on breaking fields only.
// Only attributed properties (DateTime, TimeSpan) use Level240; all others use the model default.
// Guid and decimal are not attributed — they are unchanged across levels anyway.
// MigrationEventAddress.VerifiedAt is in the nested type and has no attribute — uses model default.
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
