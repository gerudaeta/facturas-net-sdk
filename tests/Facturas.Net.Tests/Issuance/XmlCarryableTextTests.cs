using AwesomeAssertions;
using Facturas.Net.Internal;
using Facturas.Net.Tests.Support;

namespace Facturas.Net.Tests.Issuance;

/// <summary>El texto libre que XML no puede llevar (controles, sustitutos sueltos) se rechaza antes de leer o reservar un número.</summary>
public sealed class XmlCarryableTextTests
{
    private const string Cbu = "1234567890123456789012";
    private const string Expected = "text without control characters or unpaired surrogates";
    private static readonly string _lone = "Caf" + '\uD800' + "e";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static void Rejects(Action act, string field)
    {
        var error = act.Should().Throw<ArcaValidationException>().Which;
        (error.Code, error.Field, error.Expected).Should().Be((ArcaValidationCodes.InvalidValue, field, Expected));
    }

    [Theory]
    [InlineData("Caf\u000Be")]
    [InlineData("a\u0000b")]
    [InlineData("a\u001Fb")]
    [InlineData("a\uFFFEb")]
    public async Task Mtxca_KeyedSaleWithAControlCharacter_ThrowsBeforeReservingANumber(string description)
    {
        using var f = new MtxcaFixture();

        var act = () => f.Client.IssueAsync(MtxcaFixture.Invoice(description), MtxcaFixture.Keyed("k1"), Ct);

        var error = (await act.Should().ThrowAsync<ArcaValidationException>()).Which;
        (error.Code, error.Field, error.Expected).Should().Be((ArcaValidationCodes.InvalidValue, "items[0].description", Expected));
        f.Arca.TotalCalls.Should().Be(0);
        (await f.Store!.GetAsync(MtxcaFixture.AttemptKey("k1"), Ct)).Should().BeNull();
        (await f.Store.GetAsync(MtxcaFixture.SequenceKey(), Ct)).Should().BeNull();
    }

    [Fact]
    public async Task Mtxca_KeyedSaleWithAnUnpairedSurrogate_ThrowsBeforeReservingANumber()
    {
        using var f = new MtxcaFixture();

        var act = () => f.Client.IssueAsync(MtxcaFixture.Invoice(_lone), MtxcaFixture.Keyed("k1"), Ct);

        (await act.Should().ThrowAsync<ArcaValidationException>()).Which.Field.Should().Be("items[0].description");
        f.Arca.TotalCalls.Should().Be(0);
        (await f.Store!.GetAsync(MtxcaFixture.AttemptKey("k1"), Ct)).Should().BeNull();
    }

    [Fact]
    public void Mtxca_CodeAndMatrixCode_AreChecked()
    {
        using var f = new MtxcaFixture();
        var item = MtxcaFixture.Invoice().Items![0];

        Rejects(() => f.Client.Preview(MtxcaFixture.Invoice() with { Items = [item with { Code = "a\u000Bb" }] }, IssuanceService.Wsmtxca), "items[0].code");
        Rejects(() => f.Client.Preview(MtxcaFixture.Invoice() with { Items = [item with { MatrixCode = "a\u000Bb" }] }, IssuanceService.Wsmtxca), "items[0].matrixCode");
    }

    [Fact]
    public void Wsfe_TributeDescription_IsChecked()
    {
        using var f = new IssueFixture();
        var request = IssueFixture.Request() with { Taxes = [new Tribute(99, 10_000, 1m, 100) { Description = _lone }] };

        Rejects(() => f.Client.Preview(request), "taxes.description");
    }

    [Fact]
    public void Wsfe_OptionalFieldValue_IsChecked()
    {
        using var f = new IssueFixture();
        var request = IssueFixture.Request() with { OptionalFields = [new WsfeOptionalField("5", "a\u000Bb")] };

        Rejects(() => f.Client.Preview(request), "optionalFields.value");
    }

    [Fact]
    public void Fce_Reference_IsChecked()
    {
        using var f = new IssueFixture();
        var request = IssueFixture.Request() with
        {
            Issuer = IssuerCondition.RegisteredTaxpayer,
            Family = InvoiceFamily.Fce,
            To = Receiver.Registered(RegisteredCondition.RegisteredTaxpayer, 20_123_456_789),
            Items = [LineItem.NetWithVat(10_000, VatRate.TwentyOne)],
            DueDate = new DateOnly(2026, 3, 30),
            Fce = new FceOptions { Cbu = Cbu, Reference = "a\u000Bb" },
        };

        Rejects(() => f.Client.Preview(request), "fce.reference");
    }

    [Fact]
    public void Export_TextFields_AreChecked()
    {
        using var f = new WsfexFixture();
        var item = WsfexFixture.Services().Items![0];

        Rejects(() => f.Client.Preview(WsfexFixture.Services() with { PaymentTerms = "a\u000Bb" }), "paymentTerms");
        Rejects(() => f.Client.Preview(WsfexFixture.Services() with { Items = [item with { Description = _lone }] }), "items[0].description");
        Rejects(() => f.Client.Preview(WsfexFixture.Services() with { Items = [item with { Code = "a\u000Bb" }] }), "items[0].code");
        Rejects(() => f.Client.Preview(WsfexFixture.Services() with { Observations = "a\u000Bb" }), "observations");
    }

    [Fact]
    public void NewlinesTabsAccentsAndEmoji_AreAccepted()
    {
        using var f = new MtxcaFixture();
        const string text = "Café \U0001F600\r\n\tlínea";

        var preview = f.Client.Preview(MtxcaFixture.Invoice(text), IssuanceService.Wsmtxca);

        preview.WsmtxcaRequest!.Items[0].Description.Should().Be(text);
        var tribute = IssueFixture.Request() with { Taxes = [new Tribute(99, 10_000, 1m, 100) { Description = text }], OptionalFields = [new WsfeOptionalField("5", text)] };
        using var w = new IssueFixture();
        w.Client.Invoking(c => c.Preview(tribute)).Should().NotThrow();
    }
}
