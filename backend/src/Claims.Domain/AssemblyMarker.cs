namespace Claims.Domain;

/// <summary>
/// Marker type for assembly scanning. Claims.Domain holds pure business rules over Claims.Models entities
/// (state machine, reserve authority policy, outstanding calculation) and domain events.
/// </summary>
public sealed class AssemblyMarker;
