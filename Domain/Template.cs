using System.Text.RegularExpressions;
using Base.Domain;

namespace Domain;

public class Template : BaseEntity
{
    private static readonly Regex TextKeyPattern = new(@"\bT\[""([^""]+)""\]", RegexOptions.Compiled);

    public Guid NotificationTypeId { get; set; }
    public EChannel Channel { get; set; }
    public string Tenant { get; set; } = string.Empty;
    public string Title { get; set; } = default!;
    public string Body { get; set; } = default!;
    public bool IsActive { get; set; } = true;

    public IReadOnlyList<string> GetTextKeys()
    {
        return TextKeyPattern.Matches(Title + "\n" + Body)
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .ToList();
    }
}
