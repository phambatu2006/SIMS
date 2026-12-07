
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces.Services;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeControllerReadTests
{
    public class TestProxy : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object?> Handler { get; set; } =
            (_, _) => throw new InvalidOperationException(
                "Proxy not configured.");

        protected override object? Invoke(
            MethodInfo? method,
            object?[]? args)
        {
            return Handler(
                method ?? throw new InvalidOperationException(),
                args);
        }
    }

    private static GradeController CreateController(
        Func<MethodInfo, object?[]?, object?> handler)
    {
        var service =
            DispatchProxy.Create<IGradeService, TestProxy>();

        ((TestProxy)(object)service).Handler = handler;

        return new GradeController(service);
    }

    // ==========================================
    // TC01-TC02: HTTP AUTHORIZATION POLICY
    // ==========================================

    [Theory]
    [InlineData(nameof(GradeController.Index))]
    [InlineData(nameof(GradeController.Details))]
    public void ReadActions_RequireGradeViewPolicy(
        string actionName)
    {
        var action =
            typeof(GradeController).GetMethod(actionName)!;

        var authorize =
            action.GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(authorize);
        Assert.Equal(
            GradePermissions.View,
            authorize!.Policy);

        Assert.NotNull(
            action.GetCustomAttribute<HttpGetAttribute>());
    }

    // ==========================================
    // TC03: INDEX SUCCESS
    // ==========================================

    [Fact]
    public async Task Index_ReturnsFilteredSheetsFromService()
    {
        IReadOnlyList<GradeSheetDto> sheets = new[]
        {
            new GradeSheetDto
            {
                GradeSheetId = 1,
                SectionId = 7,
                Status = "Draft"
            }
        };

        var controller = CreateController((method, _) =>
        {
            Assert.Equal(
                "GetAllSheetsAsync",
                method.Name);

            return Task.FromResult(sheets);
        });

        var result =
            await controller.Index(CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);

        Assert.Same(sheets, view.Model);
    }

    // ==========================================
    // TC04: INDEX DENIED
    // ==========================================

    [Fact]
    public async Task Index_DeniedByService_ReturnsForbid()
    {
        var controller = CreateController((method, _) =>
            Task.FromException<IReadOnlyList<GradeSheetDto>>(
                new UnauthorizedAccessException()));

        Assert.IsType<ForbidResult>(
            await controller.Index(CancellationToken.None));
    }

    // ==========================================
    // TC05-TC06: INVALID DETAILS ID
    // ==========================================

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Details_InvalidId_ReturnsBadRequest(
        int id)
    {
        var controller = CreateController((_, _) =>
            throw new InvalidOperationException(
                "Service must not be called."));

        Assert.IsType<BadRequestResult>(
            await controller.Details(
                id,
                CancellationToken.None));
    }

    // ==========================================
    // TC07: UNKNOWN SHEET
    // ==========================================

    [Fact]
    public async Task Details_UnknownSheet_ReturnsNotFoundWithoutLoadingEntries()
    {
        var controller = CreateController((method, _) =>
        {
            Assert.Equal(
                "GetSheetByIdAsync",
                method.Name);

            return Task.FromResult<GradeSheetDto?>(null);
        });

        Assert.IsType<NotFoundResult>(
            await controller.Details(
                100,
                CancellationToken.None));
    }

    // ==========================================
    // TC08: DETAILS SUCCESS
    // ==========================================

    [Fact]
    public async Task Details_ValidSheet_ReturnsSheetAndEntries()
    {
        var sheet = new GradeSheetDto
        {
            GradeSheetId = 100,
            Status = "Draft"
        };

        IReadOnlyList<GradeEntryDto> entries = new[]
        {
            new GradeEntryDto
            {
                GradeEntryId = 3,
                GradeSheetId = 100
            }
        };

        var calls = new List<string>();

        var controller = CreateController((method, args) =>
        {
            calls.Add(method.Name);

            if (method.Name == "GetSheetByIdAsync")
            {
                Assert.Equal(100, (int)args![0]!);

                return Task.FromResult<GradeSheetDto?>(sheet);
            }

            if (method.Name == "GetEntriesBySheetIdAsync")
            {
                Assert.Equal(100, (int)args![0]!);

                return Task.FromResult(entries);
            }

            throw new InvalidOperationException(method.Name);
        });

        var result =
            await controller.Details(
                100,
                CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);

        Assert.Same(sheet, view.Model);
        Assert.Same(entries, controller.ViewBag.Entries);

        Assert.Equal(
            new[]
            {
                "GetSheetByIdAsync",
                "GetEntriesBySheetIdAsync"
            },
            calls);
    }

    // ==========================================
    // TC09: DENIED SHEET
    // ==========================================

    [Fact]
    public async Task Details_DeniedSheet_DoesNotLoadEntries()
    {
        var controller = CreateController((method, _) =>
        {
            Assert.Equal(
                "GetSheetByIdAsync",
                method.Name);

            return Task.FromException<GradeSheetDto?>(
                new UnauthorizedAccessException());
        });

        Assert.IsType<ForbidResult>(
            await controller.Details(
                100,
                CancellationToken.None));
    }

    // ==========================================
    // TC10: DENIED ENTRIES
    // ==========================================

    [Fact]
    public async Task Details_DeniedEntries_ReturnsForbid()
    {
        var controller = CreateController((method, _) =>
        {
            if (method.Name == "GetSheetByIdAsync")
            {
                return Task.FromResult<GradeSheetDto?>(
                    new GradeSheetDto
                    {
                        GradeSheetId = 100
                    });
            }

            if (method.Name == "GetEntriesBySheetIdAsync")
            {
                return Task.FromException<
                    IReadOnlyList<GradeEntryDto>>(
                    new UnauthorizedAccessException());
            }

            throw new InvalidOperationException(method.Name);
        });

        Assert.IsType<ForbidResult>(
            await controller.Details(
                100,
                CancellationToken.None));
    }
}
