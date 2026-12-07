
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.CourseSections;

public sealed class UpdateCourseSectionRequest
{
    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Invalid section ID.")]
    public int SectionId { get; set; }

    [Required(
        ErrorMessage = "Section code is required.")]
    [StringLength(
        45,
        ErrorMessage =
            "Section code cannot exceed 45 characters.")]
    public string SectionCode { get; set; }
        = string.Empty;

    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Please select a valid course.")]
    public int CourseId { get; set; }

    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Please select a valid semester.")]
    public int SemesterId { get; set; }

    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Please select a valid lecturer.")]
    public int LecturerId { get; set; }

    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Capacity must be greater than zero.")]
    public int Capacity { get; set; }

    [Required(
        ErrorMessage = "Status is required.")]
    [StringLength(
        24,
        ErrorMessage =
            "Status cannot exceed 24 characters.")]
    public string Status { get; set; }
        = "Open";
}
