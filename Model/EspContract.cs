using System.Net;
using System.Net.Sockets;

namespace TermostatAndroid.Model;

public static class EspContract
{
    public const double MinSetpoint = 5;
    public const double MaxSetpoint = 30;
    public const double MinCalibration = -20;
    public const double MaxCalibration = 20;

    // ESP settings are float32. Allow representation differences but not
    // a change of even one tenth of a degree.
    public static bool Same(double a, double b) =>
        double.IsFinite(a) && double.IsFinite(b) && Math.Abs(a - b) <= 0.0001;

    private static bool InRange(double value, double min, double max) =>
        double.IsFinite(value) && value >= min && value <= max;

    private static bool FiniteOrMissing(double? value) =>
        value is null || double.IsFinite(value.Value);

    public static bool IsPrivateIPv4(string? input)
    {
        if (!IPAddress.TryParse(input, out var address) ||
            address.AddressFamily != AddressFamily.InterNetwork ||
            address.ToString() != input)
            return false;

        var bytes = address.GetAddressBytes();
        return bytes[0] == 10 ||
            (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
            (bytes[0] == 192 && bytes[1] == 168);
    }

    public static bool IsValid(EspData data) =>
        !string.IsNullOrWhiteSpace(data.Id) &&
        InRange(data.Setpoint, MinSetpoint, MaxSetpoint) &&
        InRange(data.CalibTemp, MinCalibration, MaxCalibration) &&
        double.IsFinite(data.Hyst) && data.Hyst > 0 &&
        data.Relay is 0 or 1 &&
        FiniteOrMissing(data.Temp) && FiniteOrMissing(data.RawTemp) &&
        FiniteOrMissing(data.Hum) &&
        (data.SensorValid != true ||
            (data.Temp.HasValue && data.RawTemp.HasValue && data.Hum.HasValue));

    public static bool IsValid(EspControl command) =>
        (command.Setpoint.HasValue || command.CalibTemp.HasValue) &&
        (!command.Setpoint.HasValue || InRange(command.Setpoint.Value, MinSetpoint, MaxSetpoint)) &&
        (!command.CalibTemp.HasValue || InRange(command.CalibTemp.Value, MinCalibration, MaxCalibration));

    public static EspControl Changes(double previousSetpoint, double previousCalibration,
        double draftSetpoint, double draftCalibration) =>
        new(Same(previousSetpoint, draftSetpoint) ? null : draftSetpoint,
            Same(previousCalibration, draftCalibration) ? null : draftCalibration);

    public static bool HasConflict(EspControl command, double baselineSetpoint,
        double baselineCalibration, EspData current) =>
        (command.Setpoint.HasValue && !Same(current.Setpoint, baselineSetpoint)) ||
        (command.CalibTemp.HasValue && !Same(current.CalibTemp, baselineCalibration));

    public static bool Confirms(EspControlResponse response, string expectedId, EspControl command) =>
        response.Success == true && string.Equals(response.Id, expectedId, StringComparison.Ordinal) &&
        response.Setpoint is double setpoint && InRange(setpoint, MinSetpoint, MaxSetpoint) &&
        response.CalibTemp is double calibration && InRange(calibration, MinCalibration, MaxCalibration) &&
        (!command.Setpoint.HasValue || Same(setpoint, command.Setpoint.Value)) &&
        (!command.CalibTemp.HasValue || Same(calibration, command.CalibTemp.Value));
}
