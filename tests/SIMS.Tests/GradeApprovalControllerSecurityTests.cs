
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Reflection;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Services;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeApprovalControllerSecurityTests
{
    private static MethodInfo GetDecideMethod()
    {
        return typeof(GradeApprovalController)
            .GetMethod(
                nameof(GradeApprovalController.Decide))
            ?? throw new InvalidOperationException(
                "Decide action was not found.");
    }

    // ==========================================
    // TC01: CONTROLLER ROUTE
    // ==========================================

    [Fact]
    public void Controller_UsesGradeRoute()
    {
        var attribute =
            typeof(GradeApprovalController)
                .GetCustomAttribute<RouteAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal("Grade", attribute!.Template);
    }

    // ==========================================
    // TC02: POST ONLY
    // ==========================================

    [Fact]
    public void Decide_UsesHttpPost()
    {
        var attribute =
            GetDecideMethod()
                .GetCustomAttribute<HttpPostAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal("Review", attribute!.Template);
    }

    // ==========================================
    // TC03: REVIEW PERMISSION REQUIRED
    // ==========================================

    [Fact]
    public void Decide_RequiresReviewPermission()
    {
        var attribute =
            GetDecideMethod()
                .GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(attribute);

        Assert.Equal(
            GradePermissions.Review,
            attribute!.Policy);
    }

    // ==========================================
    // TC04: ANTIFORGERY PROTECTION
    // ==========================================

    [Fact]
    public void Decide_RequiresAntiForgeryToken()
    {
        var attribute =
            GetDecideMethod()
                .GetCustomAttribute<
                    ValidateAntiForgeryTokenAttribute>();

        Assert.NotNull(attribute);
    }

    // ==========================================
    // TC05: REQUEST IS FORM DATA
    // ==========================================

    [Fact]
    public void Decide_BindsRequestFromForm()
    {
        var parameter =
            GetDecideMethod()
                .GetParameters()
                .Single(x =>
                    x.ParameterType ==
                    typeof(GradeApprovalDecisionRequest));

        Assert.NotNull(
            parameter.GetCustomAttribute<FromFormAttribute>());
    }

    // ==========================================
    // TC06: INVALID ROWVERSION
    // ==========================================

    [Fact]
    public void Request_InvalidRowVersion_FailsValidation()
    {
        var request =
            new GradeApprovalDecisionRequest
            {
                GradeSheetId = 1,
                Decision = GradeSheetWorkflow.Approved,
                RowVersion = new byte[2]
            };

        var results = new List<ValidationResult>();

        var valid =
            Validator.TryValidateObject(
                request,
                new ValidationContext(request),
                results,
                validateAllProperties: true);

        Assert.False(valid);
        Assert.NotEmpty(results);
    }

    // ==========================================
    // TC07: VALID APPROVED REQUEST
    // ==========================================

    [Fact]
    public void Request_ValidApprovedRequest_PassesAnnotations()
    {
        var request =
            new GradeApprovalDecisionRequest
            {
                GradeSheetId = 1,
                Decision = GradeSheetWorkflow.Approved,
                Reason = null,
                RowVersion = new byte[8]
            };

        var results = new List<ValidationResult>();

        var valid =
            Validator.TryValidateObject(
                request,
                new ValidationContext(request),
                results,
                validateAllProperties: true);

        Assert.True(valid);
        Assert.Empty(results);
    }
}
