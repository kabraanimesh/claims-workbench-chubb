namespace Claims.Models.Enums;

// Stored as text with check constraints (DESIGN §3.5). Renaming a member is a schema change.

public enum LineOfBusiness { Motor, Property }

public enum ClaimStatus { Registered, InReview, AwaitingInfo, Approved, Settled, Declined, Closed }

/// <summary>Whose move it is — separate from lifecycle status (ADR 0011).</summary>
public enum PendingWith { Adjuster, Supervisor, Claimant, Repairer }

public enum ClaimPriority { Low, Normal, High, Urgent }

public enum UserRole { Adjuster, Supervisor }

public enum PolicyholderKind { Person, Company }

public enum PolicyStatus { Active, Lapsed, Cancelled }

public enum LossCause { Collision, Theft, Fire, Flood, Storm, EscapeOfWater, Vandalism, Other }

public enum InsuredItemType { Vehicle, Building, Contents }

public enum PartyRole { Policyholder, Driver, ThirdParty, Witness }

public enum ReserveCategory { OwnDamage, ThirdPartyProperty, ThirdPartyInjury, PropertyDamage, Expenses }

public enum ReserveStatus { Approved, PendingApproval, Rejected }

public enum DocumentCategory { Photo, Estimate, Invoice, PoliceReport, Correspondence, Other }

public enum DocumentStatus { Available, Quarantined }

public enum RepairerSpecialism { Motor, Property, Both }

public enum AssignmentStatus { Assigned, Accepted, InProgress, Completed, Cancelled }

public enum MessageDirection { Outbound, Inbound }

public enum MessageChannel { Email }

public enum MessageStatus { Queued, Sending, Delivered, Failed }

public enum DeliveryOutcome { Success, TransientFailure, PermanentFailure }

public enum NotificationType { ReserveApproved, ReserveRejected, MessageFailed, SlaApproaching }
