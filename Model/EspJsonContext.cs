using System.Text.Json.Serialization;

namespace TermostatAndroid.Model;

internal sealed record EspControl(
    [property: JsonPropertyName("setpoint")] double Setpoint,
    [property: JsonPropertyName("calibTemp")] double CalibTemp,
    [property: JsonPropertyName("hyst")] double Hyst);

// Keep the existing Preferences keys and the ESP wire format when trimmed on iOS.
[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true,
    NumberHandling = JsonNumberHandling.AllowReadingFromString)]
[JsonSerializable(typeof(List<EspConfig>))]
[JsonSerializable(typeof(EspData))]
[JsonSerializable(typeof(EspControl))]
internal partial class EspJsonContext : JsonSerializerContext
{
}
