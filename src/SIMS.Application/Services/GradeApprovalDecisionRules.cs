
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Grades;

namespace SIMS.Application.Services;

public static class GradeApprovalDecisionRules
{
    // ==========================================
    // 1. APPROVAL DECISION CONSTANTS
    // ==========================================

    public const string Approved = "Approved";

    public const string Returned = "Returned";

    // ==========================================
    // 2. VALIDATE DECISION
    // ==========================================

    public static bool IsValidDecision(
        string? decision)
    {
        return decision is Approved or Returned;
    }

    // ==========================================
    // 3. CHECK REQUIRED REASON
    // ==========================================

    public static bool IsReasonValid(
        string? decision,
        string? reason)
    {
        if (!IsValidDecision(decision))
            return false;

        var trimmedReason = reason?.Trim();

        if (trimmedReason?.Length > 600)
            return false;

        // Returning a GradeSheet requires
        // a non-empty explanation.

        if (decision == Returned)
        {
            return !string.IsNullOrWhiteSpace(
                trimmedReason);
        }

        // Approved does not require a reason.

        return true;
    }

    // ==========================================
    // 4. VALIDATE APPROVAL REQUEST
    // ==========================================

    public static void ValidateRequest(
        GradeApprovalDecisionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        Validator.ValidateObject(
            request,
            new ValidationContext(request),
            validateAllProperties: true);

        if (!IsValidDecision(request.Decision))
        {
            throw new ValidationException(
                "Decision must be Approved or Returned.");
        }

        if (!IsReasonValid(
                request.Decision,
                request.Reason))
        {
            throw new ValidationException(
                "A valid reason is required when " +
                "returning a GradeSheet.");
        }

        if (request.RowVersion == null ||
            request.RowVersion.Length != 8)
        {
            throw new ValidationException(
                "A valid GradeSheet RowVersion " +
                "is required.");
        }
    }

    // ==========================================
    // 5. VALIDATE STATUS TRANSITION
    // ==========================================

    public static void ValidateTransition(
        string currentStatus,
        string decision)
    {
        if (!IsValidDecision(decision))
        {
            throw new ValidationException(
                "Invalid approval decision.");
        }

        GradeSheetWorkflow.ValidateTransition(
            currentStatus,
            decision);
    }

    // ==========================================
    // 6. NORMALIZE REASON
    // ==========================================

    public static string? NormalizeReason(
        string? reason)
    {
        var trimmed = reason?.Trim();

        return string.IsNullOrEmpty(trimmed)
            ? null
            : trimmed;
    }
}
