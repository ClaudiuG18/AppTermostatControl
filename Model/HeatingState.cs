namespace TermostatAndroid.Model;

// The relay is a reported heating command, not proof of physical heating.
public enum HeatingState
{
    Unknown,
    Off,
    On
}

public static class HeatingStatus
{
    public static HeatingState FromRelay(int? relay) => relay switch
    {
        1 => HeatingState.On,
        0 => HeatingState.Off,
        _ => HeatingState.Unknown
    };
}
