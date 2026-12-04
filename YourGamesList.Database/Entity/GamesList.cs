using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace YourGamesList.Database.Entity;

[ExcludeFromCodeCoverage]
public class GamesList
{
    public Guid Id { get; set; }

    public required DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ModifiedAt { get; set; }

    /// <summary>
    /// When false, the list cannot be deleted and its name, description and privacy cannot be changed. Its entries remain modifiable.
    /// </summary>
    public required bool Editable { get; set; }
    [StringLength(500)] public string? Description { get; set; }
    public required bool IsPrivate { get; set; }

    /// <summary>
    /// Personal marker set by the owner. Not affected by <see cref="Editable"/>.
    /// </summary>
    public bool IsStarred { get; set; }

    [StringLength(50)] public required string Name { get; set; }
    [StringLength(50)] public required string NormalizedName { get; set; }

    public Guid UserId { get; set; }
    public virtual User User { get; set; } = null!;

    public virtual ICollection<GamesListEntry> GamesListEntries { get; } = [];
}