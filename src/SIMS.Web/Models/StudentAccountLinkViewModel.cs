
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Accounts;

namespace SIMS.Web.Models;

public sealed class StudentAccountLinkViewModel
{
    public int UserId { get; set; }

    public string Username { get; set; } = string.Empty;

    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Please select a student.")]
    public int StudentId { get; set; }

    public IReadOnlyList<AvailableStudentProfileDto>
        AvailableStudents
    { get; set; } =
            Array.Empty<AvailableStudentProfileDto>();
}
