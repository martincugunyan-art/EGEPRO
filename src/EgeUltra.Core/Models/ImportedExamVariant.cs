using EgeUltra.Core.Abstractions;

namespace EgeUltra.Core.Models;

public sealed class ImportedExamVariant : IEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfileId { get; set; }
    public string VariantKey { get; set; } = string.Empty;
    public SubjectId SubjectId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int MaterialYear { get; set; }
    public string Source { get; set; } = string.Empty;
    public bool IsOfficial { get; set; }
    public string ContentJson { get; set; } = string.Empty;
    public DateTime ImportedUtc { get; set; } = DateTime.UtcNow;
}
