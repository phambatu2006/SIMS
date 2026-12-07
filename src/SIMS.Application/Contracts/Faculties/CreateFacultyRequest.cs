
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Faculties;

public sealed class CreateFacultyRequest
{
    [Required(ErrorMessage = "Faculty name is required.")]
    [StringLength(
        150,
        ErrorMessage = "Faculty name cannot exceed 150 characters.")]
    public string FacultyName { get; set; }
        = string.Empty;
}
