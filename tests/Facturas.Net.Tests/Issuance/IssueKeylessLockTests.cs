using AwesomeAssertions;
using Facturas.Net.Tests.Support;

namespace Facturas.Net.Tests.Issuance;

/// <summary>Emitir sin clave toma el mismo lock de numeración que con clave: dos ventas simultáneas nunca leen el mismo número.</summary>
public sealed class IssueKeylessLockTests : IDisposable
{
    // El 77 lo consume el calentamiento (login y JIT), para que las dos ventas del test lleguen a la lectura casi a la vez.
    private const int First = 78;

    private IssueFixture _f = new(withStore: false);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _f.Dispose();

    // Las dos primeras lecturas de FECompUltimoAutorizado forman una barrera: ninguna responde hasta que llegan las dos. Con el lock la segunda lectura nunca
    // llega mientras la primera lo sostiene, así que la espera tiene un tope y la prueba no se cuelga.
    private static void GateReads(FakeArca arca)
    {
        var arrived = 0;
        var both = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        for (var i = 0; i < 2; i++)
        {
            arca.Once(FakeArca.LastAuthorized, async _ =>
            {
                if (Interlocked.Increment(ref arrived) == 2)
                {
                    both.SetResult();
                }

                await Task.WhenAny(both.Task, Task.Delay(400, Ct));
                return null;
            });
        }
    }

    private static async Task WarmUpAsync(IssueFixture f) =>
        (await f.Client.IssueAsync(IssueFixture.Request(), cancellationToken: Ct)).Should().BeOfType<IssueResult.Authorized>();

    private static IReadOnlyList<long> Numbers(IEnumerable<IssueResult> results) =>
        [.. results.Select(r => r.Should().BeOfType<IssueResult.Authorized>().Which.Voucher.Coordinates.Number).Order()];

    [Fact]
    public async Task TwoIdenticalKeylessSales_WhoseSecondAuthorizationTimesOut_GetDifferentNumbers()
    {
        await WarmUpAsync(_f);
        GateReads(_f.Arca);
        var authorizations = 0;
        for (var i = 0; i < 2; i++)
        {
            // La segunda autorización del mismo número se pierde: sin lock, la consulta posterior encuentra el comprobante de la otra venta.
            _f.Arca.Once(FakeArca.Authorize, body =>
            {
                var number = body.Descendants().First(e => e.Name.LocalName == "CbteDesde").Value;
                if (number == First.ToString(System.Globalization.CultureInfo.InvariantCulture) && Interlocked.Increment(ref authorizations) == 2)
                {
                    throw new TaskCanceledException("timeout");
                }

                return Task.FromResult<HttpResponseMessage?>(null);
            });
        }

        var results = await Task.WhenAll(
            _f.Client.IssueAsync(IssueFixture.Request(), cancellationToken: Ct),
            _f.Client.IssueAsync(IssueFixture.Request(), cancellationToken: Ct));

        Numbers(results).Should().Equal(First, First + 1);
    }

    [Fact]
    public async Task TwoKeylessSalesWithDifferentAmounts_AreBothAuthorizedWithConsecutiveNumbers()
    {
        await WarmUpAsync(_f);
        GateReads(_f.Arca);

        var results = await Task.WhenAll(
            _f.Client.IssueAsync(IssueFixture.Request(10_000), cancellationToken: Ct),
            _f.Client.IssueAsync(IssueFixture.Request(20_000), cancellationToken: Ct));

        Numbers(results).Should().Equal(First, First + 1);
    }

    [Fact]
    public async Task TwoClientsOfTheSameProcessWithoutStore_AreSerialized()
    {
        await WarmUpAsync(_f);
        GateReads(_f.Arca);

        var results = await Task.WhenAll(
            _f.Client.IssueAsync(IssueFixture.Request(10_000), cancellationToken: Ct),
            _f.Peer().IssueAsync(IssueFixture.Request(20_000), cancellationToken: Ct));

        Numbers(results).Should().Equal(First, First + 1);
    }

    [Fact]
    public async Task AKeylessAndAKeyedSaleAtOnce_OnAClientWithAStore_AreSerialized()
    {
        _f.Dispose();
        _f = new IssueFixture();
        await WarmUpAsync(_f);
        GateReads(_f.Arca);

        var results = await Task.WhenAll(
            _f.Client.IssueAsync(IssueFixture.Request(10_000), cancellationToken: Ct),
            _f.Client.IssueAsync(IssueFixture.Request(20_000), new IssueOptions { IdempotencyKey = "sale-1" }, Ct));

        Numbers(results).Should().Equal(First, First + 1);
    }
}
