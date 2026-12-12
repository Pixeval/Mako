// Copyright (c) Mako.Tests.
// Licensed under the GPL-3.0 License.

using System;
using System.Threading.Tasks;
using Mako.Global.Enum;
using Mako.Model;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Mako.Tests;

[TestClass]
[TestCategory("Integration")]
[MemberCondition(typeof(TestSettings), nameof(TestSettings.HasRefreshToken))]
public sealed class EnginesTest
{
    [TestMethod]
    [DataRow(WorkType.Illustration)]
    [DataRow(WorkType.Manga)]
    [DataRow(WorkType.Novel)]
    public async Task TestWorkRecommendedEngineAsync(WorkType type)
    {
        var engines = TestSettings.Client.WorkRecommended(
            type,
            true,
            true);
        await foreach (var work in engines)
        {
            Assert.IsInstanceOfType(work, type switch
            {
                WorkType.Illustration => typeof(Illustration),
                WorkType.Manga => typeof(Illustration),
                WorkType.Novel => typeof(Novel),
                _ => throw new ArgumentOutOfRangeException()
            });
            Assert.IsGreaterThan(0, work.Id);
            return;
        }
        Assert.Fail("No works found.");
    }
}
