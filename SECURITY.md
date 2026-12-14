# Seguridad

## Versiones con soporte

Solo la última versión publicada en NuGet recibe correcciones de seguridad.

## Cómo reportar una vulnerabilidad

**No abras un issue público.** Reportala en privado desde la pestaña
[Security](https://github.com/gerudaeta/facturas-net-sdk/security/advisories/new) del repositorio
(«Report a vulnerability»).

Incluí la versión afectada, los pasos para reproducirla y el impacto que observaste.
No adjuntes certificados, claves privadas, tokens ni CUITs reales: si hacen falta para reproducirla, describilos.

## Alcance

Entran en este alcance, entre otros:

- Exposición de claves privadas, certificados, tokens o firmas de WSAA (en logs, trazas, métricas o excepciones).
- Fallas en la firma CMS del TRA o en la validación de las respuestas de ARCA.
- Inyección en los sobres SOAP armados por el SDK.

Los problemas de los servicios de ARCA en sí quedan fuera de alcance: este proyecto no es oficial de ARCA.
