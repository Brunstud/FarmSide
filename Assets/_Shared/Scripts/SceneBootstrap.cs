using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneBootstrap : MonoBehaviour
{
    public const string MainScene = "Main";
    public static readonly string[] Scenes = { "Yunfan_Indoor", "Zijian_Outdoor", "Shicheng_NPC" };
    public static event System.Action AllScenesLoaded;

    System.Collections.IEnumerator Start()
    {
        foreach (var s in Scenes)
            if (!UnityEngine.SceneManagement.SceneManager.GetSceneByName(s).isLoaded)
                yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(
                    s, UnityEngine.SceneManagement.LoadSceneMode.Additive);
        AllScenesLoaded?.Invoke();
    }
}