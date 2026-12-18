using System;
using UnityEngine;

[Serializable]
public class Sound
{
    public string name;

    [Header("Wwise")]
    public AK.Wwise.Event playEvent;
    public AK.Wwise.Event stopEvent;
}