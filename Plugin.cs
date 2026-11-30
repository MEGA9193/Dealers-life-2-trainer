using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;

namespace DL2Trainer
{
    [BepInPlugin("local.dl2trainer", "Dealer's Life 2 Trainer", "3.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        private bool showGui = false;
        private string cashInput = "999999999";
        private string dayInput = "100";
        private string statusMessage = "";
        private bool autoAccept = false;
        private int selectedTab = 0;
        private readonly string[] tabNames = { "Ekonomi", "Oyuncu", "Dukkan", "Urunler", "Gun/Musteri", "Urun Ver", "Ekstra", "Gelismis", "Bolge/Zorluk" };

        private bool neverLose = false;
        private bool speedControlEnabled = false;
        private float gameSpeed = 1f;
        private bool autoWinAuction = false;
        private FieldInfo taskLifeFieldInfo;
        private FieldInfo auctionBidButtonFieldInfo;
        private FieldInfo auctionIsPgWinningFieldInfo;

        private ConfigEntry<bool> neverLoseConfig;
        private ConfigEntry<bool> autoAcceptConfig;
        private ConfigEntry<bool> speedControlConfig;
        private ConfigEntry<float> gameSpeedConfig;
        private ConfigEntry<bool> autoWinAuctionConfig;

        private FieldInfo cashFieldInfo;
        private FieldInfo dayFieldInfo;
        private FieldInfo estimatedPriceFieldInfo;
        private FieldInfo expertChargesFieldInfo;
        private FieldInfo brainwasherChargesFieldInfo;
        private FieldInfo charismaFieldInfo;
        private FieldInfo competenceFieldInfo;
        private FieldInfo insightFieldInfo;
        private FieldInfo luckFieldInfo;
        private FieldInfo reputationFieldInfo;
        private FieldInfo dealButtonFieldInfo;

        private Rect windowRect = new Rect(40, 40, 480, 520);
        private int frameCounter = 0;

        private List<BaseItem> itemCatalog;
        private string itemSearch = "";
        private Vector2 itemScrollPos;

        private List<BaseShop> shopCatalog;
        private Vector2 shopScrollPos;
        private FieldInfo difficultyFieldInfo;

        private void Awake()
        {
            Logger.LogInfo("DL2Trainer loaded. Press Ctrl+F9 to toggle the menu.");

            Config.SaveOnConfigSet = false;
            neverLoseConfig = Config.Bind("Ayarlar", "AslaKaybetme", false, "Bakiye negatife dusmesin");
            autoAcceptConfig = Config.Bind("Ayarlar", "OtomatikKabul", false, "Musteri tekliflerini otomatik kabul et");
            speedControlConfig = Config.Bind("Ayarlar", "HizKontrolu", false, "Oyun hizi kontrolu acik mi");
            gameSpeedConfig = Config.Bind("Ayarlar", "OyunHizi", 1f, "Time.timeScale degeri");
            autoWinAuctionConfig = Config.Bind("Ayarlar", "OtoKazanAcikArtirma", false, "Acik artirmayi otomatik kazan");

            neverLose = neverLoseConfig.Value;
            autoAccept = autoAcceptConfig.Value;
            speedControlEnabled = speedControlConfig.Value;
            gameSpeed = gameSpeedConfig.Value;
            autoWinAuction = autoWinAuctionConfig.Value;
        }

        private void OnDestroy()
        {
            SaveSettings();
        }

        private void OnApplicationQuit()
        {
            SaveSettings();
        }

        private void SaveSettings()
        {
            try
            {
                neverLoseConfig.Value = neverLose;
                autoAcceptConfig.Value = autoAccept;
                speedControlConfig.Value = speedControlEnabled;
                gameSpeedConfig.Value = gameSpeed;
                autoWinAuctionConfig.Value = autoWinAuction;
                Config.Save();
            }
            catch (Exception ex)
            {
                Logger.LogWarning("Settings save error: " + ex.Message);
            }
        }

        private void Update()
        {
            frameCounter++;
            if (frameCounter % 300 == 0)
            {
                Logger.LogInfo("DL2Trainer heartbeat, frame " + frameCounter);
            }

            try
            {
                bool ctrlHeld = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                if (ctrlHeld && Input.GetKeyDown(KeyCode.F9))
                {
                    showGui = !showGui;
                }
            }
            catch (Exception ex)
            {
                Logger.LogWarning("Legacy Input unavailable: " + ex.Message);
            }

            if (autoAccept)
            {
                TryAutoAccept();
            }

            if (neverLose)
            {
                TryPreventBankruptcy();
            }

            if (speedControlEnabled)
            {
                Time.timeScale = gameSpeed;
            }

            if (autoWinAuction)
            {
                TryAutoWinAuction();
            }
        }

        private void OnGUI()
        {
            Event e = Event.current;
            if (e != null && e.type == EventType.KeyDown && e.keyCode == KeyCode.F9 && (e.control || e.command))
            {
                showGui = !showGui;
                e.Use();
            }

            if (!showGui)
            {
                return;
            }

            windowRect = GUILayout.Window(918273, windowRect, DrawWindow, "Dealer's Life 2 Trainer (Ctrl+F9)");
        }

        private void DrawWindow(int id)
        {
            GUILayout.Label(GetGameInfoText());
            GUILayout.Space(6);

            selectedTab = GUILayout.Toolbar(selectedTab, tabNames);
            GUILayout.Space(8);

            switch (selectedTab)
            {
                case 0: DrawEconomyTab(); break;
                case 1: DrawPlayerTab(); break;
                case 2: DrawShopTab(); break;
                case 3: DrawItemsTab(); break;
                case 4: DrawDayCustomerTab(); break;
                case 5: DrawItemGiverTab(); break;
                case 6: DrawExtraTab(); break;
                case 7: DrawAdvancedTab(); break;
                case 8: DrawDistrictTab(); break;
            }

            GUILayout.Space(10);
            if (!string.IsNullOrEmpty(statusMessage))
            {
                GUILayout.Label(statusMessage);
            }

            GUI.DragWindow(new Rect(0, 0, 10000, 24));
        }

        // ---------- Tabs ----------

        private void DrawEconomyTab()
        {
            GUILayout.Label("Para (Cash):");
            GUILayout.BeginHorizontal();
            cashInput = GUILayout.TextField(cashInput, GUILayout.Width(200));
            if (GUILayout.Button("Ayarla")) SetCash();
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+10.000")) AddCash(10000);
            if (GUILayout.Button("+100.000")) AddCash(100000);
            if (GUILayout.Button("+1.000.000")) AddCash(1000000);
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            if (GUILayout.Button("Tum Kredileri Sil (Loans Clear)")) ClearLoans();
        }

        private void DrawPlayerTab()
        {
            if (GUILayout.Button("Tum Ozellikleri Maksimuma Cikar (Charisma/Competence/Insight/Luck = 10)"))
                MaxPlayerStats();

            GUILayout.Space(6);
            if (GUILayout.Button("Reputation'u 100 Yap")) SetReputation(100);
        }

        private void DrawShopTab()
        {
            if (GUILayout.Button("Stok Alanini Artir (999)")) SetShopField("InventorySlots", 999);
            if (GUILayout.Button("Calisan Slotunu Artir (999)")) SetShopField("EmployeeSlots", 999);
            if (GUILayout.Button("Musteri Slotunu Artir (20)")) SetShopField("CustomerSlots", 20);

            GUILayout.Space(6);
            if (GUILayout.Button("Kira / Haftalik Maliyeti Sifirla"))
            {
                SetShopField("RentCost", 0);
                SetShopField("WeeklyCost", 0);
            }

            GUILayout.Space(6);
            if (GUILayout.Button("Expert + Brainwasher Sarjlarini Doldur (99)")) FillCharges(99);
        }

        private void DrawItemsTab()
        {
            if (GUILayout.Button("Tum Urunleri Degerle ve Sahteligi Goster")) RevealAllItems();
            if (GUILayout.Button("Tum Urunleri Onar (Very Good)")) RepairAllItems();
        }

        private void DrawDayCustomerTab()
        {
            if (GUILayout.Button("Gunu Atla (Skip Day)")) SkipDay();

            GUILayout.Space(6);
            GUILayout.Label("Belirli bir gune zipla:");
            GUILayout.BeginHorizontal();
            dayInput = GUILayout.TextField(dayInput, GUILayout.Width(100));
            if (GUILayout.Button("Zipla")) JumpToDay();
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            autoAccept = GUILayout.Toggle(autoAccept, "Musteri tekliflerini otomatik kabul et");

            GUILayout.Space(10);
            if (GUILayout.Button("Musteri Kuyrugunu Doldur (Yuksek Odeyen)")) FillCustomerQueue();
        }

        private void DrawItemGiverTab()
        {
            Game game = GetGame();
            if (game == null)
            {
                GUILayout.Label("Once bir oyun yukle.");
                return;
            }

            EnsureItemCatalogLoaded();

            GUILayout.Label("Ara:");
            itemSearch = GUILayout.TextField(itemSearch, GUILayout.Width(300));

            IEnumerable<BaseItem> filtered = itemCatalog;
            if (!string.IsNullOrEmpty(itemSearch))
            {
                string lower = itemSearch.ToLowerInvariant();
                filtered = itemCatalog.Where(bi =>
                {
                    try { return bi.Name.ToLowerInvariant().Contains(lower); }
                    catch { return false; }
                });
            }

            List<BaseItem> list = filtered.Take(150).ToList();

            itemScrollPos = GUILayout.BeginScrollView(itemScrollPos, GUILayout.Height(300));
            foreach (BaseItem baseItem in list)
            {
                GUILayout.BeginHorizontal();
                string displayName;
                try { displayName = baseItem.Name; } catch { displayName = "Item#" + baseItem.Id; }
                GUILayout.Label($"#{baseItem.Id} {displayName} ({baseItem.Price})", GUILayout.Width(330));
                if (GUILayout.Button("Ver", GUILayout.Width(60)))
                {
                    GiveItemToSelf(baseItem.Id);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            GUILayout.Label($"Gosterilen: {list.Count} / Toplam: {itemCatalog.Count}");
        }

        private void DrawExtraTab()
        {
            GUILayout.Label("Calisan Ver (Hire Free Employee):");
            GUILayout.BeginHorizontal();
            foreach (EmployeeType type in new[] { EmployeeType.ANALYST, EmployeeType.CLERK, EmployeeType.LUCKY_GUY, EmployeeType.PROFILER })
            {
                if (GUILayout.Button(type.ToString())) GiveEmployee(type);
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            foreach (EmployeeType type in new[] { EmployeeType.ADVERTISER, EmployeeType.BOUNCER, EmployeeType.EXPERT, EmployeeType.RESTORER })
            {
                if (GUILayout.Button(type.ToString())) GiveEmployee(type);
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            foreach (EmployeeType type in new[] { EmployeeType.BRAINWASHER, EmployeeType.FORGER, EmployeeType.TREASURE_HUNTER })
            {
                if (GUILayout.Button(type.ToString())) GiveEmployee(type);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            if (GUILayout.Button("Tum Ev Esyalarini Ac (Ev/Araba/Bahce/Arkaplan)")) UnlockAllHomeItems();

            GUILayout.Space(16);
            GUI.color = Color.yellow;
            if (GUILayout.Button("HEPSINI YAP (GOD MODE)", GUILayout.Height(40)))
            {
                GodMode();
            }
            GUI.color = Color.white;
        }

        private void DrawAdvancedTab()
        {
            neverLose = GUILayout.Toggle(neverLose, "Asla Kaybetme (iflas edemezsin)");

            GUILayout.Space(10);
            if (GUILayout.Button("Mevcut Tum Calisanlari Maxla (Level 5)")) MaxAllEmployees();

            GUILayout.Space(10);
            if (GUILayout.Button("Aktif Tum Gorevleri (Restore/Forge/Estimate) Aninda Bitir")) FinishAllTasks();

            GUILayout.Space(16);
            speedControlEnabled = GUILayout.Toggle(speedControlEnabled, "Oyun Hizini Kontrol Et");
            if (speedControlEnabled)
            {
                GUILayout.Label($"Hiz: {gameSpeed:0.00}x");
                gameSpeed = GUILayout.HorizontalSlider(gameSpeed, 0.1f, 5f);
                if (GUILayout.Button("1x'e Sifirla")) gameSpeed = 1f;
            }
            else
            {
                Time.timeScale = 1f;
            }

            GUILayout.Space(16);
            if (GUILayout.Button("Hazine Avcisi Gorevini Aninda Basarili Yap")) ForceTreasureHunterSuccess();
            if (GUILayout.Button("Tum Ozel Karakterleri Ac")) UnlockAllSpecialCharacters();
            if (GUILayout.Button("Olumsuz Encounter Etkilerini Temizle")) ClearNegativeEncounterEffects();

            GUILayout.Space(16);
            autoWinAuction = GUILayout.Toggle(autoWinAuction, "Acik Artirmayi Otomatik Kazan (acik artirma ekraninda otomatik teklif verir)");

            GUILayout.Space(16);
            if (GUILayout.Button("Save Dosyalarini Yedekle")) BackupSaveFiles();

            GUILayout.Space(10);
            if (GUILayout.Button("Ayarlari Simdi Kaydet")) SaveSettings();
        }

        private void DrawDistrictTab()
        {
            Game game = GetGame();
            if (game == null)
            {
                GUILayout.Label("Once bir oyun yukle.");
                return;
            }

            GUILayout.Label("Zorluk Seviyesi:");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("EASY")) SetDifficulty(DifficultyLevel.EASY);
            if (GUILayout.Button("NORMAL")) SetDifficulty(DifficultyLevel.NORMAL);
            if (GUILayout.Button("HARD")) SetDifficulty(DifficultyLevel.HARD);
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.Label("Dukkan / Bolge Degistir (ucretsiz):");

            if (shopCatalog == null)
            {
                try
                {
                    shopCatalog = DatabaseManager.Instance.DataService.GetAllBaseShop().OrderBy(s => s.Id).ToList();
                }
                catch (Exception ex)
                {
                    shopCatalog = new List<BaseShop>();
                    statusMessage = "Dukkan listesi yuklenemedi: " + ex.Message;
                    Logger.LogError(ex);
                }
            }

            shopScrollPos = GUILayout.BeginScrollView(shopScrollPos, GUILayout.Height(260));
            foreach (BaseShop baseShop in shopCatalog)
            {
                GUILayout.BeginHorizontal();
                string name;
                try { name = baseShop.Name; } catch { name = "Shop#" + baseShop.Id; }
                GUILayout.Label($"#{baseShop.Id} {name} ({baseShop.District})", GUILayout.Width(330));
                if (GUILayout.Button("Gec", GUILayout.Width(60)))
                {
                    BuyShop(baseShop);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
        }

        // ---------- Helpers ----------

        private string GetGameInfoText()
        {
            Game game = GetGame();
            if (game == null) return "Oyun yuklenmedi (ana menude olabilirsin).";
            return $"Gun: {game.Day}   Para: {game.Cash}   Rep: {game.Player.Reputation}";
        }

        private Game GetGame()
        {
            if (GameManager.Instance == null) return null;
            return GameManager.Instance.Game;
        }

        private FieldInfo GetPrivateField(Type type, string name, ref FieldInfo cache)
        {
            if (cache == null) cache = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            return cache;
        }

        private void EnsureItemCatalogLoaded()
        {
            if (itemCatalog != null) return;
            try
            {
                itemCatalog = DatabaseManager.Instance.DataService.GetAllBaseItem().OrderBy(bi => bi.Id).ToList();
            }
            catch (Exception ex)
            {
                itemCatalog = new List<BaseItem>();
                statusMessage = "Katalog yuklenemedi: " + ex.Message;
                Logger.LogError(ex);
            }
        }

        private void SetCash()
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }
                long amount = long.Parse(cashInput.Trim());
                var field = GetPrivateField(typeof(Game), "cash", ref cashFieldInfo);
                if (field == null) { statusMessage = "cash alani bulunamadi."; return; }
                object safeLongBoxed = Activator.CreateInstance(typeof(SafeLong), new object[] { amount });
                field.SetValue(game, safeLongBoxed);
                statusMessage = $"Para {amount} olarak ayarlandi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void AddCash(long amount)
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }
                game.EarnFromShop(amount);
                statusMessage = $"+{amount} eklendi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void ClearLoans()
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }
                int count = game.Loans.Count;
                game.Loans.Clear();
                statusMessage = $"{count} kredi silindi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void MaxPlayerStats()
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }
                Player player = game.Player;
                GetPrivateField(typeof(Player), "charisma", ref charismaFieldInfo)?.SetValue(player, 10);
                GetPrivateField(typeof(Player), "competence", ref competenceFieldInfo)?.SetValue(player, 10);
                GetPrivateField(typeof(Player), "insight", ref insightFieldInfo)?.SetValue(player, 10);
                GetPrivateField(typeof(Player), "luck", ref luckFieldInfo)?.SetValue(player, 10);
                statusMessage = "Tum ozellikler 10 yapildi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void SetReputation(int value)
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }
                var field = GetPrivateField(typeof(Player), "reputation", ref reputationFieldInfo);
                field?.SetValue(game.Player, value);
                statusMessage = $"Reputation {value} yapildi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void SetShopField(string propertyName, int value)
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }
                BaseShop baseShop = game.Shop.BaseShop;
                PropertyInfo prop = typeof(BaseShop).GetProperty(propertyName);
                prop.SetValue(baseShop, value);
                statusMessage = $"{propertyName} = {value} yapildi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void FillCharges(int value)
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }
                Shop shop = game.Shop;
                GetPrivateField(typeof(Shop), "expertCharges", ref expertChargesFieldInfo)?.SetValue(shop, value);
                GetPrivateField(typeof(Shop), "brainwasherCharges", ref brainwasherChargesFieldInfo)?.SetValue(shop, value);
                statusMessage = "Sarjlar dolduruldu.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void RevealAllItems()
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }
                var field = GetPrivateField(typeof(InventoryItem), "estimatedPrice", ref estimatedPriceFieldInfo);
                int count = 0;
                foreach (InventoryItem invItem in game.Shop.Inventory)
                {
                    field?.SetValue(invItem, invItem.Item.FinalPrice);
                    invItem.IdentifiedAsFake = invItem.Item.Fake;
                    count++;
                }
                statusMessage = $"{count} urun degerlendi ve sahtelik gosterildi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void RepairAllItems()
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }
                int count = 0;
                foreach (InventoryItem invItem in game.Shop.Inventory)
                {
                    invItem.Item.ItemCondition = ItemCondition.VERY_GOOD;
                    count++;
                }
                statusMessage = $"{count} urun onarildi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void SkipDay()
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }
                game.StartNewDay(true);
                statusMessage = $"Gun {game.Day} oldu.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void JumpToDay()
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }
                int targetDay = int.Parse(dayInput.Trim());
                var field = GetPrivateField(typeof(Game), "day", ref dayFieldInfo);
                field?.SetValue(game, targetDay);
                statusMessage = $"Gun {targetDay} olarak ayarlandi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void GiveItemToSelf(int baseItemId)
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }

                Item item = ItemGeneratorService.GenerateFixedItem(baseItemId);
                if (item == null) { statusMessage = "Urun olusturulamadi."; return; }

                InventoryItem invItem = new InventoryItem(item, 99, 99, false, true, false);
                game.Shop.AddInventoryItem(invItem);

                var field = GetPrivateField(typeof(InventoryItem), "estimatedPrice", ref estimatedPriceFieldInfo);
                field?.SetValue(invItem, item.FinalPrice);

                statusMessage = $"Verildi: {item.BaseItem.Name}";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void GiveEmployee(EmployeeType type)
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }

                Employee employee = new Employee();
                employee.Type = type;
                employee.Level = 5;
                employee.Generality = new Generality { Name = "Trainer", Surname = type.ToString(), Gender = Gender.M };

                game.Shop.AddEmployee(employee);
                statusMessage = $"{type} calisani eklendi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void UnlockAllHomeItems()
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }

                MyHome myHome = game.MyHome;
                int addedCount = 0;

                foreach (MyHomeBackground bg in DatabaseManager.Instance.DataService.GetAllMyHomeBackground())
                {
                    if (!myHome.IsOwnedAssetId(MyHomeAssetSlot.BACKGROUND, bg.Id))
                    {
                        myHome.AddNewOwnedAssetId(MyHomeAssetSlot.BACKGROUND, bg.Id);
                        addedCount++;
                    }
                }
                foreach (MyHomeHouse house in DatabaseManager.Instance.DataService.GetAllMyHomeHouse())
                {
                    if (!myHome.IsOwnedAssetId(MyHomeAssetSlot.HOUSE, house.Id))
                    {
                        myHome.AddNewOwnedAssetId(MyHomeAssetSlot.HOUSE, house.Id);
                        addedCount++;
                    }
                }
                foreach (MyHomeGarden garden in DatabaseManager.Instance.DataService.GetAllMyHomeGarden())
                {
                    if (!myHome.IsOwnedAssetId(MyHomeAssetSlot.GARDEN, garden.Id))
                    {
                        myHome.AddNewOwnedAssetId(MyHomeAssetSlot.GARDEN, garden.Id);
                        addedCount++;
                    }
                }
                foreach (MyHomeVehicle vehicle in DatabaseManager.Instance.DataService.GetAllMyHomeVehicle())
                {
                    if (!myHome.IsOwnedAssetId(MyHomeAssetSlot.VEHICLE, vehicle.Id))
                    {
                        myHome.AddNewOwnedAssetId(MyHomeAssetSlot.VEHICLE, vehicle.Id);
                        addedCount++;
                    }
                }

                statusMessage = $"{addedCount} ev esyasi acildi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void GodMode()
        {
            try
            {
                cashInput = "999999999999";
                SetCash();
                ClearLoans();
                MaxPlayerStats();
                SetReputation(100);
                SetShopField("InventorySlots", 999);
                SetShopField("EmployeeSlots", 999);
                SetShopField("CustomerSlots", 20);
                SetShopField("RentCost", 0);
                SetShopField("WeeklyCost", 0);
                FillCharges(99);
                UnlockAllHomeItems();
                statusMessage = "GOD MODE aktif edildi!";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void TryPreventBankruptcy()
        {
            try
            {
                Game game = GetGame();
                if (game == null) return;
                if (game.Cash < 0)
                {
                    game.EarnFromShop(-game.Cash + 1000);
                    statusMessage = "Asla Kaybetme: bakiye negatife dustu, otomatik dolduruldu.";
                }
            }
            catch (Exception ex)
            {
                Logger.LogWarning("NeverLose error: " + ex.Message);
            }
        }

        private void MaxAllEmployees()
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }
                int count = 0;
                foreach (Employee emp in game.Shop.Employees)
                {
                    emp.Level = 5;
                    count++;
                }
                statusMessage = $"{count} calisan maxlandi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void FinishAllTasks()
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }

                var lifeField = GetPrivateField(typeof(InventoryItemTask), "life", ref taskLifeFieldInfo);
                int count = 0;
                foreach (InventoryItem invItem in game.Shop.Inventory)
                {
                    if (invItem.HasTask)
                    {
                        lifeField?.SetValue(invItem.Task, 1);
                        count++;
                    }
                }

                game.Shop.ConsumeAndResolveTasks(game);
                statusMessage = $"{count} gorev aninda tamamlandi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void ForceTreasureHunterSuccess()
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }
                game.IncrementTreasureHunterSuccessMissionDay();
                statusMessage = "Hazine avcisi gorevi basarili olarak ayarlandi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void UnlockAllSpecialCharacters()
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }
                int count = 0;
                foreach (EncounterCharacter character in Enum.GetValues(typeof(EncounterCharacter)))
                {
                    if (!game.UnlockedSpecialCharacters.Contains(character))
                    {
                        game.UnlockedSpecialCharacters.Add(character);
                        count++;
                    }
                }
                statusMessage = $"{count} ozel karakter acildi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void ClearNegativeEncounterEffects()
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }
                int count = game.ActiveEncounterEffects.Count;
                game.ActiveEncounterEffects.Clear();
                statusMessage = $"{count} aktif encounter etkisi temizlendi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void SetDifficulty(DifficultyLevel level)
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }
                var field = GetPrivateField(typeof(Game), "difficulty", ref difficultyFieldInfo);
                field?.SetValue(game, level);
                statusMessage = $"Zorluk {level} yapildi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void BuyShop(BaseShop baseShop)
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }
                game.BuyShop(baseShop);
                statusMessage = $"Dukkan degistirildi: {baseShop.Name}";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void TryAutoWinAuction()
        {
            try
            {
                Auction auction = UnityEngine.Object.FindObjectOfType<Auction>();
                if (auction == null) return;

                if (auctionBidButtonFieldInfo == null)
                    auctionBidButtonFieldInfo = typeof(Auction).GetField("bidButton", BindingFlags.NonPublic | BindingFlags.Instance);
                if (auctionIsPgWinningFieldInfo == null)
                    auctionIsPgWinningFieldInfo = typeof(Auction).GetField("isPgWinning", BindingFlags.NonPublic | BindingFlags.Instance);

                if (auctionBidButtonFieldInfo == null || auctionIsPgWinningFieldInfo == null) return;

                bool isPgWinning = (bool)auctionIsPgWinningFieldInfo.GetValue(auction);
                if (isPgWinning) return;

                Button bidButton = auctionBidButtonFieldInfo.GetValue(auction) as Button;
                if (bidButton != null && bidButton.gameObject.activeInHierarchy && bidButton.IsInteractable())
                {
                    auction.BidButton();
                }
            }
            catch (Exception ex)
            {
                Logger.LogWarning("AutoWinAuction error: " + ex.Message);
            }
        }

        private void FillCustomerQueue()
        {
            try
            {
                Game game = GetGame();
                if (game == null) { statusMessage = "Once bir oyun yukle."; return; }

                int slots = game.Shop.BaseShop.CustomerSlots;
                int added = 0;
                while (game.Customers.Count < slots)
                {
                    Customer customer = CustomerGeneratorService.GenerateNewCustomer(game.FameLevel, game.Difficulty, game.Shop, game.GetActualPlayerSkillValue(PlayerSkill.INSIGHT), false);
                    customer.Greed = 0;
                    customer.Impatient = false;
                    customer.Collector = true;
                    game.Customers.Add(customer);
                    added++;
                    if (added > 50) break;
                }
                statusMessage = $"{added} musteri eklendi.";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void BackupSaveFiles()
        {
            try
            {
                string sourceDir = Application.persistentDataPath;
                string backupRoot = Path.Combine(sourceDir, "TrainerBackups");
                string backupDir = Path.Combine(backupRoot, "backup_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                Directory.CreateDirectory(backupDir);

                int count = 0;
                foreach (string file in Directory.GetFiles(sourceDir))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext == ".dat" || ext == ".bak" || ext == ".db")
                    {
                        File.Copy(file, Path.Combine(backupDir, Path.GetFileName(file)), true);
                        count++;
                    }
                }
                statusMessage = $"{count} dosya yedeklendi: {backupDir}";
            }
            catch (Exception ex) { statusMessage = "Hata: " + ex.Message; Logger.LogError(ex); }
        }

        private void TryAutoAccept()
        {
            try
            {
                CounterOfferDisplay display = UnityEngine.Object.FindObjectOfType<CounterOfferDisplay>();
                if (display == null) return;

                if (dealButtonFieldInfo == null)
                    dealButtonFieldInfo = typeof(CounterOfferDisplay).GetField("dealButton", BindingFlags.NonPublic | BindingFlags.Instance);

                if (dealButtonFieldInfo == null) return;

                Button dealButton = dealButtonFieldInfo.GetValue(display) as Button;
                if (dealButton != null && dealButton.gameObject.activeInHierarchy && dealButton.IsInteractable())
                {
                    dealButton.onClick.Invoke();
                }
            }
            catch (Exception ex)
            {
                Logger.LogWarning("AutoAccept error: " + ex.Message);
            }
        }
    }
}
