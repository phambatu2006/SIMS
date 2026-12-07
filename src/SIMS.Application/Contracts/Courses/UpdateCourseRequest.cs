
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Courses;

public sealed class UpdateCourseRequest
{
    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Invalid course ID.")]
    public int CourseId { get; set; }

    [Required(ErrorMessage = "Course code is required.")]
    [StringLength(
        32,
        ErrorMessage = "Course code cannot exceed 32 characters.")]
    public string CourseCode { get; set; }
        = string.Empty;

    [Required(ErrorMessage = "Course name is required.")]
    [StringLength(
        160,
        ErrorMessage = "Course name cannot exceed 160 characters.")]
    public string CourseName { get; set; }
        = string.Empty;

    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Credits must be greater than zero.")]
    public int Credits { get; set; }
}
