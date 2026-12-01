using System;
using System.Collections.Generic;

[Serializable]
public sealed class ParkUploadDraft
{
    public string title = "Что осталось в парке Терри";
    public List<int> sequence = new();
    public int thumbnail = -1;
    public float thumbnailTime;
    public bool published;
    public int views;
}
