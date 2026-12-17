namespace Facturas.Net.Internal;

/// <summary>Fábrica de las <see cref="ArcaValidationException"/> más frecuentes, con los mensajes del SDK original.</summary>
internal static class ValidationErrors
{
    /// <summary><c>"{field} must be {expected}."</c> con código <see cref="ArcaValidationCodes.InvalidValue"/>.</summary>
    internal static ArcaValidationException InvalidValue(string field, string expected) =>
        new(ArcaValidationCodes.InvalidValue, $"{field} must be {expected}.", field, expected);

    /// <summary><c>"Invalid {field}"</c> con código <see cref="ArcaValidationCodes.InvalidValue"/>.</summary>
    internal static ArcaValidationException Bad(string field) =>
        new(ArcaValidationCodes.InvalidValue, $"Invalid {field}", field);

    /// <summary>
    /// Falla si <paramref name="value"/> lleva caracteres que XML 1.0 no puede transportar (controles salvo tab, salto de línea y retorno, o sustitutos sin par):
    /// <c>XElement</c> lanzaría al armar el sobre, ya con el número leído o reservado. Nulo es válido.
    /// </summary>
    internal static void AssertXmlText(string? value, string field)
    {
        if (value is null)
        {
            return;
        }

        try
        {
            _ = System.Xml.XmlConvert.VerifyXmlChars(value);
        }
        catch (System.Xml.XmlException)
        {
            throw InvalidValue(field, "text without control characters or unpaired surrogates");
        }
    }

    internal static ArcaValidationException InvalidAmount(string message, string field, string expected) =>
        new(ArcaValidationCodes.InvalidAmount, message, field, expected);

    internal static ArcaValidationException AmountMismatch(string message, string field, string expected) =>
        new(ArcaValidationCodes.AmountMismatch, message, field, expected);

    internal static ArcaValidationException Missing(string message, string field, string expected) =>
        new(ArcaValidationCodes.MissingField, message, field, expected);
}
