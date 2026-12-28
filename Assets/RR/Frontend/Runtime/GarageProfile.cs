using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace RR.Frontend
{
    [Serializable] public class CampaignRecord
    {
        public int level, bestPlace, bestCoins, coinTotal, bestEarnings;
        public float bestSeconds;
        public bool allCoins;
    }
    [Serializable] public class EquippedSkin { public string car, skin; }
    [Serializable] public class CarUpgrade { public string car, category; public int level; }
    [Serializable] public class PurchaseProof
    {
        public string product, transaction, account, payload, signature;
        public bool editorSandbox;
    }
    [Serializable] public class GarageProfile
    {
        public int version = 1, coins, highestLevel = 1;
        public int completedRacesInAdCycle;
        public string selectedCar = "morris";
        public bool music = true, effects = true;
        public List<string> cars = new List<string> {"morris"};
        public List<string> skins = new List<string>();
        public List<string> pendingAccountCarUnlocks = new List<string>();
        public bool campaignComplete;
        public List<CampaignRecord> campaignRecords = new();
        public List<string> rewards = new List<string>();
        public List<EquippedSkin> equippedSkins = new List<EquippedSkin>();
        public List<CarUpgrade> upgrades = new List<CarUpgrade>();
        public List<PurchaseProof> purchases = new List<PurchaseProof>();
    }
    public interface IProfileStore { GarageProfile Load(); void Save(GarageProfile profile); }
    public sealed class GarageFileStore : IProfileStore
    {
        [Serializable] private class Envelope { public string json, sha256; }
        private readonly string path;
        private bool blocked;
        private bool recoveredFromBackup;
        public GarageFileStore(string path) { this.path = path; }
        private static string Hash(string text)
        {
            using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(text)));
        }
        private GarageProfile Read(string file)
        {
            var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(file));
            if (envelope == null || Hash(envelope.json) != envelope.sha256) throw new IOException("Garage save checksum mismatch.");
            var profile = JsonUtility.FromJson<GarageProfile>(envelope.json);
            if (profile == null || profile.version != 1 || profile.coins < 0) throw new IOException("Unsupported or invalid garage save.");
            return profile;
        }
        public GarageProfile Load()
        {
            if (!File.Exists(path) && !File.Exists(path + ".bak")) return new GarageProfile();
            try { return Read(path); }
            catch (Exception original)
            {
                try
                {
                    var profile = Read(path + ".bak");
                    recoveredFromBackup = true;
                    return profile;
                }
                catch { blocked = true; throw new IOException("Both garage saves are unreadable. Files have been preserved.", original); }
            }
        }
        public void Save(GarageProfile profile)
        {
            if (blocked) throw new IOException("Save disabled to preserve damaged profile files.");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var json = JsonUtility.ToJson(profile);
            var temporary = path + ".tmp";
            var backup = path + ".bak";
            File.WriteAllText(temporary, JsonUtility.ToJson(new Envelope {json = json, sha256 = Hash(json)}), Encoding.UTF8);
#if UNITY_ANDROID && !UNITY_EDITOR
            // Android emulated storage can reject File.Replace's backup operation.
            // Copy the old profile to a staged backup, then rename within the same directory.
            if (File.Exists(path) && !recoveredFromBackup)
            {
                var temporaryBackup = backup + ".tmp";
                File.Copy(path, temporaryBackup, true);
                Rename(temporaryBackup, backup);
            }
            Rename(temporary, path);
#else
            if (File.Exists(path)) File.Replace(temporary, path, recoveredFromBackup ? null : backup);
            else File.Move(temporary, path);
#endif
            recoveredFromBackup = false;
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("libc", EntryPoint = "rename", SetLastError = true)]
        private static extern int RenameFile(string source, string destination);

        private static void Rename(string source, string destination)
        {
            if (RenameFile(source, destination) != 0)
                throw new IOException($"Could not replace garage save (errno {System.Runtime.InteropServices.Marshal.GetLastWin32Error()}).");
        }
#endif
    }
    public sealed class GarageService
    {
        public readonly GarageCatalog Catalog;
        public readonly GarageSettings Settings;
        public GarageProfile Profile { get; private set; }
        private readonly IProfileStore store;
        private readonly Func<string, string, bool> artAvailable;
        private readonly Func<PurchaseProof, bool> verifyProof;
        public bool AccountUnlocksRequireServer { get; }
        public event Action Changed;
        public GarageService(GarageCatalog catalog, GarageSettings settings, IProfileStore store,
            Func<string, string, bool> artAvailable, Func<PurchaseProof, bool> verifyProof, bool requireAccountForUnlocks = false)
        {
            Catalog = catalog; Settings = settings; this.store = store; this.artAvailable = artAvailable; this.verifyProof = verifyProof;
            AccountUnlocksRequireServer = requireAccountForUnlocks;
            Profile = store.Load();
            Profile.campaignRecords ??= new List<CampaignRecord>();
            Profile.pendingAccountCarUnlocks ??= new List<string>();
            // Retired vehicles can remain in older saves: fall back safely at runtime.
            if (Catalog.Car(Profile.selectedCar) == null) Profile.selectedCar = "morris";
        }
        private bool Commit(Action<GarageProfile> mutation, out string error)
        {
            var next = JsonUtility.FromJson<GarageProfile>(JsonUtility.ToJson(Profile));
            try { mutation(next); if (next.coins < 0) throw new InvalidOperationException("Insufficient coins."); store.Save(next); }
            catch (Exception e) { error = e.Message; return false; }
            Profile = next; error = ""; Changed?.Invoke(); return true;
        }
        private bool ProductOwned(string id) => Profile.purchases.Any(p => p.product == id && verifyProof(p));
        public bool OwnsNoAds => !string.IsNullOrEmpty(Catalog.no_ads?.iap_product_id) && ProductOwned(Catalog.no_ads.iap_product_id);
        public bool VerifiedTransaction(string product, string transaction) => Profile.purchases.Any(p => p.product == product && p.transaction == transaction && verifyProof(p));
        public bool OwnsCar(string id)
        {
            var car = Catalog.Car(id);
            return car != null && (car.Premium ? ProductOwned(car.iap_product_id) ||
                (Catalog.premium_bundle.contents.Contains(id) && ProductOwned(Catalog.premium_bundle.iap_product_id)) : id == "morris" || Profile.cars.Contains(id));
        }
        public bool OwnsSkin(string car, string skin)
        {
            var entry = Catalog.Car(car)?.Skin(skin);
            return entry != null && OwnsCar(car) && (skin == "default" || (!string.IsNullOrEmpty(entry.iap_product_id) ? ProductOwned(entry.iap_product_id) : Profile.skins.Contains(GarageCatalog.SkinKey(car, skin))));
        }
        public string SelectedSkin(string id) => Profile.equippedSkins.FirstOrDefault(s => s.car == id)?.skin ?? "default";
        public bool BuyCar(string id, out string error)
        {
            if (!CanSpendLocalCoins(out error)) return false;
            var c = Catalog.Car(id);
            if (c == null || c.Premium || OwnsCar(id)) { error = "Car is unavailable or already owned."; return false; }
            if (!artAvailable(id, "default")) { error = "Car artwork is missing."; return false; }
            return Commit(p => {p.coins -= c.price_coins; p.cars.Add(id);}, out error);
        }
        public bool BuySkin(string car, string skin, out string error)
        {
            if (!CanSpendLocalCoins(out error)) return false;
            var s = Catalog.Car(car)?.Skin(skin);
            if (s == null || s.unlock_method != "coins" || !OwnsCar(car) || OwnsSkin(car, skin)) { error = "Own the car first; skin must be an unowned coin skin."; return false; }
            if (!artAvailable(car, skin)) { error = "Skin artwork is missing."; return false; }
            return Commit(p => {p.coins -= checked((int)s.price); p.skins.Add(GarageCatalog.SkinKey(car, skin));}, out error);
        }
        public bool Equip(string car, string skin, out string error)
        {
            if (!OwnsSkin(car, skin) || !artAvailable(car, skin)) { error = "Own this car and skin with available artwork before equipping."; return false; }
            return Commit(p => {p.selectedCar = car; p.equippedSkins.RemoveAll(s => s.car == car); p.equippedSkins.Add(new EquippedSkin {car = car, skin = skin});}, out error);
        }
        public int UpgradeLevel(string car, string category) => Profile.upgrades.FirstOrDefault(u => u.car == car && u.category == category)?.level ?? 0;
        public bool BuyUpgrade(string car, string category, out string error)
        {
            if (!CanSpendLocalCoins(out error)) return false;
            int level = UpgradeLevel(car, category);
            if (!Settings.enableUpgradePurchases || !OwnsCar(car) || !Settings.upgradeCategories.Contains(category) || level >= Settings.upgradeCosts.Length)
            { error = "Upgrade purchases are disabled pending physics validation, or this upgrade is unavailable."; return false; }
            return Commit(p => {p.coins -= Settings.upgradeCosts[level]; p.upgrades.RemoveAll(u => u.car == car && u.category == category); p.upgrades.Add(new CarUpgrade {car = car, category = category, level = level + 1});}, out error);
        }
        private bool CanSpendLocalCoins(out string error)
        {
            error = AccountUnlocksRequireServer ? "A verified account is required to buy or unlock items." : "";
            return !AccountUnlocksRequireServer;
        }

        private void RecordEarnedCar(GarageProfile profile, GarageCar car)
        {
            if (car == null || car.Premium || profile.cars.Contains(car.id)) return;
            if (!AccountUnlocksRequireServer)
                profile.cars.Add(car.id);
            else if (!profile.pendingAccountCarUnlocks.Contains(car.id))
                profile.pendingAccountCarUnlocks.Add(car.id);
        }
        public bool ClaimReward(string claim, int coins, int unlockedLevel, out string error)
        {
            if (string.IsNullOrEmpty(claim) || coins < 0 || Profile.rewards.Contains(claim)) { error = "Reward is invalid or already claimed."; return false; }
            return Commit(p => {p.coins = checked(p.coins + coins); p.highestLevel = Math.Max(p.highestLevel, Math.Min(24, unlockedLevel)); p.rewards.Add(claim);}, out error);
        }
        public CampaignRecord RecordFor(int level) => Profile.campaignRecords.Find(entry => entry.level == level);
        public bool MissionCleared(int level, bool bonus) => Profile.rewards.Contains($"campaign:{level}:{(bonus ? "bonus" : "clear")}");

        public bool FinishCampaignRace(string run, CampaignStage stage, int place, float bonusProgress,
            int raceCoins, out int award, out string error, float seconds = 0, int pickups = 0, int coinTotal = 0, int racers = 0)
        {
            award = 0;
            if (stage == null || stage.Level > Profile.highestLevel || place <= 0 || raceCoins < 0 ||
                string.IsNullOrEmpty(run) || Profile.rewards.Contains(run))
            {
                error = "Race result is unavailable or already saved.";
                return false;
            }
            bool qualified = stage.Qualifies(place);
            string bonusKey = $"campaign:{stage.Level}:bonus";
            bool newBonus = stage.BonusQualifies(bonusProgress) && !Profile.rewards.Contains(bonusKey);
            int total = checked(raceCoins + GarageCampaign.PlacePrize(place) +
                (newBonus ? stage.BonusCoins : 0));
            if (!Commit(p =>
            {
                p.coins = checked(p.coins + total);
                p.rewards.Add(run);
                p.completedRacesInAdCycle = p.completedRacesInAdCycle == 1 ? 0 : 1;
                var record = p.campaignRecords.Find(entry => entry.level == stage.Level);
                if (record == null)
                {
                    record = new CampaignRecord { level = stage.Level };
                    p.campaignRecords.Add(record);
                }
                record.bestEarnings = Math.Max(record.bestEarnings, total);
                if (record.bestPlace == 0 || place < record.bestPlace) record.bestPlace = place;
                if (seconds > 0 && !float.IsInfinity(seconds) && (record.bestSeconds <= 0 || seconds < record.bestSeconds))
                    record.bestSeconds = seconds;
                // The Flash game excludes last-place runs from its coin record.
                if (coinTotal > 0 && racers > 1 && place < racers)
                {
                    record.coinTotal = coinTotal;
                    record.bestCoins = Math.Max(record.bestCoins, Math.Clamp(pickups, 0, coinTotal));
                    record.allCoins |= pickups >= coinTotal;
                }
                if (qualified)
                {
                    if (stage.Next > 0) p.highestLevel = Math.Max(p.highestLevel, stage.Next);
                    else p.campaignComplete = true;
                    string completed = $"campaign:{stage.Level}:clear";
                    if (!p.rewards.Contains(completed)) p.rewards.Add(completed);
                    if (stage.Level == 18) RecordEarnedCar(p, Catalog.Car("legendary"));
                }
                if (newBonus)
                {
                    p.rewards.Add(bonusKey);
                    var car = Catalog.Car(stage.BonusCar);
                    RecordEarnedCar(p, car);
                }
            }, out error)) return false;
            award = total;
            return true;
        }
        public bool AcceptPurchase(PurchaseProof proof, out string error)
        {
            if (proof == null || string.IsNullOrEmpty(proof.transaction) || !Catalog.Products.Contains(proof.product) || !verifyProof(proof)) { error = "Purchase entitlement was not verified."; return false; }
            if (Profile.purchases.Any(p => p.transaction == proof.transaction)) { error = "Transaction already recorded."; return false; }
            if (ProductOwned(proof.product)) { error = "Non-consumable product already owned."; return false; }
            var skinCar = Catalog.Cars.FirstOrDefault(c => c.skins.Any(s => s.iap_product_id == proof.product));
            if (skinCar != null && !OwnsCar(skinCar.id)) { error = "Car ownership is required before purchasing skins."; return false; }
            return Commit(p => p.purchases.Add(proof), out error);
        }
#if UNITY_EDITOR
        internal bool AcceptMockCoinPack(PurchaseProof proof, GarageCoinPack pack, out string error)
        {
            if (proof == null || !proof.editorSandbox || string.IsNullOrEmpty(proof.transaction) ||
                pack == null || Catalog.CoinPack(proof.product) != pack || !verifyProof(proof))
            {
                error = "Coin pack test purchase was not verified.";
                return false;
            }
            if (Profile.purchases.Any(purchase => purchase.transaction == proof.transaction))
            {
                error = "Transaction already recorded.";
                return false;
            }
            return Commit(profile =>
            {
                profile.coins = checked(profile.coins + pack.coins);
                profile.purchases.Add(proof);
            }, out error);
        }
#endif
        public bool SetAudio(bool music, bool effects, out string error) => Commit(p => {p.music = music; p.effects = effects;}, out error);
    }
}
