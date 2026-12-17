using AwesomeAssertions;
using Facturas.Net.Tests.Support;

namespace Facturas.Net.Tests.Wsaa;

/// <summary>El caché de tickets por defecto lo comparten los clientes del proceso con el mismo certificado y la misma clave privada.</summary>
public sealed class DefaultTicketCacheTests : IDisposable
{
    private readonly FakeArca _arca = new();
    private readonly FakeHttpClientFactory _http;
    private readonly TestCertificate _certificate = new();

    public DefaultTicketCacheTests() => _http = new FakeHttpClientFactory(_arca);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _http.Dispose();
        _arca.Dispose();
        _certificate.Dispose();
    }

    private ArcaClient Client(string? privateKeyPem = null, ITokenCache? cache = null) =>
        new(
            _http,
            new ArcaOptions
            {
                TaxId = IssueFixture.TaxId,
                Environment = ArcaEnvironment.Test,
                CertificatePem = _certificate.CertificatePem,
                PrivateKeyPem = privateKeyPem ?? _certificate.PrivateKeyPem,
            },
            tokenCache: cache);

    private static Task<long> UseTicketAsync(ArcaClient client) => client.Wsfe.GetNextVoucherNumberAsync(1, IssueFixture.InvoiceC, cancellationToken: Ct);

    [Fact]
    public async Task TwoClientsWithoutATokenCache_LogInOnce()
    {
        await UseTicketAsync(Client());
        await UseTicketAsync(Client());

        _arca.LoginCount.Should().Be(1);
    }

    [Fact]
    public async Task TheSameCertificateWithAnotherPrivateKey_DoesNotGetTheCachedTicket()
    {
        await UseTicketAsync(Client());
        using var other = new TestCertificate();

        var act = () => UseTicketAsync(Client(other.PrivateKeyPem));

        await act.Should().ThrowAsync<ArcaConfigurationException>();
        _arca.LoginCount.Should().Be(1);
    }

    [Fact]
    public async Task TwoClientsWithTheirOwnCaches_LogInSeparately()
    {
        await UseTicketAsync(Client(cache: new InMemoryTokenCache()));
        await UseTicketAsync(Client(cache: new InMemoryTokenCache()));

        _arca.LoginCount.Should().Be(2);
    }
}
