using System.Text.Json.Serialization;

namespace TermostatAndroid.Model;

// Retain the Preferences key and wire format; use source generation for iOS.
[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true,
    NumberHandling = JsonNumberHandling.AllowReadingFromString)]
[JsonSerializable(typeof(List<EspConfig>))]
[JsonSerializable(typeof(EspData))]
[JsonSerializable(typeof(EspControl))]
[JsonSerializable(typeof(EspControlResponse))]
internal partial class EspJsonContext : JsonSerializerContext
{
}
