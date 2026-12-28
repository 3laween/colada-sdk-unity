#if UNITY_IOS && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using AOT;

namespace ColadaSdk.Internal
{
    internal sealed class IosBridge : INativeBridge
    {
        private delegate void MessageCallback(IntPtr json);

        private static readonly MessageCallback Callback = OnMessage;
        private static volatile Action<string> receive;

        public bool IsSupported => true;

        public bool ClaimLaunchLink(string url) => true;

        public void Initialize(string configJson, Action<string> onMessage)
        {
            receive = onMessage;
            colada_unity_set_callback(Callback);
            colada_unity_initialize(configJson);
        }

        public void SetUser(string userId, string name, string email, string phoneNumber) =>
            colada_unity_set_user(userId, name, email, phoneNumber);

        public void ClearUser() => colada_unity_clear_user();

        public void Track(string eventJson) => colada_unity_track(eventJson);

        public void Flush() => colada_unity_flush();

        public void HandleDeepLink(string url) => colada_unity_handle_deep_link(url);

        public void ConsumeDeferredDeepLink(string requestId) => colada_unity_consume_deferred_deep_link(requestId);

        [MonoPInvokeCallback(typeof(MessageCallback))]
        private static void OnMessage(IntPtr json) => receive?.Invoke(Marshal.PtrToStringUTF8(json));

        [DllImport("__Internal")]
        private static extern void colada_unity_set_callback(MessageCallback callback);

        [DllImport("__Internal")]
        private static extern void colada_unity_initialize([MarshalAs(UnmanagedType.LPUTF8Str)] string configJson);

        [DllImport("__Internal")]
        private static extern void colada_unity_set_user(
            [MarshalAs(UnmanagedType.LPUTF8Str)] string userId,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string name,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string email,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string phoneNumber);

        [DllImport("__Internal")]
        private static extern void colada_unity_clear_user();

        [DllImport("__Internal")]
        private static extern void colada_unity_track([MarshalAs(UnmanagedType.LPUTF8Str)] string eventJson);

        [DllImport("__Internal")]
        private static extern void colada_unity_flush();

        [DllImport("__Internal")]
        private static extern void colada_unity_handle_deep_link([MarshalAs(UnmanagedType.LPUTF8Str)] string url);

        [DllImport("__Internal")]
        private static extern void colada_unity_consume_deferred_deep_link([MarshalAs(UnmanagedType.LPUTF8Str)] string requestId);
    }
}
#endif
