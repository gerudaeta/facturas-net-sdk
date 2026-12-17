# Facturas.Net

[![NuGet](https://img.shields.io/nuget/v/Facturas.Net?label=NuGet&logo=nuget)](https://www.nuget.org/packages/Facturas.Net)
[![Descargas](https://img.shields.io/nuget/dt/Facturas.Net?label=descargas)](https://www.nuget.org/packages/Facturas.Net)
[![CI](https://github.com/gerudaeta/facturas-net-sdk/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/gerudaeta/facturas-net-sdk/actions/workflows/ci.yml)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![Licencia](https://img.shields.io/github/license/gerudaeta/facturas-net-sdk?label=licencia)](https://github.com/gerudaeta/facturas-net-sdk/blob/main/LICENSE)

**[Sitio y documentación](https://facturas-net-landing.vercel.app)** · **[NuGet](https://www.nuget.org/packages/Facturas.Net)** · **[Cambios](https://github.com/gerudaeta/facturas-net-sdk/blob/main/CHANGELOG.md)** · **[Releases](https://github.com/gerudaeta/facturas-net-sdk/releases)**

SDK de .NET 10 para facturación electrónica de ARCA (ex AFIP): autenticación WSAA, WSFEv1, WSMTXCA, WSFEX (facturas y notas de exportación), padrón A4, A5, A10, A13 y A100, notas de crédito y de débito (también por período), tributos, FCE MiPyME, código QR y una CLI de puesta en marcha.

> **Aviso:** este proyecto **no es oficial** y no está afiliado, respaldado ni patrocinado por ARCA. Licenciado bajo Apache-2.0: ver `LICENSE` y `NOTICE`.

## Estado

La versión publicada es la que muestra el badge de NuGet (hoy, 1.0.1). Es estable desde la 1.0.0: el proyecto sigue el versionado semántico, así que un cambio incompatible en la API pública solo sale en una nueva versión mayor y se marca en el [CHANGELOG](https://github.com/gerudaeta/facturas-net-sdk/blob/main/CHANGELOG.md). El badge de CI muestra el último build de `main`, que compila y prueba en Linux, Windows y macOS.

Probado contra la homologación de ARCA:

| Servicio | Qué se verificó |
| --- | --- |
| WSAA | Login con firma CMS SHA-256 |
| WSFEv1 | Facturas A y C, FCE MiPyME A, notas de crédito y de débito, y nota de crédito por período |
| WSMTXCA | Factura B con detalle de ítems |
| WSFEX | Factura E de servicios, nota de débito E y nota de crédito E parcial |
| Padrón | Tablas de parámetros (A100) |
| TLS | Conexión a homologación y producción desde macOS y Linux (OpenSSL 3), sin TLS legacy |

En producción, WSAA aceptó un login firmado con SHA-256.

## Instalación

| Paquete | NuGet | Uso |
| --- | --- | --- |
| `Facturas.Net` | [![NuGet](https://img.shields.io/nuget/v/Facturas.Net?label=)](https://www.nuget.org/packages/Facturas.Net) | El núcleo: cliente, dominio, cálculo y servicios de ARCA |
| `Facturas.Net.Extensions.DependencyInjection` | [![NuGet](https://img.shields.io/nuget/v/Facturas.Net.Extensions.DependencyInjection?label=)](https://www.nuget.org/packages/Facturas.Net.Extensions.DependencyInjection) | Registro con `AddArcaClient()` |
| `Facturas.Net.Cli` | [![NuGet](https://img.shields.io/nuget/v/Facturas.Net.Cli?label=)](https://www.nuget.org/packages/Facturas.Net.Cli) | Herramienta global `facturas-net` |

```bash
dotnet add package Facturas.Net
dotnet add package Facturas.Net.Extensions.DependencyInjection   # opcional: registro en Microsoft.Extensions.DependencyInjection
dotnet tool install --global Facturas.Net.Cli                    # opcional: comando facturas-net
```

## Inicio rápido

La configuración sale de las variables `ARCA_TAX_ID`, `ARCA_ENVIRONMENT` (`test` o `production`), `ARCA_CERTIFICATE_PEM` y `ARCA_PRIVATE_KEY_PEM`.

```csharp
using Facturas.Net;
using Microsoft.Extensions.DependencyInjection;

var http = new ServiceCollection().AddHttpClient().BuildServiceProvider().GetRequiredService<IHttpClientFactory>();
var client = new ArcaClient(http, ArcaOptions.FromEnvironment());

var result = await client.IssueAsync(new IssueRequest
{
    Issuer = IssuerCondition.Monotributo,
    SalesPoint = 1,
    To = Receiver.FinalConsumer(),
    Items = [LineItem.Plain(150_000)], // ARS 1.500,00, en centavos
});

switch (result)
{
    case IssueResult.Authorized a:
        Console.WriteLine($"CAE {a.Voucher.Cae}, QR {a.Voucher.Qr}");
        break;
    case IssueResult.Rejected r:      // ARCA rechazó el comprobante: ver r.Issues
        break;
    case IssueResult.Indeterminate:   // no se sabe si ARCA lo autorizó: no reintentes a ciegas
        break;
    case IssueResult.Conflict c:      // el número lo ocupa otro comprobante: ver c.Found
        break;
}
```

Con inyección de dependencias, `services.AddArcaClient();` lee las variables `ARCA_*` de `IConfiguration`, valida al iniciar el host y registra `ArcaClient` como singleton.

## Lo que tenés que saber

- **El dinero va en centavos.** Todo importe de la API pública es un `long`: `150_000` es ARS 1.500,00.
- **Los resultados fiscales se devuelven, no se lanzan.** Los errores de entrada o de configuración (`ArcaValidationException`, `ArcaConfigurationException`) se lanzan **antes** de cualquier llamada que escriba en ARCA.
- **El entorno es obligatorio.** `ArcaEnvironment.Test` apunta a homologación y `ArcaEnvironment.Production` a producción; no hay valor por defecto.
- **Idempotencia.** El SDK define solo la interfaz `IIdempotencyStore` y trae `InMemoryIdempotencyStore` para pruebas. Sin clave ni store, las emisiones simultáneas se ordenan solo dentro del proceso; si varios procesos emiten desde el mismo punto de venta, usá una clave y un store compartido. Con una clave, un resultado `Indeterminate` se concilia sin reenviar:

  ```csharp
  var client = new ArcaClient(http, options, store: new InMemoryIdempotencyStore());
  var result = await client.IssueAsync(request, new IssueOptions { IdempotencyKey = "pedido-1234" });
  if (result is IssueResult.Indeterminate)
  {
      result = await client.RecoverAsync("pedido-1234");
  }
  ```

- **Exportación (WSFEX).** Las facturas E (tipo 19) se emiten con `IssueAsync(ExportIssueRequest)` y devuelven un `ExportIssueResult` con los mismos cuatro casos. Las notas de crédito y de débito E son sobrecargas de `IssueCreditNoteAsync` e `IssueDebitNoteAsync` (`ExportCreditNoteRequest`, `ExportDebitNoteRequest`), y la recuperación y la consulta tienen métodos propios: `RecoverExportAsync` y `LookupExportAsync`. `RecoverAsync` con la clave de una exportación y `LookupAsync` con un tipo 19, 20 o 21 lanzan un error que nombra el método correcto.

  ```csharp
  var result = await client.IssueAsync(
      new ExportIssueRequest
      {
          SalesPoint = 2, // punto de venta de exportación
          To = new ExportReceiver { Country = 203, Name = "Cliente", Address = "Dirección", TaxId = "123456789" },
          Export = new ExportOfServices { PaymentDate = new DateOnly(2027, 1, 31) },
          Items = [new ExportItem { Description = "Consultoría", Unit = 7, Quantity = 1m, UnitPrice = 1_000m, Amount = 100_000 }], // importes en centavos
          PaymentTerms = "Transferencia bancaria",
          Currency = Currency.Usd,
          ExchangeRate = 1_000m,
      },
      new IssueOptions { IdempotencyKey = "export-1234" });
  if (result is ExportIssueResult.Indeterminate)
  {
      result = await client.RecoverExportAsync("export-1234");
  }
  ```

  La emisión de exportación se verificó contra la homologación de ARCA (factura E de servicios en dólares).

- **CLI.** `facturas-net init` genera la clave y el CSR, `facturas-net cert` guarda el certificado y `facturas-net check` prueba cada capa y nombra la que falla. `facturas-net issue` emite una factura de ARS 1 en homologación.

## Observabilidad

El SDK emite trazas, métricas y logs con `System.Diagnostics` y `Microsoft.Extensions.Logging`, sin dependencias nuevas. Para verlas con OpenTelemetry:

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(t => t.AddSource(ArcaTelemetry.SourceName))
    .WithMetrics(m => m.AddMeter(ArcaTelemetry.SourceName));
```

- Spans: `"{servicio} {operación}"` por cada llamada SOAP y `"ArcaClient {método}"` por cada emisión, nota o recuperación.
- Métricas: `arca.soap.duration` (histograma, segundos) y `arca.issue.results` (contador).
- Tags: `arca.service`, `arca.operation`, `arca.result`, `server.address` y `error.type`. Nunca llevan CUIT, CAE, números de comprobante, tokens ni URLs completas.
- Logs: cada resultado fiscal de `ArcaClient` se registra por el `ILoggerFactory` que le pasás. `Authorized` va en Information (EventId 70), `Rejected` en Warning con los códigos de ARCA (71), `Indeterminate` en Warning con el motivo y el método para resolverlo, `RecoverAsync` o `RecoverExportAsync` (72) y `Conflict` en Error (73). Nunca llevan CUIT, CAE ni importes.

## Documentación

| Guía | Contenido |
| --- | --- |
| [Introducción](https://facturas-net-landing.vercel.app/docs/) | Qué cubre el SDK y en qué estado está |
| [Primeros pasos](https://facturas-net-landing.vercel.app/docs/primeros-pasos/) | Certificado, variables y primera factura en homologación |
| [Configuración](https://facturas-net-landing.vercel.app/docs/configuracion/) | `ArcaOptions`, variables `ARCA_*`, inyección de dependencias y caché de tickets |
| [Emitir comprobantes](https://facturas-net-landing.vercel.app/docs/emitir-comprobantes/) | `IssueAsync`, receptores, ítems, IVA, tributos, servicios y fechas |
| [Resultados y errores](https://facturas-net-landing.vercel.app/docs/resultados-y-errores/) | Los cuatro `IssueResult` y las excepciones |
| [Idempotencia](https://facturas-net-landing.vercel.app/docs/idempotencia/) | Claves, `RecoverAsync` y el contrato de `IIdempotencyStore` |
| [Notas de crédito y débito](https://facturas-net-landing.vercel.app/docs/notas-de-credito-y-debito/) | Notas totales, parciales y por período |
| [FCE MiPyME](https://facturas-net-landing.vercel.app/docs/fce-mipyme/) | Facturas y notas de crédito electrónicas MiPyME |
| [Exportación](https://facturas-net-landing.vercel.app/docs/exportacion/) | Facturas y notas E por WSFEX |
| [WSMTXCA](https://facturas-net-landing.vercel.app/docs/wsmtxca/) | Emisión con detalle de ítems |
| [Consultas](https://facturas-net-landing.vercel.app/docs/consultas/) | Último número, comprobantes, puntos de venta y catálogos |
| [Padrón](https://facturas-net-landing.vercel.app/docs/padron/) | Consulta A4, A5, A10, A13 y A100, y conversión a receptor |
| [QR](https://facturas-net-landing.vercel.app/docs/qr/) | El QR de cada comprobante y `ArcaQr.Build` |
| [Observabilidad](https://facturas-net-landing.vercel.app/docs/observabilidad/) | Trazas, métricas y logs con OpenTelemetry |
| [CLI](https://facturas-net-landing.vercel.app/docs/cli/) | Comandos, opciones, códigos de salida y salida JSON |

## Ejemplos

En [`examples/`](https://github.com/gerudaeta/facturas-net-sdk/tree/main/examples) hay aplicaciones de consola copiables: factura C, facturas A y B, nota de crédito parcial, nota de débito, FCE MiPyME, factura de exportación, recuperación tras un timeout y consulta de padrón (A5, A4, A10, A13 y A100).

## Compilar y probar desde el código fuente

```bash
dotnet build
dotnet test
```

Los tests de integración contra homologación solo corren con `ARCA_INTEGRATION=1`.

## Licencia

Apache-2.0. Ver `LICENSE` y `NOTICE`. El historial de cambios está en el [CHANGELOG](https://github.com/gerudaeta/facturas-net-sdk/blob/main/CHANGELOG.md).
