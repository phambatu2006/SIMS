
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Services;

public static class GradeSheetWorkflow
{
    // ==========================================
    // 1. GradeSheet Status Constants
    // ==========================================

    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string Returned = "Returned";
    public const string Approved = "Approved";
    public const string Published = "Published";

    // ==========================================
    // 2. Validate Known Status
    // ==========================================

    public static bool IsValidStatus(string? status)
    {
        return status is
            Draft or
            Submitted or
            Returned or
            Approved or
            Published;
    }

    // ==========================================
    // 3. Check Allowed Transition
    // ==========================================

    public static bool CanTransition(
        string? currentStatus,
        string? targetStatus)
    {
        if (!IsValidStatus(currentStatus) ||
            !IsValidStatus(targetStatus))
        {
            return false;
        }

        return (currentStatus, targetStatus) switch
        {
            (Draft, Submitted) => true,

            (Returned, Submitted) => true,

            (Submitted, Approved) => true,

            (Submitted, Returned) => true,

            (Approved, Published) => true,

            _ => false
        };
    }

    // ==========================================
    // 4. Validate Transition
    // ==========================================

    public static void ValidateTransition(
        string? currentStatus,
        string? targetStatus)
    {
        if (!IsValidStatus(currentStatus))
        {
            throw new ValidationException(
                "Current GradeSheet status is invalid.");
        }

        if (!IsValidStatus(targetStatus))
        {
            throw new ValidationException(
                "Target GradeSheet status is invalid.");
        }

        if (!CanTransition(
            currentStatus,
            targetStatus))
        {
            throw new ValidationException(
                $"Invalid GradeSheet transition: " +
                $"{currentStatus} -> {targetStatus}.");
        }
    }

    // ==========================================
    // 5. Check Whether Scores Are Editable
    // ==========================================

    public static bool CanEditScores(string? status)
    {
        return status is Draft or Returned;
    }

    // ==========================================
    // 6. Check Whether All Scores Are Present
    // ==========================================

    public static bool AreRequiredScoresComplete(
        IEnumerable<(bool IsRequired, decimal? Score)>
            components)
    {
        ArgumentNullException.ThrowIfNull(components);

        return components.All(x =>
            !x.IsRequired || x.Score.HasValue);
    }

    // ==========================================
    // 7. Check Component Weight Total
    // ==========================================

    public static bool IsWeightTotalValid(
        IEnumerable<decimal> weights)
    {
        ArgumentNullException.ThrowIfNull(weights);

        var values = weights.ToArray();

        if (values.Length == 0)
            return false;

        if (values.Any(x => x <= 0m || x > 100m))
            return false;

        return values.Sum() == 100m;
    }
}
