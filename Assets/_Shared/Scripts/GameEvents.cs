using System;
using UnityEngine;

public static class GameEvents
{
    public static event Action<string> OnEvent;
    public static void Raise(string id) { Debug.Log($"[Event] {id}"); OnEvent?.Invoke(id); }
}