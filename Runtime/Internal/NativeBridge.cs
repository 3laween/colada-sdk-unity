using System;

namespace ColadaSdk.Internal
{
    internal interface INativeBridge
    {
        bool IsSupported { get; }

        void Initialize(string configJson, Action<string> onMessage);
        void SetUser(string userId, string name, string email, string phoneNumber);
        void ClearUser();
        void Track(string eventJson);
        void Flush();
        void HandleDeepLink(string url);

        bool ClaimLaunchLink(string url);

        void ConsumeDeferredDeepLink(string requestId);
    }

    internal static class NativeBridge
    {
        internal static INativeBridge Create()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return new AndroidBridge();
#elif UNITY_IOS && !UNITY_EDITOR
            return new IosBridge();
#else
            return new NoOpBridge();
#endif
        }
    }

    internal sealed class NoOpBridge : INativeBridge
    {
        public bool IsSupported => false;

        public void Initialize(string configJson, Action<string> onMessage) => onMessage(
            "{\"type\":\"log\",\"data\":{\"level\":\"info\",\"message\":\"Colada works on Android and iOS devices only. Nothing is sent here.\"}}");

        public void SetUser(string userId, string name, string email, string phoneNumber) { }
        public void ClearUser() { }
        public void Track(string eventJson) { }
        public void Flush() { }
        public void HandleDeepLink(string url) { }
        public bool ClaimLaunchLink(string url) => true;

        public void ConsumeDeferredDeepLink(string requestId) { }
    }
}
