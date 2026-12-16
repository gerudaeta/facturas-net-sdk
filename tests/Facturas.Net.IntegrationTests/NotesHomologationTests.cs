using Microsoft.Extensions.DependencyInjection;

namespace Facturas.Net.IntegrationTests;

/// <summary>Notas de crédito y de débito reales contra homologación (WSFE), con el mismo emisor que la factura C de <see cref="HomologationTests"/>.</summary>
public class NotesHomologationTests
{
    private const long InvoiceAmount = 200;
    private const long NoteAmount = 100;

    [Fact]
    public async Task CreditNote_OverAnInvoiceIssuedInTheSameTest_IsAuthorized()
    {
        using var provider = HomologationFixture.Require();
        var salesPoint = HomologationFixture.RequireSalesPoint();
        var client = provider.GetRequiredService<ArcaClient>();
        var original = await IssueInvoiceAsync(client, salesPoint);

        var result = await client.IssueCreditNoteAsync(
            new CreditNoteRequest { For = [original], Mode = NoteMode.FromItems([LineItem.Plain(NoteAmount)]) },
            new IssueOptions { IdempotencyKey = NewKey() },
            TestContext.Current.CancellationToken);

        AssertAuthorized(result);
    }

    [Fact]
    public async Task DebitNote_OverAnInvoiceIssuedInTheSameTest_IsAuthorized()
    {
        using var provider = HomologationFixture.Require();
        var salesPoint = HomologationFixture.RequireSalesPoint();
        var client = provider.GetRequiredService<ArcaClient>();
        var original = await IssueInvoiceAsync(client, salesPoint);

        var result = await client.IssueDebitNoteAsync(
            new DebitNoteRequest { For = [original], Mode = NoteMode.FromItems([LineItem.Plain(NoteAmount)]) },
            new IssueOptions { IdempotencyKey = NewKey() },
            TestContext.Current.CancellationToken);

        AssertAuthorized(result);
    }

    [Fact]
    public async Task CreditNote_ByPeriod_IsAuthorized()
    {
        using var provider = HomologationFixture.Require();
        var salesPoint = HomologationFixture.RequireSalesPoint();
        var client = provider.GetRequiredService<ArcaClient>();
        // Fecha fiscal (Buenos Aires), la misma que toma el comprobante: en UTC ya es el día siguiente entre las 21 y las 24.
        var fiscalZone = TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires");
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(TimeProvider.System.GetUtcNow(), fiscalZone).DateTime);

        var result = await client.IssueCreditNoteAsync(
            new PeriodNoteRequest
            {
                Invoice = NewInvoice(salesPoint, NoteAmount),
                Period = new AssociatedPeriod(today.AddDays(-7), today),
            },
            new IssueOptions { IdempotencyKey = NewKey() },
            TestContext.Current.CancellationToken);

        AssertAuthorized(result);
    }

    private static string NewKey() => $"it-{Guid.NewGuid():N}";

    private static IssueRequest NewInvoice(int salesPoint, long amount) => new()
    {
        Issuer = IssuerCondition.Monotributo,
        SalesPoint = salesPoint,
        To = Receiver.FinalConsumer(),
        Items = [LineItem.Plain(amount)],
    };

    private static async Task<VoucherCoordinates> IssueInvoiceAsync(ArcaClient client, int salesPoint)
    {
        var issued = await client.IssueAsync(NewInvoice(salesPoint, InvoiceAmount), new IssueOptions { IdempotencyKey = NewKey() }, TestContext.Current.CancellationToken);
        return Assert.IsType<IssueResult.Authorized>(issued).Voucher.Coordinates;
    }

    private static void AssertAuthorized(IssueResult result)
    {
        var authorized = Assert.IsType<IssueResult.Authorized>(result);
        Assert.False(string.IsNullOrWhiteSpace(authorized.Voucher.Cae));
    }
}
