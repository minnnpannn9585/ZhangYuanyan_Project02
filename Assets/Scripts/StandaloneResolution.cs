#if UNITY_STANDALONE
using UnityEngine;

internal static class StandaloneResolution
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void SetFullscreenResolution()
    {
        if (!Application.isEditor && Screen.fullScreenMode == FullScreenMode.FullScreenWindow)
            Screen.SetResolution(1980, 1080, FullScreenMode.FullScreenWindow);
    }
}
#endif
