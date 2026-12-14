# Cómo contribuir

Gracias por querer mejorar Facturas.Net.

## Antes de empezar

- Para un cambio grande, abrí primero un issue y acordemos el enfoque.
- Las vulnerabilidades no van en issues: seguí [SECURITY.md](SECURITY.md).
- No inventes reglas fiscales. Si un comportamiento no está en la documentación oficial de ARCA, citá la fuente o preguntá en el issue.

## Compilar y probar

Hace falta el SDK de .NET indicado en `global.json`.

```bash
dotnet build
dotnet test
dotnet format --verify-no-changes
```

La compilación trata los warnings como errores. Los tests de integración contra homologación solo corren con
`ARCA_INTEGRATION=1` y tus propias credenciales de homologación (variables `ARCA_*`, ver `ArcaEnvironmentVariables`).

## Convenciones

- Dinero en centavos (`long`) en la API pública; nada de `double`.
- Los resultados fiscales se devuelven (`IssueResult`), no se lanzan. Los errores de input y de configuración se lanzan antes de llamar a ARCA.
- Todo método público asincrónico lleva sufijo `Async` y `CancellationToken`. Usá `TimeProvider`, nunca `DateTime.Now`.
- Sin WCF: los sobres SOAP se arman con `XDocument`. El código tiene que seguir siendo compatible con trimming y Native AOT.
- Los cambios de XML se fijan con snapshots de Verify. Revisá los `*.received.*` antes de aceptarlos.
- Nunca subas ni loguees certificados, claves privadas, tokens ni CUITs reales.

## Pull requests

- Commits con [Conventional Commits](https://www.conventionalcommits.org/) (`feat:`, `fix:`, `docs:`, …).
- Si cambiás la API pública, agregá la entrada en la sección `[Unreleased]` del `CHANGELOG.md`.
- La CI (Linux, Windows, macOS, validación del paquete y Native AOT) tiene que pasar.

Al contribuir aceptás que tu aporte se licencie bajo Apache-2.0.
