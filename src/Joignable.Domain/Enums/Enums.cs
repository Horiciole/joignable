namespace Joignable.Domain.Enums;

// Les énumérations sont stockées en texte en base (contrainte CHECK), voir spécifications §4.
// Ne jamais renommer une valeur existante sans migration de données.

public enum UserStatus { Active, Suspended, Banned }

public enum UserRole { Holder, Requester, OrgAgent, SuperAdmin }

public enum RelationMode { Direct, Relay }

public enum RelationStatus { Pending, Validated, Refused, Withdrawn }

public enum VerificationPurpose { Register, Login, Relation, RequesterPhone }

public enum VerificationChannel { WhatsApp, Sms }

public enum VerificationStatus { Pending, Verified, Expired, Failed }

public enum AccessReason { Unreachable, Medical, Accident, Other }

public enum AccessAction { RevealOne, RevealNext, Relay }

public enum IdentityCheckStatus { Submitted, Approved, Rejected }

public enum ReportStatus { New, UnderReview, Upheld, Rejected }

public enum ConsentDocumentKind { Terms, Privacy, RelationConsent }

public enum ConsentSubjectKind { Holder, Relation }

public enum ConsentProof { WhatsApp, Sms, Web }

public enum OutboxChannel { Email, Sms }

public enum OutboxStatus { Pending, Sent, Failed }

public enum RelationKind { Parent, Spouse, Sibling, Child, Friend, Other }

public enum NotificationKind { RelationValidated, RelationRefused, RelationWithdrawn, AccessOccurred, RelayRequested, ReportUpdated }

public enum AccessRequestOutcome { Denied, RevealOne, Relay }

public enum ReportAuthorKind { Holder, Relation, Requester, System }

public enum Sanction { None, Warning, Suspension, Ban }
