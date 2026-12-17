using Facturas.Net.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

// Todas las clases emiten en el mismo punto de venta real, cada una con su store: en paralelo se sacarían el número entre ellas.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace Facturas.Net.IntegrationTests;

/// <summary>
/// Puerta de entrada de los tests contra homologación: solo corren con <c>ARCA_INTEGRATION=1</c>, las credenciales presentes y
/// <c>ARCA_ENVIRONMENT=test</c>. Nunca contra producción.
/// </summary>
internal static class HomologationFixture
{
    // Solo de los tests: el punto de venta de homologación no es parte de la configuración del SDK.
    internal const string SalesPointVariable = "ARCA_SALES_POINT";
    // Solo de los tests: el punto de venta de exportación (WSFEX) es distinto del de WSFE.
    internal const string ExportSalesPointVariable = "ARCA_EXPORT_SALES_POINT";
    // Solo de los tests: CUIT de un receptor responsable inscripto para las facturas A y FCE.
    internal const string ReceiverTaxIdVariable = "ARCA_RECEIVER_TAX_ID";
    // Solo de los tests: CBU de 22 dígitos para la FCE. Es un dato financiero: nunca va a un archivo ni a un log.
    internal const string FceCbuVariable = "ARCA_FCE_CBU";
    private const string IntegrationVariable = "ARCA_INTEGRATION";
    private const string Enabled = "1";
    private const string TestEnvironment = "test";

    /// <summary>Una sola caché para toda la corrida: WSAA rechaza un segundo login del mismo certificado y servicio por unos minutos.</summary>
    internal static readonly InMemoryTokenCache TokenCache = new();

    internal static ServiceProvider Require()
    {
        Assert.SkipUnless(Get(IntegrationVariable) == Enabled, $"Set {IntegrationVariable}=1 to run.");
        foreach (var name in new[] { ArcaEnvironmentVariables.TaxId, ArcaEnvironmentVariables.CertificatePem, ArcaEnvironmentVariables.PrivateKeyPem })
        {
            Assert.SkipUnless(!string.IsNullOrWhiteSpace(Get(name)), $"Set {name} to run against homologacion.");
        }

        Assert.SkipUnless(
            string.Equals(Get(ArcaEnvironmentVariables.Environment), TestEnvironment, StringComparison.OrdinalIgnoreCase),
            $"Set {ArcaEnvironmentVariables.Environment}={TestEnvironment}: these tests never run against production.");

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddEnvironmentVariables().Build());
        services.AddSingleton<IIdempotencyStore, InMemoryIdempotencyStore>();
        services.AddSingleton<ITokenCache>(TokenCache);
        services.AddArcaClient();
        return services.BuildServiceProvider();
    }

    internal static int RequireSalesPoint()
    {
        Assert.SkipUnless(int.TryParse(Get(SalesPointVariable), out _), $"Set {SalesPointVariable} (a homologacion sales point) to run.");
        return int.Parse(Get(SalesPointVariable)!, System.Globalization.CultureInfo.InvariantCulture);
    }

    internal static int RequireExportSalesPoint()
    {
        Assert.SkipUnless(int.TryParse(Get(ExportSalesPointVariable), out _), $"Set {ExportSalesPointVariable} (a homologacion export sales point) to run.");
        return int.Parse(Get(ExportSalesPointVariable)!, System.Globalization.CultureInfo.InvariantCulture);
    }

    internal static long RequireReceiverTaxId()
    {
        Assert.SkipUnless(long.TryParse(Get(ReceiverTaxIdVariable), out _), $"Set {ReceiverTaxIdVariable} (a registered-taxpayer CUIT) to run.");
        return long.Parse(Get(ReceiverTaxIdVariable)!, System.Globalization.CultureInfo.InvariantCulture);
    }

    internal static string RequireFceCbu()
    {
        var cbu = Get(FceCbuVariable);
        Assert.SkipWhen(string.IsNullOrWhiteSpace(cbu), $"Set {FceCbuVariable} (a 22-digit CBU) to run.");
        return cbu;
    }

    private static string? Get(string name) => Environment.GetEnvironmentVariable(name);
}
