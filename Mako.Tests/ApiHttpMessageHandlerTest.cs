// Copyright (c) Mako.Tests.
// Licensed under the GPL-3.0 License.

using System;
using System.Threading;
using System.Threading.Tasks;
using Mako.Global.Enum;
using Mako.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Mako.Tests;

[TestClass]
[TestCategory("Integration")]
[MemberCondition(typeof(TestSettings), nameof(TestSettings.HasRefreshToken))]
public sealed class ApiHttpMessageHandlerTest
{
    [TestMethod]
    public async Task TestAppApiCooldownDoesNotDelayWebApiAsync()
    {
        var configuration = new MakoConfiguration { ApiRequestCooldown = 30_000 };
        await using var client = new MakoClient(configuration, NullLogger.Instance);
        await client.SetTokenAsync(TestSettings.RefreshToken);

        using (var appApiTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
        {
            var tags = await client.GetWorkTrendingTagsAsync(SimpleWorkType.Illustration, appApiTimeout.Token);
            Assert.IsNotEmpty(tags);
        }

        using var webApiTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var webClient = client.GetMakoHttpClient(MakoApiKind.WebApi);
        using var response = await webClient.GetAsync("/robots.txt", webApiTimeout.Token);

        Assert.IsTrue(response.IsSuccessStatusCode, $"Web API returned HTTP {(int) response.StatusCode}.");
    }
}
