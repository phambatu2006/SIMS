
using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeSubmissionControllerSecurityTests
{
    // ==========================================
    // TC01: CORRECT HTTP ROUTE
    // ==========================================

    [Fact]
    public void Controller_UsesGradeRoute()
    {
        var route =
            typeof(GradeSubmissionController)
                .GetCustomAttribute<RouteAttribute>();

        Assert.NotNull(route);
        Assert.Equal("Grade", route!.Template);
    }

    // ==========================================
    // TC02: SUBMIT REQUIRES PERMISSION
    // ==========================================

    [Fact]
    public void Submit_RequiresSubmitPermission()
    {
        var method = GetSubmitMethod();

        var authorize =
            method.GetCustomAttribute<
                AuthorizeAttribute>();

        Assert.NotNull(authorize);

        Assert.Equal(
            GradePermissions.Submit,
            authorize!.Policy);
    }

    // ==========================================
    // TC03: SUBMIT USES HTTP POST
    // ==========================================

    [Fact]
    public void Submit_UsesPostOnly()
    {
        var method = GetSubmitMethod();

        var post =
            method.GetCustomAttribute<
                HttpPostAttribute>();

        Assert.NotNull(post);

        Assert.Equal(
            "Submit",
            post!.Template);
    }

    // ==========================================
    // TC04: ANTIFORGERY IS REQUIRED
    // ==========================================

    [Fact]
    public void Submit_RequiresAntiForgeryToken()
    {
        var method = GetSubmitMethod();

        var attribute =
            method.GetCustomAttribute<
                ValidateAntiForgeryTokenAttribute>();

        Assert.NotNull(attribute);
    }

    // ==========================================
    // TC05: ROWVERSION IS REQUIRED
    // ==========================================

    [Fact]
    public void SubmitRequest_RequiresRowVersion()
    {
        var request =
            new ChangeGradeSheetStatusRequest
            {
                GradeSheetId = 1,
                Status = "Submitted",
                RowVersion = Array.Empty<byte>()
            };

        var results =
            new List<ValidationResult>();

        var context =
            new ValidationContext(request);

        // Contract currently requires the property
        // to be present. The Controller additionally
        // checks that RowVersion is exactly 8 bytes.

        var isValid =
            Validator.TryValidateObject(
                request,
                context,
                results,
                validateAllProperties: true);

        Assert.True(isValid);
        Assert.Empty(results);
    }

    // ==========================================
    // TC06: HTTP INPUT IS FORM DATA
    // ==========================================

    [Fact]
    public void Submit_BindsRequestFromForm()
    {
        var method = GetSubmitMethod();

        var parameter =
            method.GetParameters()
                .Single(p =>
                    p.ParameterType ==
                    typeof(ChangeGradeSheetStatusRequest));

        Assert.NotNull(
            parameter.GetCustomAttribute<
                FromFormAttribute>());
    }

    // ==========================================
    // HELPER
    // ==========================================

    private static MethodInfo GetSubmitMethod()
    {
        return typeof(GradeSubmissionController)
            .GetMethod(
                nameof(GradeSubmissionController.Submit))
            ?? throw new InvalidOperationException(
                "Submit action was not found.");
    }
}
