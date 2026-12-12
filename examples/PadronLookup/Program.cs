// Consultas al padrón de ARCA. Modos:
//   dotnet run -- <CUIT>              constancia de inscripción (A5), el modo por defecto
//   dotnet run -- <CUIT> a4           datos fiscales completos (A4)
//   dotnet run -- <CUIT> a10          resumen (A10)
//   dotnet run -- dni <número>        CUITs de un documento (A13)
//   dotnet run -- a100 <colección>    tabla de parámetros, por ejemplo SUPA.E_PROVINCIA (A100)
// Variables de entorno: ARCA_TAX_ID, ARCA_ENVIRONMENT=test, ARCA_CERTIFICATE_PEM y ARCA_PRIVATE_KEY_PEM.
// El certificado debe estar asociado en ARCA a cada servicio de padrón que uses: ws_sr_constancia_inscripcion (A5),
// ws_sr_padron_a4, ws_sr_padron_a10, ws_sr_padron_a13 y ws_sr_padron_a100.
using System.Globalization;
using Facturas.Net;
using Microsoft.Extensions.DependencyInjection;

const string Usage = """
    Uso:
      dotnet run -- <CUIT> [a5|a4|a10]   consulta un contribuyente (A5 por defecto)
      dotnet run -- dni <número>         CUITs asociados a un documento (A13)
      dotnet run -- a100 <colección>     parámetros de una colección (A100), por ejemplo SUPA.E_PROVINCIA
    """;

// Se valida el comando antes de leer las credenciales: con argumentos incorrectos solo se muestra el uso.
var mode = args switch
{
    [var id] when long.TryParse(id, CultureInfo.InvariantCulture, out _) => "a5",
    [var id, var m and ("a5" or "a4" or "a10")] when long.TryParse(id, CultureInfo.InvariantCulture, out _) => m,
    ["dni", var n] when long.TryParse(n, CultureInfo.InvariantCulture, out _) => "dni",
    ["a100", _] => "a100",
    _ => null,
};
if (mode is null)
{
    Console.WriteLine(Usage);
    return;
}

ArcaOptions options;
try
{
    options = ArcaOptions.FromEnvironment();
}
catch (ArcaConfigurationException ex)
{
    // Falta o es inválida alguna variable ARCA_*: se explica sin stack trace.
    Console.Error.WriteLine($"Configuración incompleta: {ex.Message}");
    Console.Error.WriteLine("Definí ARCA_ENVIRONMENT, ARCA_TAX_ID, ARCA_CERTIFICATE_PEM y ARCA_PRIVATE_KEY_PEM (ver examples/README.md).");
    Environment.ExitCode = 1;
    return;
}

var http = new ServiceCollection().AddHttpClient().BuildServiceProvider().GetRequiredService<IHttpClientFactory>();
var padron = new ArcaClient(http, options).Padron;
var number = mode is "a100" ? 0 : long.Parse(args[mode is "dni" ? 1 : 0], CultureInfo.InvariantCulture);

try
{
    switch (mode)
    {
        case "a5":
            var taxpayer = await padron.GetTaxpayerDetailsAsync(number);
            if (taxpayer is null) { NotFound(); break; }
            Console.WriteLine($"{taxpayer.TaxId}: {taxpayer.Name} ({taxpayer.PersonType})");
            Console.WriteLine($"Condición frente al IVA: {taxpayer.Condition?.ToString() ?? "indeterminada"}");
            // Con la condición determinada, el receptor queda listo para IssueAsync.
            Console.WriteLine($"Receptor para facturar: {taxpayer.ToReceiver()?.Condition.ToString() ?? "no disponible"}");
            break;

        case "a4":
            var record = await padron.GetTaxpayerRecordAsync(number);
            if (record is null) { NotFound(); break; }
            Console.WriteLine($"{record.TaxId}: {record.BusinessName ?? $"{record.LastName} {record.FirstName}"} ({record.PersonType}, clave {record.KeyState})");
            Console.WriteLine("Impuestos:");
            foreach (var t in record.Taxes) Console.WriteLine($"  {t.Id} {t.Description}: {t.State}");
            Console.WriteLine("Regímenes:");
            foreach (var r in record.Regimes) Console.WriteLine($"  {r.Id} {r.Description}: {r.State}");
            Console.WriteLine("Actividades:");
            foreach (var a in record.Activities.OrderBy(a => a.Order)) Console.WriteLine($"  {a.Id} {a.Description}");
            var fiscal = record.Addresses.FirstOrDefault(a => a.Type == "FISCAL");
            Console.WriteLine($"Domicilio fiscal: {(fiscal is null ? "no informado" : $"{fiscal.Street}, {fiscal.City} ({fiscal.PostalCode}), {fiscal.Province}")}");
            break;

        case "a10":
            var summary = await padron.GetTaxpayerSummaryAsync(number);
            if (summary is null) { NotFound(); break; }
            Console.WriteLine($"{summary.TaxId}: {summary.BusinessName ?? $"{summary.LastName} {summary.FirstName}"} ({summary.PersonType}, clave {summary.KeyState})");
            Console.WriteLine($"Actividad principal: {summary.MainActivityId} {summary.MainActivityDescription}");
            foreach (var a in summary.Addresses) Console.WriteLine($"Domicilio {a.Type}: {a.Street}, {a.City} ({a.PostalCode}), {a.Province}");
            break;

        case "dni":
            var lookup = await padron.GetTaxIdByDocumentAsync(number);
            if (lookup is null || lookup.TaxIds.Count == 0) { NotFound(); break; }
            Console.WriteLine(string.Join(Environment.NewLine, lookup.TaxIds));
            break;

        case "a100":
            var collection = await padron.GetParameterCollectionAsync(args[1]);
            if (collection.Parameters.Count == 0) { NotFound(); break; }
            Console.WriteLine($"{collection.Name}: {collection.Parameters.Count} parámetros");
            foreach (var p in collection.Parameters)
            {
                var attributes = string.Join(", ", p.Attributes.Select(x => $"{x.Name}={x.Value}"));
                Console.WriteLine($"  {p.Id}: {p.Description}{(attributes.Length > 0 ? $" [{attributes}]" : "")}");
            }
            break;
    }
}
catch (ArcaAuthenticationException ex) when (ex.Reason is ArcaAuthenticationReason.UnauthorizedComputer)
{
    // WSAA no emite el ticket: el certificado no está asociado a ese servicio de padrón.
    var wsaaService = ex.Service switch
    {
        ArcaService.PadronA4 => "ws_sr_padron_a4",
        ArcaService.PadronA10 => "ws_sr_padron_a10",
        ArcaService.PadronA13 => "ws_sr_padron_a13",
        ArcaService.PadronA100 => "ws_sr_padron_a100",
        _ => "ws_sr_constancia_inscripcion",
    };
    Console.Error.WriteLine($"El certificado no está autorizado para {wsaaService}: asocialo a ese servicio en WSASS (homologación) o en el Administrador de Relaciones (producción).");
    Environment.ExitCode = 1;
}
catch (ArcaConfigurationException ex)
{
    // Típico al correr el ejemplo dos veces seguidas: el ticket vive en memoria y WSAA no da otro por unos minutos.
    Console.Error.WriteLine($"{ex.Message}\nEste ejemplo no guarda el ticket entre ejecuciones: esperá unos minutos y volvé a probar.");
    Environment.ExitCode = 1;
}

static void NotFound() => Console.WriteLine("No existe: ARCA no tiene datos para esa consulta.");
