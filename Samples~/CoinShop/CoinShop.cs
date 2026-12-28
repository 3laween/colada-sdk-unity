using System;
using ColadaSdk;
using UnityEngine;

/// <summary>
/// A tiny coin shop that shows a full Colada setup. Add it to an empty GameObject, enter your
/// public key in the Inspector and run it on a phone.
/// </summary>
public class CoinShop : MonoBehaviour
{
    [SerializeField] private string publicKey = "pk_live_...";

    private int coins;
    private bool loggedIn;
    private string message = "Welcome!";

    private void Start()
    {
        // 1. Listen first, then start Colada as early as possible.
        Colada.AttributionResolved += OnAttribution;
        Colada.Initialize(new ColadaConfig(publicKey) { Debug = UnityEngine.Debug.isDebugBuild });

        // 2. If the player is already logged in, set the player here too, without a Login event.
    }

    private void OnDestroy() => Colada.AttributionResolved -= OnAttribution;

    private void OnAttribution(ColadaAttribution result)
    {
        message = result.Matched ? "You came from " + result.UtmSource : "Welcome!";

        // 3. Did the player's link point to a place in the game? For example utm_content=level_5.
        // Colada reports the same result on every start, so open the place only once.
        if (!result.Matched || result.UtmContent != "level_5") return;
        if (PlayerPrefs.GetString("opened_link", "") == result.AttributionId) return;
        PlayerPrefs.SetString("opened_link", result.AttributionId);
        message = "Opening level 5";
    }

    private void LogIn()
    {
        loggedIn = true;
        Colada.SetUser("player_123");
        Colada.Track(ColadaEvent.Login());
    }

    private void LogOut()
    {
        loggedIn = false;
        Colada.ClearUser();
    }

    private void BuyCoins()
    {
        // In a real game, do this after the store confirms the payment, with the store's order ID.
        coins += 100;
        Colada.Track(ColadaEvent.Purchase(9.99, "SAR", Guid.NewGuid().ToString()));
    }

    private void OnGUI()
    {
        GUI.matrix = Matrix4x4.Scale(Vector3.one * Mathf.Max(1f, Screen.dpi / 110f));
        GUILayout.Space(60);
        GUILayout.Label(message);
        GUILayout.Label("Coins: " + coins);
        if (!loggedIn)
        {
            if (GUILayout.Button("Log in", GUILayout.Height(40))) LogIn();
            return;
        }
        if (GUILayout.Button("Buy 100 coins (9.99 SAR)", GUILayout.Height(40))) BuyCoins();
        if (GUILayout.Button("Log out", GUILayout.Height(40))) LogOut();
    }
}
