namespace SouqSharm.SharedKernel.Domain;

/// <summary>
/// Every insert, update and delete of this entity is written to the audit trail (old and new values, secrets masked)
/// in the same transaction as the change.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = false)]
public sealed class AuditedAttribute : Attribute;
