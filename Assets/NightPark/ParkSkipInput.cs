using UnityEngine;

internal static class ParkSkipInput
{
    internal static bool Pressed => Input.GetKey(KeyCode.C) && Input.GetKey(KeyCode.D) &&
        (Input.GetKeyDown(KeyCode.KeypadPlus) || Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.Equals));

    internal static bool DevelopmentPressed => Debug.isDebugBuild && Pressed;
}
