using System;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RR.Frontend
{
    public partial class GarageFrontend
    {
        private static readonly Color StoreOrange = new(1f,.43f,.055f);
        private static readonly Color StorePaper = new(1f,.965f,.84f);
        private static readonly Color StoreMint = new(.47f,.96f,.85f);
        private static readonly Color StoreMuted = new(.70f,.72f,.69f);
        private TMP_FontAsset storeFont;
        private const int StorePageSize = 6;

        private void Store() => DrawComicVehicleCatalog(false);
        private void Garage() => DrawComicVehicleCatalog(true);

        private void DrawComicVehicleCatalog(bool garage)
        {
            var artwork = Resources.Load<Texture2D>(garage ? "RRFrontend/RallyComicGarage" : "RRFrontend/DesertDealership");
            var frame = Panel(page, garage ? "Rally Comic Garage" : "Desert Dealership Store", Vector2.zero, Vector2.one,
                artwork ? Color.clear : ComicCream);
            frame.GetComponent<Image>().raycastTarget = false;
            var fit = frame.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = artwork ? (float)artwork.width / artwork.height : 16f / 9f;
            if (artwork)
                MainMenuArtwork(frame, "Illustrated catalog backdrop", artwork, Vector2.zero, Vector2.one).raycastTarget = false;
            else
                StoreCaption(frame, garage ? "GARAGE" : "STORE", new Vector2(.35f,.85f), new Vector2(.65f,.99f), 55, ComicInk);
            if (garage)
            {
                frame = Panel(frame, "Garage controls", new Vector2(.02f,0f), new Vector2(.966f,1f), Color.clear);
                frame.GetComponent<Image>().raycastTarget = false;
            }

            MainMenuBalance(frame);
            StoreButton(frame, "‹ BACK", new Vector2(.025f,.027f), new Vector2(.153f,.105f), ComicCream, () => Navigate(BackScreen()), 31);

            string[] tabs = { "cars", "skins", "upgrades" };
            float tabTop = garage ? .780f : .820f;
            for (int i = 0; i < tabs.Length; i++)
            {
                string section = tabs[i];
                float x = .072f + i * .166f;
                StoreButton(frame, section.ToUpperInvariant(), new Vector2(x,tabTop-.087f), new Vector2(x+.158f,tabTop),
                    tab == section ? ComicTeal : ComicCream, () => { tab = section; previewSkin = null; message = ""; Draw(); }, 40,
                    lightText: tab == section);
            }

            string[] filters = { "all", "original", "premium" };
            float catalogOffset = garage ? .030f : 0f;
            float filterTop = (garage ? .630f : .722f) + catalogOffset;
            for (int i = 0; i < filters.Length; i++)
            {
                string group = filters[i];
                float x = .062f + i * .108f;
                StoreButton(frame, group.ToUpperInvariant(), new Vector2(x,filterTop-.046f), new Vector2(x+.102f,filterTop),
                    filter == group ? StoreMint : StorePaper,
                    () => { filter = group; carIndex = 0; previewSkin = null; message = ""; Draw(); }, 20);
            }

            var cars = GridCars();
            if (cars.Length == 0)
            {
                StoreCaption(frame, "NO CARS AVAILABLE", new Vector2(.06f,.35f), new Vector2(.56f,.60f), 30, ComicInk);
                return;
            }
            carIndex = Mathf.Clamp(carIndex, 0, cars.Length - 1);
            int currentPage = carIndex / StorePageSize;
            int pageCount = (cars.Length + StorePageSize - 1) / StorePageSize;
            for (int i = currentPage * StorePageSize; i < Mathf.Min(cars.Length, (currentPage + 1) * StorePageSize); i++)
                StoreCarCard(frame, cars[i], i, garage, catalogOffset);

            StorePageArrow(frame, .126f, catalogOffset, false, currentPage > 0,
                () => SelectStoreCar((currentPage - 1) * StorePageSize));
            StorePageArrow(frame, .444f, catalogOffset, true, currentPage + 1 < pageCount,
                () => SelectStoreCar((currentPage + 1) * StorePageSize));
            var pageBadge = StorePlate(frame, "Catalog page", new Vector2(.257f,.117f + catalogOffset),
                new Vector2(.377f,.173f + catalogOffset), ComicCream);
            StoreCaption(pageBadge, $"{currentPage + 1} / {pageCount}", Vector2.zero, Vector2.one, 26, ComicInk);

            var car = cars[carIndex];
            var divider = Panel(frame, "Ink divider", new Vector2(.594f,.121f), new Vector2(.596f,.706f), ComicInk);
            divider.GetComponent<Image>().raycastTarget = false;
            var nameplate = StorePlate(frame, car.display_name, new Vector2(.611f,.650f), new Vector2(.948f,.725f), ComicTeal);
            StoreCaption(nameplate, car.display_name.ToUpperInvariant(), new Vector2(.025f,.02f), new Vector2(.975f,.98f), 49, ComicCream);
            var brush = Resources.Load<Texture2D>("RRFrontend/DealershipShowcaseBrush");
            bool showGarageStats = garage && tab == "cars";
            if (brush)
                MainMenuArtwork(frame, "Teal showcase brush", brush, new Vector2(.605f,showGarageStats ? .454f : .397f),
                    new Vector2(.953f,.648f)).raycastTarget = false;
            float previewFloor = showGarageStats ? .46f : .407f;
            VehicleArt(frame, car, new Vector2(.607f,previewFloor), new Vector2(.949f,.646f), tab == "skins" ? previewSkin : null);

            if (tab == "skins") StoreSkins(frame, car);
            else if (tab == "upgrades") StoreUpgrades(frame, car);
            else StoreCarDetails(frame, car, garage);

            if (!string.IsNullOrEmpty(message))
                StoreCaption(frame, message, new Vector2(.159f,.029f), new Vector2(.669f,.097f), 20, ComicInk);
            var bundle = Service.Catalog.premium_bundle;
            if (garage)
            {
                bool canPlay = !sandbox && Service.OwnsCar(car.id) && assets.Car(car.id)?.racePrefab;
                StoreButton(frame, "PLAY", new Vector2(.764f,.025f), new Vector2(.956f,.102f), StoreOrange, () =>
                {
                    if (Service.Equip(car.id, Service.SelectedSkin(car.id), out message))
                        Navigate(garageBack == "briefing" ? "briefing" : "levels");
                    else Draw();
                }, 36, canPlay, lightText: canPlay);
            }
            else
            {
                StoreButton(frame, "COIN SHOP", new Vector2(.722f,.025f), new Vector2(.957f,.102f), StoreOrange,
                    () => Navigate("coins"), 32, lightText: true);
                if (filter == "premium" && bundle != null && !string.IsNullOrEmpty(bundle.iap_product_id))
                    StoreButton(frame, $"PREMIUM BUNDLE  ${bundle.price_usd:0.00}", new Vector2(.468f,.025f),
                        new Vector2(.710f,.102f), ComicCream, () => Paid(bundle.iap_product_id), 19, sandbox);
            }
        }

        private void CoinShop()
        {
            var frame = Panel(page, "Coin shop", Vector2.zero, Vector2.one, ComicInk);
            var fit = frame.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 16f / 9f;
            var art = Resources.Load<Texture2D>("RRFrontend/DesertDealership");
            if (art)
                MainMenuArtwork(frame, "Coin shop backdrop", art, Vector2.zero, Vector2.one).color = new Color(.36f,.40f,.43f);

            var heading = StorePlate(frame, "Coin shop title", new Vector2(.26f,.816f),
                new Vector2(.72f,.961f), ComicTeal, accent: ComicCream);
            StoreCaption(heading, "COIN SHOP", new Vector2(.03f,0), new Vector2(.97f,1), 64, ComicCream);
            var balance = StorePlate(frame, "Wallet balance", new Vector2(.755f,.87f),
                new Vector2(.957f,.948f), ComicInk, accent: ComicCream);
            StoreCredits(balance, Service.Profile.coins, 34, ComicCream, .04f, .96f);

            var packs = Service.Catalog.coin_packs;
            for (int i = 0; i < packs.Length; i++)
            {
                var pack = packs[i];
                float left = .055f + i * .304f;
                var card = StorePlate(frame, pack.name, new Vector2(left,.252f),
                    new Vector2(left+.282f,.745f), StorePaper, accent: ComicTeal);
                StoreCaption(card, pack.name.ToUpperInvariant(), new Vector2(.06f,.74f), new Vector2(.94f,.95f), 34, ComicInk);
                var amount = Panel(card, "Pack amount", new Vector2(.10f,.46f), new Vector2(.90f,.73f), Color.clear);
                amount.GetComponent<Image>().raycastTarget = false;
                StoreCredits(amount, pack.coins, 58, ComicInk, .10f, .94f);
                string price = pack.price_usd.ToString("0.00", CultureInfo.InvariantCulture);
                StoreCaption(card, $"${price} USD", new Vector2(.05f,.30f), new Vector2(.95f,.46f), 33, ComicInk);
                StoreButton(card, sandbox ? "TEST BUY" : "COMING SOON",
                    new Vector2(.10f,.07f), new Vector2(.90f,.26f), StoreOrange,
                    () => Paid(pack.iap_product_id), 32, enabled: sandbox, lightText: sandbox);
            }

            var noAds = Service.Catalog.no_ads;
            var billing = GetComponent<GarageGooglePlayBilling>();
            string localNoAdsPrice = billing ? billing.LocalizedPrice(noAds.iap_product_id) : null;
            bool ownsNoAds = Service.OwnsNoAds;
            bool canBuyNoAds = !ownsNoAds && (sandbox || (billing && billing.CanPurchase(noAds.iap_product_id)));
            string noAdsPrice = localNoAdsPrice ?? "$" + noAds.price_usd.ToString("0.00", CultureInfo.InvariantCulture) + " USD";
            string noAdsLabel = ownsNoAds ? "NO ADS  ·  OWNED" :
                sandbox ? $"TEST BUY NO ADS  ·  {noAdsPrice}" : $"NO ADS  ·  {noAdsPrice}";
            StoreButton(frame, noAdsLabel, new Vector2(.29f,.147f), new Vector2(.71f,.232f),
                ComicTeal, () => Paid(noAds.iap_product_id), 30, canBuyNoAds, lightText: canBuyNoAds);

            StoreButton(frame, "‹ STORE", new Vector2(.052f,.04f), new Vector2(.215f,.13f),
                ComicTeal, () => Navigate("store"), 34, lightText: true);
            string notice = string.IsNullOrEmpty(message)
                ? sandbox ? "EDITOR SANDBOX  ·  NO REAL PAYMENT" : "REFERENCE PRICES  ·  PURCHASES NOT OPEN"
                : message;
            var noticePlate = StorePlate(frame, "Coin shop status", new Vector2(.225f,.048f),
                new Vector2(.686f,.123f), ComicInk);
            StoreCaption(noticePlate, notice, new Vector2(.04f,0), new Vector2(.96f,1), 23, ComicCream);
#if UNITY_EDITOR
            StoreButton(frame, sandbox ? "EXIT TEST BILLING" : "ENABLE TEST BILLING", new Vector2(.70f,.04f),
                new Vector2(.957f,.13f), ComicCream, () => { message = ""; ToggleSettingsSandbox(); }, 28);
#endif
        }

        private void SelectStoreCar(int index)
        {
            carIndex = index;
            previewSkin = null;
            message = "";
            Draw();
        }

        private void StorePageArrow(Transform parent, float x, float yOffset, bool next, bool enabled, Action action)
        {
            var arrow = StorePlate(parent, next ? "Next catalog page" : "Previous catalog page",
                new Vector2(x,.114f + yOffset), new Vector2(x+.064f,.175f + yOffset), enabled ? StoreOrange : StoreMuted, enabled ? action : null);
            var glyph = Panel(arrow, "Chevron", Vector2.zero, Vector2.one, Color.clear);
            glyph.GetComponent<Image>().raycastTarget = false;
            var fit = glyph.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1f;
            Color ink = enabled ? ComicInk : new Color(.31f,.34f,.35f);
            for (int i = 0; i < 2; i++)
            {
                float y = i == 0 ? .63f : .37f;
                var stroke = Panel(glyph, "Chevron stroke", new Vector2(.27f,y-.075f), new Vector2(.73f,y+.075f), ink);
                stroke.GetComponent<Image>().raycastTarget = false;
                stroke.localRotation = Quaternion.Euler(0, 0, (i == 0 ? -45f : 45f) * (next ? 1f : -1f));
            }
        }

        private void StoreCarCard(Transform parent, GarageCar car, int index, bool garage, float yOffset)
        {
            int slot = index % StorePageSize;
            float x = .061f + (slot % 3) * .173f;
            float height = garage ? .189f : .233f;
            float y = (slot < 3 ? .193f + height : .182f) + yOffset;
            bool selected = index == carIndex;
            var card = StorePlate(parent, car.display_name, new Vector2(x,y), new Vector2(x+.166f,y+height),
                selected ? StoreMint : StorePaper, () => SelectStoreCar(index), selected ? ComicTeal : null);
            StoreCaption(card, car.display_name.ToUpperInvariant(), new Vector2(.038f,.775f), new Vector2(.962f,.966f), 33, ComicInk);
            VehicleArt(card, car, new Vector2(.055f,.302f), new Vector2(.945f,.765f));
            bool owned = Service.OwnsCar(car.id);
            bool equipped = owned && Service.Profile.selectedCar == car.id;
            var status = StorePlate(card, "Price or ownership", new Vector2(.10f,.058f), new Vector2(.90f,.224f), equipped ? ComicTeal : ComicInk);
            if (owned)
                StoreCaption(status, equipped ? "EQUIPPED" : "OWNED", Vector2.zero, Vector2.one, 24, ComicCream);
            else if (car.Premium)
                StoreCaption(status, $"${car.price_usd:0.00}", Vector2.zero, Vector2.one, 21, ComicCream);
            else
                StoreCredits(status, car.price_coins, 22, ComicCream, .24f, .75f);
        }

        private void StoreCarDetails(Transform frame, GarageCar car, bool garage)
        {
            var ratings = car.original_flash_stats;
            if (garage)
            {
                var stats = car.Premium
                    ? new (string label, float value)[] { ("SPEED", car.speed), ("ACCELERATION", car.acceleration),
                        ("HANDLING", car.handling), ("DURABILITY", car.durability) }
                    : new (string label, float value)[] { ("TOP SPEED", ratings?.statsTopSpeed ?? 0), ("ACCELERATION", ratings?.statsAcceleration ?? 0),
                        ("TURBO", ratings?.statsTurbo ?? 0), ("BRAKES", ratings?.statsBrakes ?? 0), ("GRIP", ratings?.statsGrip ?? 0),
                        ("SPIN SPEED", ratings?.statsSpinSpeed ?? 0), ("JUMP POWER", ratings?.statsJumpPower ?? 0) };
                string description = car.Premium ? car.specialty : assets.Car(car.id)?.description;
                if (!string.IsNullOrEmpty(description))
                    StoreCaption(frame, description, new Vector2(.618f,.411f), new Vector2(.950f,.453f), 20, ComicInk);
                // Show every Garage rating in the space above the action button.
                for (int i = 0; i < stats.Length; i++)
                    StoreStat(frame, stats[i].label, stats[i].value, .375f - i * .030f, .029f);
            }
            else
            {
                StoreStat(frame, "SPEED", car.Premium ? car.speed : ratings?.statsTopSpeed ?? 0, .355f);
                StoreStat(frame, "ACCELERATION", car.Premium ? car.acceleration : ratings?.statsAcceleration ?? 0, .296f);
                StoreStat(frame, "HANDLING", car.Premium ? car.handling : ratings?.statsGrip ?? 0, .237f);
            }
            bool owned = Service.OwnsCar(car.id);
            bool equipped = owned && Service.Profile.selectedCar == car.id;
            bool ready = assets.Car(car.id)?.racePrefab;
            bool accountRequired = !owned && Service.AccountUnlocksRequireServer;
            bool canAct = !equipped && !accountRequired && (owned ? ready : car.Premium ? sandbox : ready);
            var action = StorePlate(frame, "Car action", new Vector2(.612f,.113f), new Vector2(.947f,garage ? .190f : .221f),
                canAct ? StoreOrange : StoreMuted,
                canAct ? () =>
                {
                    if (!owned && car.Premium) { Paid(car.iap_product_id); return; }
                    bool success = owned ? Service.Equip(car.id, Service.SelectedSkin(car.id), out message) :
                        Service.BuyCar(car.id, out message);
                    if (success) message = "Saved.";
                    Draw();
                } : null);

            if (!owned && !car.Premium && ready)
            {
                StoreCaption(action, accountRequired ? "ACCOUNT REQUIRED" : "BUY", new Vector2(.02f,0f),
                    new Vector2(.53f,1f), accountRequired ? 27 : 60, canAct ? ComicCream : ComicInk);
                StoreCredits(action, car.price_coins, 50, canAct ? ComicCream : ComicInk, .54f, .95f);
            }
            else
            {
                string label = equipped ? "EQUIPPED" : owned ? (ready ? "EQUIP" : "OWNED") :
                    accountRequired ? "ACCOUNT REQUIRED" : car.Premium ? $"BUY  ${car.price_usd:0.00}" : "UNAVAILABLE";
                StoreCaption(action, label, new Vector2(.03f,0f), new Vector2(.97f,1f), 56, canAct ? ComicCream : ComicInk);
            }
        }

        private void StoreStat(Transform frame, string label, float value, float y, float height = .052f)
        {
            StoreCaption(frame, label, new Vector2(.618f,y), new Vector2(.745f,y+height), 27, ComicInk, TextAnchor.MiddleLeft);
            var track = StorePlate(frame, label + " rating", new Vector2(.745f,y+height*.18f), new Vector2(.899f,y+height*.86f), ComicInk);
            const int segments = 10;
            for (int i = 0; i < segments; i++)
            {
                float left = (i + .12f) / segments;
                float right = (i + .88f) / segments;
                var slot = Panel(track, "Rating segment", new Vector2(left,.17f), new Vector2(right,.83f), new Color(.58f,.65f,.65f));
                slot.GetComponent<Image>().raycastTarget = false;
                float amount = Mathf.Clamp01(value - i);
                if (amount > 0f)
                    Panel(slot, "Rating fill", Vector2.zero, new Vector2(amount,1), Color.Lerp(ComicTeal, StoreMint, .35f + i*.052f))
                        .GetComponent<Image>().raycastTarget = false;
            }
            StoreCaption(frame, value.ToString("0.#") + "/10", new Vector2(.902f,y), new Vector2(.950f,y+height), 24, ComicInk);
        }

        private void StoreSkins(Transform frame, GarageCar car)
        {
            var available = car.Premium || assets.HasCompositePreview(car.id, "default") ||
                (assets.modernVisuals && assets.modernVisuals.Car(car.id) != null)
                ? car.skins : car.skins.Take(1).Concat(car.originalPaints).ToArray();
            float rowHeight = .288f / Mathf.Max(available.Length, 1);
            for (int i = 0; i < available.Length; i++)
            {
                var skin = available[i];
                float y = .405f - (i+1)*rowHeight;
                bool owned = Service.OwnsSkin(car.id, skin.id);
                bool equipped = owned && Service.Profile.selectedCar == car.id && Service.SelectedSkin(car.id) == skin.id;
                bool hasArt = assets.PreviewSkin(car.id, skin.id);
                bool canEquip = assets.Car(car.id)?.racePrefab;
                var row = StorePlate(frame, skin.name, new Vector2(.616f,y), new Vector2(.942f,y+rowHeight-.002f),
                    previewSkin == skin.id ? StoreMint : StorePaper, () => { previewSkin = skin.id; message = ""; Draw(); });
                StoreCaption(row, skin.name.ToUpperInvariant(), new Vector2(.02f,0), new Vector2(.57f,1), 18, ComicInk, TextAnchor.MiddleLeft);
                string price = skin.currency == "USD" ? $"${skin.price:0.00}" : $"{skin.price:N0}";
                bool accountRequired = !owned && Service.AccountUnlocksRequireServer;
                string label = !hasArt ? "UNAVAILABLE" : equipped ? "EQUIPPED" : owned ? (canEquip ? "EQUIP" : "OWNED") :
                    accountRequired ? "ACCOUNT REQUIRED" :
                    skin.price > 0 ? "BUY  " + price : "INCLUDED";
                bool enabled = !equipped && !accountRequired && hasArt && Service.OwnsCar(car.id) &&
                    (owned ? canEquip : skin.currency != "USD" || sandbox);
                StoreButton(row, label, new Vector2(.59f,.04f), new Vector2(.98f,.96f), StoreOrange, () =>
                {
                    if (!owned && skin.currency == "USD") { Paid(skin.iap_product_id); return; }
                    if (owned) Service.Equip(car.id, skin.id, out message);
                    else Service.BuySkin(car.id, skin.id, out message);
                    previewSkin = skin.id;
                    Draw();
                }, 17, enabled);
            }
        }

        private void StoreUpgrades(Transform frame, GarageCar car)
        {
            var settings = Service.Settings;
            for (int i = 0; i < settings.upgradeCategories.Length; i++)
            {
                string category = settings.upgradeCategories[i];
                int level = Service.UpgradeLevel(car.id, category);
                int max = settings.upgradeCosts.Length;
                float y = .346f-i*.065f;
                var row = StorePlate(frame, category, new Vector2(.616f,y), new Vector2(.942f,y+.056f), StorePaper);
                StoreCaption(row, $"{category.ToUpperInvariant()}   {level}/{max}", new Vector2(.02f,0), new Vector2(.56f,1), 19, ComicInk, TextAnchor.MiddleLeft);
                StoreButton(row, level >= max ? "MAX" : $"BUY  {settings.upgradeCosts[level]:N0}", new Vector2(.59f,.04f), new Vector2(.98f,.96f),
                    StoreOrange, () => { Service.BuyUpgrade(car.id, category, out message); Draw(); },
                    18, !Service.AccountUnlocksRequireServer && settings.enableUpgradePurchases && Service.OwnsCar(car.id) && level < max);
            }
            if (!settings.enableUpgradePurchases)
                StoreCaption(frame, "UPGRADES NOT AVAILABLE YET", new Vector2(.615f,.095f), new Vector2(.942f,.137f), 18, ComicInk);
        }

        private void StoreCredits(Transform parent, int amount, int size, Color textColor, float left, float right)
        {
            var coin = Resources.Load<Texture2D>("RRFrontend/RallyComicCoin");
            float width = (right - left) * .26f;
            if (coin)
            {
                var slot = Panel(parent, "Coin slot", new Vector2(left,.06f), new Vector2(left + width,.94f), Color.clear);
                slot.GetComponent<Image>().raycastTarget = false;
                var icon = MainMenuArtwork(slot, "Gold star coin", coin, Vector2.zero, Vector2.one);
                icon.raycastTarget = false;
                var fit = icon.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio = 1f;
            }
            StoreCaption(parent, amount.ToString("N0"), new Vector2(left + width,.03f),
                new Vector2(right,.97f), size, textColor);
        }

        private TextMeshProUGUI StoreCaption(Transform parent, string text, Vector2 min, Vector2 max, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var caption = ComicCaption(parent, text, min, max, size, color, anchor);
            if (!storeFont)
            {
                var font = Resources.Load<Font>("RRFrontend/BarlowCondensed-ExtraBoldItalic");
                if (font) storeFont = TMP_FontAsset.CreateFontAsset(font);
            }
            if (storeFont)
            {
                caption.font = storeFont;
                caption.fontStyle = FontStyles.Normal;
            }
            return caption;
        }

        private void StoreButton(Transform parent, string label, Vector2 min, Vector2 max, Color fill, Action action, int size,
            bool enabled = true, bool lightText = false)
        {
            var plate = StorePlate(parent, label, min, max, enabled ? fill : StoreMuted, enabled ? action : null);
            StoreCaption(plate, label, new Vector2(.022f,0f), new Vector2(.978f,1f), size, lightText ? ComicCream : ComicInk);
        }

        private RectTransform StorePlate(Transform parent, string name, Vector2 min, Vector2 max, Color fill, Action action = null,
            Color? accent = null)
        {
            var border = ComicShape(parent, name, min, max, ComicInk, .10f);
            var backing = accent.HasValue
                ? ComicShape(border.rectTransform, "Selection trim", new Vector2(.012f,.014f), new Vector2(.988f,.986f), accent.Value, .10f)
                : border;
            var face = ComicShape(backing.rectTransform, "Paper face", new Vector2(.016f,.035f), new Vector2(.984f,.965f), fill, .10f);
            if (action != null)
            {
                border.raycastTarget = true;
                var button = border.gameObject.AddComponent<Button>();
                button.targetGraphic = face;
                var colors = button.colors;
                colors.highlightedColor = Color.white;
                colors.pressedColor = new Color(.84f,.84f,.84f);
                button.colors = colors;
                button.onClick.AddListener(() => action());
            }
            return face.rectTransform;
        }
    }
}
