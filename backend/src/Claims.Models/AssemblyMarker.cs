namespace Claims.Models;

/// <summary>
/// Marker type for assembly scanning (architecture tests, EF configuration discovery).
/// Claims.Models holds the DB entities — code-first source of truth. It must stay free of any
/// project or package dependency (no EF Core, no attributes); mapping lives in Claims.Api.Infrastructure.
/// </summary>
public sealed class AssemblyMarker;
