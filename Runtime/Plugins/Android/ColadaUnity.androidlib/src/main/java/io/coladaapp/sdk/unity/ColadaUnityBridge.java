package io.coladaapp.sdk.unity;

import android.app.Activity;
import android.content.Context;
import android.content.SharedPreferences;
import android.os.Handler;
import android.os.Looper;
import io.coladaapp.sdk.AttributionResult;
import io.coladaapp.sdk.Colada;
import io.coladaapp.sdk.ColadaConfig;
import io.coladaapp.sdk.DeferredDeepLink;
import java.util.HashMap;
import java.util.Iterator;
import java.util.Locale;
import java.util.Map;
import org.json.JSONException;
import org.json.JSONObject;

public final class ColadaUnityBridge {
    private static final Handler MAIN = new Handler(Looper.getMainLooper());

    private static volatile ColadaUnityListener listener;
    private static boolean listening;

    private ColadaUnityBridge() {}

    public static void setListener(ColadaUnityListener newListener) {
        listener = newListener;
    }

    public static void initialize(Context context, String configJson) {
        post("initialize", () -> {
            JSONObject json = new JSONObject(configJson);
            Colada.initialize(context, new ColadaConfig(
                    json.getString("publicTenantKey"),
                    ColadaConfig.DEFAULT_BASE_URL,
                    json.optBoolean("debug"),
                    false,
                    optString(json, "existingDeviceId"),
                    (level, message, error) ->
                            sendLog(level.name().toLowerCase(Locale.ROOT), message, error)));

            if (!Colada.isInitialized()) {
                sendInitializeFailed("InvalidConfig", "The Android SDK rejected the settings.");
                return;
            }
            if (!listening) {
                listening = true;
                Colada.addAttributionListener(ColadaUnityBridge::sendAttribution);
            }
            new Thread(() -> send("initialized", map("deviceId", Colada.getDeviceId())),
                    "colada-unity").start();
        });
    }

    public static void setUser(String userId, String name, String email, String phoneNumber) {
        post("setUser", () -> Colada.setUser(userId, name, email, phoneNumber));
    }

    public static void clearUser() {
        post("clearUser", Colada::clearUser);
    }

    public static void track(String eventJson) {
        post("track", () -> {
            JSONObject json = new JSONObject(eventJson);
            Colada.track(
                    json.getString("eventName"),
                    toMap(json.optJSONObject("metadata")),
                    optString(json, "eventId"));
        });
    }

    public static void flush() {
        post("flush", Colada::flush);
    }

    public static void handleDeepLink(String url) {
        post("handleDeepLink", () -> Colada.handleDeepLink(url));
    }

    public static boolean claimLaunchLink(Activity activity, String url) {
        try {
            SharedPreferences saved = activity.getSharedPreferences("colada_unity", Context.MODE_PRIVATE);
            String launch = activity.getTaskId() + ":" + url.hashCode();
            if (launch.equals(saved.getString("launch_link", null))) return false;
            saved.edit().putString("launch_link", launch).apply();
        } catch (Throwable error) {
            sendLog("warn", "Could not check whether the launch link is new", error);
        }
        return true;
    }

    public static void consumeDeferredDeepLink(String requestId) {
        MAIN.post(() -> {
            Map<String, Object> data = new HashMap<>();
            try {
                DeferredDeepLink link = Colada.consumeDeferredDeepLink();
                if (link != null && link.getHasDestination()) data.put("extras", new JSONObject(link.getExtras()));
            } catch (Throwable error) {
                sendLog("error", "consumeDeferredDeepLink failed", error);
            }
            send("deepLink", data, requestId);
        });
    }

    private static void sendAttribution(AttributionResult result) {
        Map<String, Object> data = new HashMap<>();
        data.put("matched", result.getMatched());
        data.put("utmSource", result.getUtmSource());
        data.put("utmCampaign", result.getUtmCampaign());
        data.put("utmMedium", result.getUtmMedium());
        data.put("utmContent", result.getUtmContent());
        data.put("utmTerm", result.getUtmTerm());
        data.put("clickId", result.getClickId());
        data.put("attributionId", result.getAttributionId());
        data.put("extras", new JSONObject(result.getExtras()));
        DeferredDeepLink link = result.getDeferredDeepLink();
        if (link != null && link.getHasDestination()) {
            data.put("deferredDeepLink", new JSONObject(map("extras", new JSONObject(link.getExtras()))));
        }
        send("attribution", data);
    }

    private static void sendInitializeFailed(String code, String message) {
        Map<String, Object> data = map("code", code);
        data.put("message", message);
        send("initializeFailed", data);
    }

    private static void sendLog(String level, String message, Throwable error) {
        Map<String, Object> data = map("level", level);
        data.put("message", message);
        data.put("error", error == null ? null : error.toString());
        send("log", data);
    }

    private static void send(String type, Map<String, Object> data) {
        send(type, data, null);
    }

    private static void send(String type, Map<String, Object> data, String requestId) {
        ColadaUnityListener target = listener;
        if (target == null) return;
        while (data.values().remove(null)) { }
        Map<String, Object> message = map("type", type, "data", new JSONObject(data));
        if (requestId != null) message.put("requestId", requestId);
        target.onMessage(new JSONObject(message).toString());
    }

    private interface Work {
        void run() throws JSONException;
    }

    private static void post(String operation, Work work) {
        MAIN.post(() -> {
            try {
                work.run();
            } catch (Throwable error) {
                sendLog("error", operation + " failed", error);
                if (operation.equals("initialize")) {
                    sendInitializeFailed("InvalidConfig", "The Android SDK could not start: " + error);
                }
            }
        });
    }

    private static String optString(JSONObject json, String key) {
        return json.isNull(key) ? null : json.optString(key);
    }

    private static Map<String, Object> map(Object... pairs) {
        Map<String, Object> result = new HashMap<>();
        for (int i = 0; i < pairs.length; i += 2) result.put((String) pairs[i], pairs[i + 1]);
        return result;
    }

    private static Map<String, Object> toMap(JSONObject json) throws JSONException {
        Map<String, Object> result = new HashMap<>();
        if (json == null) return result;
        for (Iterator<String> keys = json.keys(); keys.hasNext(); ) {
            String key = keys.next();
            if (json.isNull(key)) continue;
            Object value = json.get(key);
            result.put(key, value instanceof JSONObject ? toMap((JSONObject) value) : value);
        }
        return result;
    }
}
