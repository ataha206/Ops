namespace FleetManagement.Domain.Enums;

/// <summary>Field app user profile — separate from fleet <c>Driver</c> (vehicle assignment).</summary>
public enum PersonKind
{
    FieldWorker = 0,
    Student = 1,
    Researcher = 2,
    Other = 99,
}
