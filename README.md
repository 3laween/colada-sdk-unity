# Colada for Unity

Find out which ad brought each player to your game, and what they do next. Works on Android and iOS.

> This is a beta version. Test your release build on real Android and iOS phones before you publish your game.

## What you need

| | Minimum |
|---|---|
| Unity | 6.3 LTS |
| Android | Target API level 35 |
| iOS | iOS 13 and Xcode 16 |

Newer Unity versions can need newer phones than this. You also need your **public key** from Colada. It starts with `pk_live_`.

> Never put a secret key (`sk_live_...`) in a game. Anyone can extract it.

## 1. Install

In Unity, open **Window > Package Manager**, click **+**, choose **Install package from git URL** and enter:

```
https://github.com/3laween/colada-sdk-unity.git#v0.1.0
```

There is nothing to change in Gradle or Xcode.

## 2. Start Colada

Do this once, as early as possible, in your first scene.

```csharp
using ColadaSdk;
using UnityEngine;

public class ColadaSetup : MonoBehaviour
{
    void Start()
    {
        Colada.Initialize(new ColadaConfig("pk_live_...") { Debug = Debug.isDebugBuild });
    }
}
```

## 3. Set the player

Call this after sign-up, after login, and when the game starts with a saved login.

```csharp
Colada.SetUser("player_123");
```

Use the same ID your own server uses. You can also add details, which help the ad platforms recognise the player:

```csharp
Colada.SetUser("player_123", name: "Sara", email: "sara@example.com", phoneNumber: "+966500000000");
```

When the player logs out:

```csharp
Colada.ClearUser();
```

## 4. Send events

```csharp
Colada.Track(ColadaEvent.Purchase(9.99, "SAR", "order_55"));
```

| Event | When to send it |
|---|---|
| `Purchase(amount, currency, orderId)` | A payment succeeded |
| `Subscribe(amount, currency)` | A subscription started |
| `CompleteRegistration(...)` | A new account was created |
| `Login()` | The player logged in. Not when a saved login is restored |
| `AddToCart()`, `InitiateCheckout()`, `PlaceAnOrder()`, `ViewContent()`, `Search()` | The player did this |

Installs are recorded automatically.

**With Unity In-App Purchasing**, send the event once the payment is confirmed. Convert the price, because Unity gives it as a `decimal`:

```csharp
Colada.Track(ColadaEvent.Purchase(
    (double)product.metadata.localizedPrice,
    product.metadata.isoCurrencyCode,
    transactionId));
```

**If another tool also sends the event** to the ad platforms, pass that tool's event ID so it is counted once. Use a different ID for every event:

```csharp
Colada.Track(ColadaEvent.Purchase(9.99, "SAR", "order_55"), eventId: "abc-123");
```

## 5. See where the player came from (optional)

```csharp
Colada.AttributionResolved += result =>
{
    if (result.Matched) Debug.Log("Came from " + result.UtmSource);
};
```

`Matched` is `false` when the player didn't come from an ad. That is normal.

## 6. Links (optional)

Colada reads the links that open your game by itself. First, let links open your game: see Unity's guide to [deep linking](https://docs.unity3d.com/6000.3/Documentation/Manual/deep-linking.html).

To take a new player to the right place after they install the game, put the place in the link's `utm_content`, for example `utm_content=level_5`:

```csharp
Colada.AttributionResolved += result =>
{
    if (!result.Matched || result.UtmContent != "level_5") return;

    // You get the same result on every start, so remember that you used it.
    if (PlayerPrefs.GetString("opened_link") == result.AttributionId) return;
    PlayerPrefs.SetString("opened_link", result.AttributionId);

    // Open level 5 here.
};
```

If Colada has set up link parameters for your account, `Colada.ConsumeDeferredDeepLinkAsync()` returns them once, then `null`.

To pass links yourself, set `AutomaticDeepLinkForwarding = false` in `ColadaConfig` and call `Colada.HandleDeepLink(url)`.

## 7. Test it

Colada works on **phones only**. In the Unity Editor and on other platforms it does nothing, so your game still runs and builds.

1. Set `Debug = true`.
2. Build to a phone and open the game.
3. Set a player and send a purchase.
4. Look for `Purchase event sent successfully.` in the log: `adb logcat -s Unity` on Android, or the Xcode console on iOS.

Test your **release** build too.

`StrictMode = true` makes mistakes throw a `ColadaException`, so you notice them while developing. Keep it off in the version you publish.

## Common problems

| What you see | What to do |
|---|---|
| `Colada needs Android API level 35 or higher` | Raise **Target API Level** in the Android Player settings |
| `The public key must be pk_live_ followed by 64 hex characters` | Copy the whole key again, without spaces |
| `... was ignored. Call Initialize first.` | Start Colada before the other commands |
| A campaign link gives `Matched = false` | Use a test link with your test public key, or a live link with your live public key. They don't work together |
| Events don't arrive | Check the phone's connection, and that you call `SetUser` |
| The second of two equal events is missing | Give each event its own `eventId`, and each purchase its own order ID |
| iOS shows a paste message | This can appear the first time a player opens the game. Contact Colada to change it |
| Android build error about duplicate classes | Two packages include the same library. Send Colada the full error |

You can also read the log inside your game with `Colada.LogReceived`.

## Sample

In the Package Manager, open **Colada > Samples** and import **Coin Shop**.

## License

The source code of this package uses the [MIT License](LICENSE.md). It doesn't cover the Colada Android and iOS SDKs the package uses, including `Colada.xcframework`. Those are proprietary.
