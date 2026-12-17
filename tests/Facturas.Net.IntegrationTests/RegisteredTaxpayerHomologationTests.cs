using Microsoft.Extensions.DependencyInjection;

namespace Facturas.Net.IntegrationTests;

/// <summary>
/// Emisión real de clase A por WSFE contra homologación: factura A común y FCE MiPyME A. El emisor es responsable inscripto y el
/// receptor es el CUIT de <c>ARCA_RECEIVER_TAX_ID</c>; la FCE además exige <c>ARCA_FCE_CBU</c>.
/// </summary>
public class RegisteredTaxpayerHomologationTests
{
    private const int FceDueDays = 30;

    [Fact]
    public async Task IssueInvoiceA_ThenRecoverWithSameKey_ReturnsTheSameVoucher()
    {
        using var provider = HomologationFixture.Require();
        var salesPoint = HomologationFixture.RequireSalesPoint();
        var receiver = HomologationFixture.RequireReceiverTaxId();
        var request = new IssueRequest
        {
            Issuer = IssuerCondition.RegisteredTaxpayer,
            SalesPoint = salesPoint,
            To = Receiver.Registered(RegisteredCondition.RegisteredTaxpayer, receiver),
            Items = [LineItem.NetWithVat(10_000, VatRate.TwentyOne)],
        };

        await IssueAndRecoverAsync(provider, request, VoucherType.InvoiceA);
    }

    [Fact]
    public async Task IssueFceInvoiceA_ThenRecoverWithSameKey_ReturnsTheSameVoucher()
    {
        using var provider = HomologationFixture.Require();
        var salesPoint = HomologationFixture.RequireSalesPoint();
        var receiver = HomologationFixture.RequireReceiverTaxId();
        var cbu = HomologationFixture.RequireFceCbu();
        var request = new IssueRequest
        {
            Issuer = IssuerCondition.RegisteredTaxpayer,
            SalesPoint = salesPoint,
            To = Receiver.Registered(RegisteredCondition.RegisteredTaxpayer, receiver),
            Family = InvoiceFamily.Fce,
            Items = [LineItem.NetWithVat(500_000, VatRate.TwentyOne)],
            DueDate = FiscalToday().AddDays(FceDueDays),
            Fce = new FceOptions { Cbu = cbu, Transfer = FceTransfer.Sca },
        };

        await IssueAndRecoverAsync(provider, request, VoucherType.FceInvoiceA);
    }

    private static async Task IssueAndRecoverAsync(ServiceProvider provider, IssueRequest request, VoucherType expectedType)
    {
        var client = provider.GetRequiredService<ArcaClient>();
        var key = $"it-{Guid.NewGuid():N}";

        var issued = await client.IssueAsync(request, new IssueOptions { IdempotencyKey = key }, TestContext.Current.CancellationToken);

        var authorized = Assert.IsType<IssueResult.Authorized>(issued);
        Assert.Equal(expectedType, authorized.Voucher.Coordinates.VoucherType);
        Assert.False(string.IsNullOrWhiteSpace(authorized.Voucher.Cae));

        var recovered = await client.RecoverAsync(key, cancellationToken: TestContext.Current.CancellationToken);

        var again = Assert.IsType<IssueResult.Authorized>(recovered);
        Assert.Equal(authorized.Voucher.Coordinates, again.Voucher.Coordinates);
        Assert.Equal(authorized.Voucher.Cae, again.Voucher.Cae);
    }

    // La fecha fiscal es la de Buenos Aires: entre las 21:00 y las 24:00 locales, en UTC ya es el día siguiente.
    private static DateOnly FiscalToday()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires");
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(TimeProvider.System.GetUtcNow(), zone).Date);
    }
}
