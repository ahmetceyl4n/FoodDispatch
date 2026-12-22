using System.Net;
using FluentAssertions;
using Xunit;

namespace Ordering.IntegrationTests;

// İskeletin ayakta olduğunu ve varsayılan olarak token istediğini doğrular.
// Sipariş endpoint'leri gelince bu testler gerçek senaryolarla genişleyecek.
[Collection(OrderingApiTestGroup.Name)]
public sealed class SkeletonTests(OrderingApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_endpoints_need_no_token(string path)
    {
        using var client = factory.CreateClient();

        (await client.GetAsync(path, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Everything_else_needs_a_token()
    {
        // Fallback policy (ADR-0015): AllowAnonymous demeyen her istek token ister, endpoint'i olmasa bile.
        using var client = factory.CreateClient();

        (await client.GetAsync("/orders", Ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
