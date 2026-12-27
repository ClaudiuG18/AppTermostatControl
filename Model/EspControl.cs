using System.Text.Json.Serialization;

namespace TermostatAndroid.Model;

public sealed record EspControl(
    [property: JsonPropertyName("setpoint")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    double? Setpoint = null,
    [property: JsonPropertyName("calibTemp")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    double? CalibTemp = null);

public sealed class EspControlResponse
{
    public bool? Success { get; set; }
    public string? Id { get; set; }
    public double? Setpoint { get; set; }
    public double? CalibTemp { get; set; }
    public double? Hyst { get; set; }
    public double? Temp { get; set; }
    public int? Relay { get; set; }
    public string? SensorStatus { get; set; }
    public bool? SensorValid { get; set; }
    public bool? SettingsPersisted { get; set; }
    public string? StorageStatus { get; set; }
    public string? Error { get; set; }
}

public enum ControlOutcome { Applied, Rejected, Unconfirmed }

public sealed record ControlResult(
    ControlOutcome Outcome, EspControlResponse? Response = null);
