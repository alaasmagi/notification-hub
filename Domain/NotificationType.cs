using Base.Domain;

namespace Domain;

public class NotificationType : BaseEntity
{
    public const string ManualKeyPrefix = "manual.";

    public Guid ClientId { get; set; }
    public string Key { get; set; } = default!;
    public bool IsActive { get; set; } = true;

    public bool IsManual => Key.StartsWith(ManualKeyPrefix, StringComparison.Ordinal);
}
