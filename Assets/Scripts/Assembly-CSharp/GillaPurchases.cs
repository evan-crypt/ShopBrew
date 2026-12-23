// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class GillaPurchases
{
    public enum Result
    {
        Bought = 0,
        Cancelled = 1,
        Failed = 2
    }

    // Redux: coin prices for the add-ons that the original sold for real money through Meta's
    // store. The server (CloudScript BuyAddon) has the same table and is the one that decides.
    public static int CoinPrice(string sku)
    {
        switch (sku)
        {
            case "gilla_size_menu": return 2500;
            case "gilla_punch_menu": return 2500;
            case "gilla_op_menu": return 5000;
            case "gilla_teleport_menu": return 2500;
        }
        // Bundles: 1,000 coins per dollar of the store price, rounded up ($4.99 -> 5,000, $9.99 -> 10,000).
        var bundle = CosmeticCatalog.BundleWithSku(sku);
        if (bundle != null && !string.IsNullOrEmpty(bundle.usd))
        {
            string digits = bundle.usd.Replace("$", "").Trim();
            if (float.TryParse(digits, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float usd) && usd > 0f)
                return UnityEngine.Mathf.CeilToInt(usd) * 1000;
        }
        // Monsters sold on the stands: the newer build's coin price (MonsterChoice.Coins, 2,500).
        if (MonsterChoice.ForSku(sku) != null)
        {
            return MonsterChoice.Coins;
        }
        return -1;
    }

    public const string SizeSku = "gilla_size_menu";
    public const string OpSku = "gilla_op_menu";
    public const string PunchSku = "gilla_punch_menu";
    public const string TeleportSku = "gilla_teleport_menu";
    private static string busySku;
    private static float busySince;
    private static float backAt = -1f;
    private const float AnswerWithin = 8;
    private const float LongestCheckout = 180;
    public static event Action<string> CheckoutOpened;

    public static bool Busy
    {
        get
        {
            Unstick();
            return busySku != null;
        }
    }

    public static bool XpBoost
    {
        get
        {
            for (int i = 0; i < CosmeticCatalog.BundleCount; i++)
            {
                var bundle = CosmeticCatalog.BundleAt(i);
                if (bundle.xpBoost && Coins.OwnsName(bundle.sku))
                {
                    return true;
                }
            }
            return false;
        }
    }

    public static string[] Skus()
    {
        List<string> list = new List<string>();
        list.Add(SizeSku);
        list.Add(OpSku);
        list.Add(PunchSku);
        list.Add(TeleportSku);
        for (int i = 0; i < CosmeticCatalog.BundleCount; i++)
        {
            if (!string.IsNullOrEmpty(CosmeticCatalog.BundleAt(i).sku))
            {
                list.Add(CosmeticCatalog.BundleAt(i).sku);
            }
        }
        return list.ToArray();
    }

    private static void Unstick()
    {
        if (busySku != null)
        {
            float now = Time.unscaledTime;
            float since;
            float limit;
            if (backAt >= 0f)
            {
                since = backAt;
                limit = AnswerWithin;
            }
            else
            {
                since = busySince;
                limit = LongestCheckout;
            }
            if (limit < now - since)
            {
                busySku = null;
            }
        }
    }

    private static void OnFocus(bool focused)
    {
        if (busySku != null)
        {
            backAt = focused ? Time.unscaledTime : -1f;
        }
    }

    [RuntimeInitializeOnLoadMethod((RuntimeInitializeLoadType)4)]
    private static void Forget()
    {
        busySku = null;
        backAt = -1f;
        UnityEngine.Application.focusChanged -= OnFocus;
        UnityEngine.Application.focusChanged += OnFocus;
    }

    // "1,234 COINS" for each price shown so far: the stands ask for their price every frame, and building the
    // same text each time was garbage every frame.
    private static readonly Dictionary<int, string> coinLabels = new Dictionary<int, string>();

    private static string CoinsLabel(int coins)
    {
        string label;
        if (!coinLabels.TryGetValue(coins, out label))
        {
            label = coins.ToString("N0") + " COINS";
            coinLabels[coins] = label;
        }
        return label;
    }

    public static string PriceOf(string sku)
    {
        string result = null;
        if (!string.IsNullOrEmpty(sku) && GillaEconomy.Active)
        {
            // PlayFab economy: the catalog's coin price, never Meta's.
            var b = CosmeticCatalog.BundleWithSku(sku);
            int coins = b != null ? GillaEconomy.BundlePrice(b) : CoinPrice(sku);
            return coins > 0 ? CoinsLabel(coins) : null;
        }
        if (!string.IsNullOrEmpty(sku))
        {
            // Redux: no Meta store, so the price is in coins.
            int coins = CoinPrice(sku);
            return coins > 0 ? CoinsLabel(coins) : null;
        }
        return result;
    }

    public static void FetchPrices() { }

    public static bool Arriving(string sku)
    {
        return false;
    }

    public static void Buy(string sku, Action<Result> done)
    {
        if (!Busy && GillaEconomy.Active)
        {
            // PlayFab economy: the add-on / bundle is a catalog item bought with coins. No SKU checkout.
            busySku = sku;
            busySince = Time.unscaledTime;
            backAt = Time.unscaledTime;
            GillaEconomy.BuySku(sku, ok =>
            {
                if (busySku == sku) busySku = null;
                if (done != null) done(ok ? Result.Bought : Result.Failed);
            });
            return;
        }
        if (!Busy)
        {
            // Redux: no Meta store, so buy it with coins on the server.
            int coins = CoinPrice(sku);
            if (coins > 0 && Coins.Balance >= coins && GillaCloud.SignedIn)
            {
                busySku = sku;
                busySince = Time.unscaledTime;
                backAt = Time.unscaledTime;
                GillaCloud.BuyAddon(sku, ok =>
                {
                    if (busySku == sku)
                    {
                        busySku = null;
                    }
                    Debug.Log("[GillaPurchases] " + sku + (ok ? " bought with coins" : " wasn't bought"));
                    if (done != null)
                    {
                        done(ok ? Result.Bought : Result.Failed);
                    }
                });
                return;
            }
            if (done != null)
            {
                done(Result.Failed);
            }
        }
    }

    public static void RedeemOwned() { }

    private static bool Have(string sku)
    {
        var bundle = CosmeticCatalog.BundleWithSku(sku);
        if (bundle == null)
        {
            return ModMenuAccess.Owns(ModMenuAccess.ItemOf(sku));
        }
        if (!Coins.OwnsName(sku))
        {
            if (!Coins.OwnsAll(bundle))
            {
                return false;
            }
            if (!string.IsNullOrEmpty(bundle.tag))
            {
                return Coins.OwnsName(bundle.tag);
            }
        }
        return true;
    }
}
