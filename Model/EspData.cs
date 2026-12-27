using System.Text.Json.Serialization;

namespace TermostatAndroid.Model;

public class EspData
{
    [JsonRequired] public string Id { get; set; } = "";
    public double? Temp { get; set; }
    public double? RawTemp { get; set; }
    public double? Hum { get; set; }
    [JsonRequired] public double Setpoint { get; set; }
    [JsonRequired] public double CalibTemp { get; set; }
    [JsonRequired] public double Hyst { get; set; }
    [JsonRequired] public int Relay { get; set; }

    public string? FirmwareVersion { get; set; }
    public string? GitCommit { get; set; }
    public bool? GitDirty { get; set; }
    public string? SensorStatus { get; set; }
    public bool? SensorValid { get; set; }
    public bool? SettingsPersisted { get; set; }
    public string? StorageStatus { get; set; }

    [JsonIgnore] public double? UsableTemperature => SensorValid == false ? null : Temp;
    [JsonIgnore] public double? UsableHumidity => SensorValid == false ? null : Hum;
}
