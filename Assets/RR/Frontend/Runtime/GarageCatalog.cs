using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RR.Frontend
{
    [Serializable] public class FlashRatings { public float statsTopSpeed, statsAcceleration, statsTurbo, statsBrakes, statsGrip, statsSpinSpeed, statsJumpPower; }
    [Serializable] public class GarageSkin
    {
        public string id, name, sprite, unlock_method, currency, iap_product_id, style;
        public double price;
        public bool requires_car_ownership, is_cosmetic_only;
    }
    [Serializable] public class GarageCar
    {
        public string id, display_name, rarity, type, specialty, sprite, original_body_gfx, iap_product_id;
        public int price_coins;
        public double price_usd;
        public bool starts_unlocked;
        public float speed, acceleration, handling, durability;
        public FlashRatings original_flash_stats;
        public GarageSkin[] skins;
        [NonSerialized] public GarageSkin[] originalPaints = Array.Empty<GarageSkin>();
        public GarageSkin Skin(string key)=>skins.Concat(originalPaints).FirstOrDefault(s=>s.id==key);
        public bool Premium => !string.IsNullOrEmpty(iap_product_id);
    }
    [Serializable] public class GarageBundle { public string id, name, iap_product_id; public double price_usd; public string[] contents; }
    [Serializable] public class GarageCoinPack
    {
        public string iap_product_id, name;
        public int coins;
        public double price_usd;
    }
    [Serializable] public class GarageNoAdsOffer { public string iap_product_id; public double price_usd; }
    [Serializable] public class GarageBranding { public string publisher_name; }
    [Serializable] public class GarageCatalog
    {
        public string catalog_version;
        public GarageCar[] premium_cars, original_cars;
        public GarageBundle premium_bundle;
        public GarageNoAdsOffer no_ads;
        public GarageCoinPack[] coin_packs = Array.Empty<GarageCoinPack>();
        public GarageBranding branding;
        public IEnumerable<GarageCar> Cars => original_cars.Concat(premium_cars);
        public GarageCar Car(string id) => Cars.FirstOrDefault(c => c.id == id);
        public GarageCoinPack CoinPack(string productId) => coin_packs.FirstOrDefault(pack => pack.iap_product_id == productId);
        public static string SkinKey(string car, string skin) => car + ":" + skin;
        public string[] Products => Cars.Where(c => c.Premium).Select(c => c.iap_product_id)
            .Concat(Cars.SelectMany(c => c.skins).Where(s => !string.IsNullOrEmpty(s.iap_product_id)).Select(s => s.iap_product_id))
            .Append(premium_bundle.iap_product_id).Append(no_ads?.iap_product_id)
            .Where(id => !string.IsNullOrEmpty(id)).ToArray();
        public static GarageCatalog Load()
        {
            var asset = Resources.Load<TextAsset>("RRFrontend/garage_catalog_all_22_cars");
            if (!asset) throw new InvalidOperationException("Garage catalog is not installed.");
            var catalog = JsonUtility.FromJson<GarageCatalog>(asset.text);
            if (catalog.Cars.Count() != 18 || catalog.Cars.Sum(c => c.skins.Length) != 108 ||
                catalog.Products.Length != 43 || catalog.Products.Distinct().Count() != 43 ||
                catalog.no_ads == null || !(catalog.no_ads.price_usd > 0))
                throw new InvalidOperationException("Garage catalog failed its 18 car / 108 skin / 43 product integrity check.");
            if (catalog.coin_packs == null || catalog.coin_packs.Length != 3 ||
                catalog.coin_packs.Any(pack => pack == null || string.IsNullOrWhiteSpace(pack.iap_product_id) ||
                    string.IsNullOrWhiteSpace(pack.name) || pack.coins <= 0 || !(pack.price_usd > 0)) ||
                catalog.Products.Concat(catalog.coin_packs.Select(pack => pack.iap_product_id)).Distinct().Count() != 46)
                throw new InvalidOperationException("Garage catalog failed its coin pack integrity check.");
            var art=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");
            if(art)foreach(var car in catalog.original_cars)
                car.originalPaints=(art.Car(car.id)?.originalPaints??Array.Empty<GarageSkinArt>()).Select((p,i)=>new GarageSkin{id=p.key,name="Original Paint "+(i+2),unlock_method="coins",currency="COIN",price=5,requires_car_ownership=true,is_cosmetic_only=true}).ToArray();
            return catalog;
        }
    }
    [Serializable] public class GarageArtEntry
    {
        public string id;
        public string description;
        public bool previewIncludesWheels;
        public string qualityNote;
        public Sprite body, rearWheel, frontWheel;
        public GarageSkinArt[] originalPaints = Array.Empty<GarageSkinArt>();
        public GameObject racePrefab;
        public RRCarData configuration;
    }
    [Serializable] public class GarageSkinArt { public string key; public Sprite sprite; }
    [Serializable] public class GarageSettings
    {
        public bool enableUpgradePurchases;
        public bool enableUpgradeGameplayEffects;
        public bool enableProductionBilling;
        public bool enableProductionInterstitialAds;
        public string androidInterstitialAdUnit;
        public string publisherName = "";
        public int[] upgradeCosts = {250, 500, 1000, 1750, 2750};
        public string[] upgradeCategories = {"engine", "acceleration", "grip", "turbo"};
        public static GarageSettings Load()
        {
            var asset = Resources.Load<TextAsset>("RRFrontend/runtime_settings");
            return asset ? JsonUtility.FromJson<GarageSettings>(asset.text) : new GarageSettings();
        }
    }
}
