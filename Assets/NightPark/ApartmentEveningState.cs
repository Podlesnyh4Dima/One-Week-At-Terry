using System;

[Serializable]
public sealed class ApartmentEveningState
{
    public enum LightChoice { None, Desk, Hall }

    public bool phoneCharging;
    public bool curtainsClosed;
    public LightChoice light;
    public int knocksPlayed;

    public bool ReadyForKnock => phoneCharging && curtainsClosed && light != LightChoice.None;
}
