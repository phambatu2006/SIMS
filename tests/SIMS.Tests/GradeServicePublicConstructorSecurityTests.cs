using System;
using System.Linq;
using System.Reflection;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using SIMS.Application.Interfaces;
using Xunit;

namespace SIMS.Tests;

public sealed class GradeServicePublicConstructorSecurityTests
{
    [Fact]
    public void PublicConstruction_RequiresAuthorizationDependencies()
    {
        var constructors = typeof(GradeService)
            .GetConstructors(BindingFlags.Public | BindingFlags.Instance);

        var ctor = Assert.Single(constructors);
        var parameters = ctor.GetParameters().Select(p => p.ParameterType).ToArray();

        Assert.Equal(7, parameters.Length);
        Assert.Contains(typeof(IGradeAuthorizationContextProvider), parameters);
        Assert.Contains(typeof(GradeOperationAuthorizationService), parameters);
    }

    [Fact]
    public void LegacyConstructors_AreNotPublic()
    {
        var constructors = typeof(GradeService)
            .GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance);

        foreach (var count in new[] { 3, 4, 5 })
        {
            Assert.Contains(constructors, constructor =>
                constructor.IsAssembly && constructor.GetParameters().Length == count);
        }
    }
}
