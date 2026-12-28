#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace ColadaSdk.Internal
{
    internal sealed class AndroidBridge : INativeBridge
    {
        private readonly AndroidJavaClass bridge = new AndroidJavaClass("io.coladaapp.sdk.unity.ColadaUnityBridge");

        private Listener listener;

        public bool IsSupported => true;

        public void Initialize(string configJson, Action<string> onMessage)
        {
            listener = new Listener(onMessage);
            bridge.CallStatic("setListener", listener);
            using (var activity = GetActivity()) bridge.CallStatic("initialize", activity, configJson);
        }

        private static AndroidJavaObject GetActivity()
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                return player.GetStatic<AndroidJavaObject>("currentActivity");
        }

        public void SetUser(string userId, string name, string email, string phoneNumber) =>
            bridge.CallStatic("setUser", userId, name, email, phoneNumber);

        public void ClearUser() => bridge.CallStatic("clearUser");

        public void Track(string eventJson) => bridge.CallStatic("track", eventJson);

        public void Flush() => bridge.CallStatic("flush");

        public void HandleDeepLink(string url) => bridge.CallStatic("handleDeepLink", url);

        public bool ClaimLaunchLink(string url)
        {
            using (var activity = GetActivity()) return bridge.CallStatic<bool>("claimLaunchLink", activity, url);
        }

        public void ConsumeDeferredDeepLink(string requestId) => bridge.CallStatic("consumeDeferredDeepLink", requestId);

        private sealed class Listener : AndroidJavaProxy
        {
            private readonly Action<string> receive;

            public Listener(Action<string> onMessage) : base("io.coladaapp.sdk.unity.ColadaUnityListener")
            {
                receive = onMessage;
            }

            [Preserve]
            public void onMessage(string json) => receive(json);
        }
    }
}
#endif
