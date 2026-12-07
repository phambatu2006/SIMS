
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeScoreControllerSecurityTests
{
    private static MethodInfo GetPostEditMethod()
    {
        return typeof(GradeScoreController)
            .GetMethods()
            .Single(m =>
                m.Name == nameof(GradeScoreController.Edit)
                && m.GetParameters().Any(p =>
                    p.ParameterType ==
                    typeof(UpdateGradeEntryScoreRequest)));
    }

    // TC01
    [Fact]
    public void Controller_UsesGradeScoreRoute()
    {
        var route =
            typeof(GradeScoreController)
                .GetCustomAttribute<RouteAttribute>();

        Assert.NotNull(route);
        Assert.Equal("GradeScore", route!.Template);
    }

    // TC02
    [Fact]
    public void Controller_RequiresEnterPermission()
    {
        var attribute =
            typeof(GradeScoreController)
                .GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(attribute);

        Assert.Equal(
            GradePermissions.Enter,
            attribute!.Policy);
    }

    // TC03
    [Fact]
    public void Index_IsHttpGet()
    {
        var method = typeof(GradeScoreController)
            .GetMethod(nameof(GradeScoreController.Index))!;

        var attribute =
            method.GetCustomAttribute<HttpGetAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal(
            "Sheet/{gradeSheetId:int}",
            attribute!.Template);
    }

    // TC04
    [Fact]
    public void EditGet_UsesEntryIdRoute()
    {
        var method = typeof(GradeScoreController)
            .GetMethods()
            .Single(m =>
                m.Name == nameof(GradeScoreController.Edit)
                && m.GetParameters().Length == 2);

        var attribute =
            method.GetCustomAttribute<HttpGetAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal(
            "Edit/{id:long}",
            attribute!.Template);
    }

    // TC05
    [Fact]
    public void EditPost_UsesCorrectRoute()
    {
        var attribute = GetPostEditMethod()
            .GetCustomAttribute<HttpPostAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal("Edit/{id:long}", attribute!.Template);
    }

    // TC06
    [Fact]
    public void EditPost_RequiresAntiForgery()
    {
        Assert.NotNull(
            GetPostEditMethod()
                .GetCustomAttribute<
                    ValidateAntiForgeryTokenAttribute>());
    }

    // TC07
    [Fact]
    public void EditPost_BindsFromForm()
    {
        var parameter = GetPostEditMethod()
            .GetParameters()
            .Single(p =>
                p.ParameterType ==
                typeof(UpdateGradeEntryScoreRequest));

        Assert.NotNull(
            parameter.GetCustomAttribute<FromFormAttribute>());
    }

    // TC08
    [Fact]
    public void EditPost_DoesNotAcceptActorUserId()
    {
        var parameters =
            GetPostEditMethod().GetParameters();

        Assert.DoesNotContain(
            parameters,
            p => p.Name == "performedByUserId"
                 || p.Name == "userId");
    }

    // TC09-TC10
    [Theory]
    [InlineData(-1)]
    [InlineData(11)]
    public void Request_RejectsOutOfRangeScore(
        int score)
    {
        var request =
            new UpdateGradeEntryScoreRequest
            {
                GradeEntryId = 1,
                Score = score,
                Reason = "Score correction",
                HasExpectedSnapshot = true
            };

        var results =
            new List<ValidationResult>();

        var valid =
            Validator.TryValidateObject(
                request,
                new ValidationContext(request),
                results,
                validateAllProperties: true);

        Assert.False(valid);
        Assert.NotEmpty(results);
    }
}
