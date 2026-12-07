using System;
using System.Collections.Generic;

namespace SIMS.Web.Models;

public sealed class MyRegistrationViewModel
{
    public string StudentName { get; set; } = string.Empty;
    public string StudentCode { get; set; } = string.Empty;
    public bool IsLinked { get; set; } = true;
    public IReadOnlyList<MyRegistrationSectionRow> Sections { get; set; }
        = Array.Empty<MyRegistrationSectionRow>();
    public IReadOnlyList<MyRegistrationEnrollmentRow> MyEnrollments { get; set; }
        = Array.Empty<MyRegistrationEnrollmentRow>();
}

public sealed class MyRegistrationSectionRow
{
    public int SectionId { get; set; }
    public string SectionCode { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public string CourseCode { get; set; } = string.Empty;
    public int Credits { get; set; }
    public int Capacity { get; set; }
    public string Status { get; set; } = string.Empty;
    public bool PeriodOpen { get; set; }
    public bool AlreadyEnrolled { get; set; }
    public bool CanRegister => PeriodOpen && !AlreadyEnrolled &&
        string.Equals(Status, "Open", StringComparison.OrdinalIgnoreCase);
}

public sealed class MyRegistrationEnrollmentRow
{
    public long EnrollmentId { get; set; }
    public string SectionCode { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime RegisteredAt { get; set; }
    // Server-computed display hint only. Cancel POST rechecks all conditions.
    public bool CanCancel { get; set; }
}
