using Microsoft.Extensions.DependencyInjection;

namespace Facturas.Net.IntegrationTests;

/// <summary>Emisión real por WSMTXCA contra homologación.</summary>
public class WsmtxcaHomologationTests
{
    // WSMTXCA es un servicio distinto de WSAA: el certificado de homologación tiene que estar asociado a <c>wsmtxca</c> en WSASS
    // o el login falla con "Computador no autorizado". Además, WSMTXCA solo emite clases A y B (rechaza la C), así que el emisor es
    // responsable inscripto; si el CUIT de homologación es monotributista, ARCA lo va a rechazar.
    [Fact]
    public async Task IssueInvoiceB_ThenRecoverWithSameKey_ReturnsTheSameVoucher()
    {
        using var provider = HomologationFixture.Require();
        var salesPoint = HomologationFixture.RequireSalesPoint();
        var client = provider.GetRequiredService<ArcaClient>();
        var key = $"it-{Guid.NewGuid():N}";
        var request = new IssueRequest
        {
            Issuer = IssuerCondition.RegisteredTaxpayer,
            SalesPoint = salesPoint,
            To = Receiver.FinalConsumer(),
            Items =
            [
                LineItem.GrossWithVat(12_100, VatRate.TwentyOne) with
                {
                    Description = "Integration test",
                    Quantity = 1m,
                    Unit = 7,
                    UnitPrice = 121m,
                    MatrixCode = WsmtxcaGenericCodes.MiscellaneousSales,
                    MatrixUnits = 1,
                },
            ],
        };

        var issued = await client.IssueAsync(request, new IssueOptions { IdempotencyKey = key, Service = IssuanceService.Wsmtxca }, TestContext.Current.CancellationToken);

        var authorized = Assert.IsType<IssueResult.Authorized>(issued);
        Assert.False(string.IsNullOrWhiteSpace(authorized.Voucher.Cae));

        var recovered = await client.RecoverAsync(key, cancellationToken: TestContext.Current.CancellationToken);

        var again = Assert.IsType<IssueResult.Authorized>(recovered);
        Assert.Equal(authorized.Voucher.Coordinates, again.Voucher.Coordinates);
        Assert.Equal(authorized.Voucher.Cae, again.Voucher.Cae);
    }
}
