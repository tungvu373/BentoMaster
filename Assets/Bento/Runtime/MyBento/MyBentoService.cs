using System;
using System.Collections.Generic;
using Bento.Persistence;
using Bento.Runtime.Monetization;
using Bento.Runtime.Progression;
using Bento.Runtime.Rendering;

namespace Bento.Runtime.MyBento
{
    /// <summary>
    /// Pure runtime service for the customizable Home "My Bento" studio.
    /// Guarantees crash-safe auto-persistence, atomic coin purchases, coordinate/scale clamping,
    /// milestone &amp; Shop Box unlock resolution, and unseen Red-Dot notification tracking.
    /// </summary>
    public sealed class MyBentoService
    {
        public const int MaxPlacedItems = 20;
        public const float MinScale = 0.75f;
        public const float MaxScale = 1.35f;
        public const float InteriorClamp = 0.37f;
        public const float RimClamp = 0.49f;
        private const string BoxSeenPrefix = "box:";

        private readonly PlayerSaveData _save;
        private readonly ISaveRepository _repo;
        private readonly BentoDecorCatalogConfig _catalog;
        private readonly ProgressionService _progression;
        private readonly EconomyService _economy;
        private readonly ChapterThemeConfig _themeConfig;

        public MyBentoSaveData Data => _save.MyBento;
        public BentoDecorCatalogConfig Catalog => _catalog;

        public event Action OnMyBentoChanged;

        public MyBentoService(
            PlayerSaveData save,
            ISaveRepository repo,
            BentoDecorCatalogConfig catalog,
            ProgressionService progression,
            EconomyService economy,
            ChapterThemeConfig themeConfig)
        {
            _save = save ?? throw new ArgumentNullException(nameof(save));
            _repo = repo ?? throw new ArgumentNullException(nameof(repo));
            _catalog = catalog;
            _progression = progression;
            _economy = economy;
            _themeConfig = themeConfig;

            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            _save.MyBento ??= new MyBentoSaveData();
            var mb = _save.MyBento;
            mb.Items ??= new List<MyBentoItemPlacement>();
            mb.OwnedDecorIds ??= new List<string>();
            mb.SeenUnlockIds ??= new List<string>();

            if (string.IsNullOrWhiteSpace(mb.BoxThemeId) || !IsBoxThemeOwned(mb.BoxThemeId))
                mb.BoxThemeId = ResolveFallbackBoxThemeId();

            if (!mb.InitializedStarter)
            {
                mb.Items = BuildStarterPlacements();
                mb.InitializedStarter = true;

                // Mark default starter items & currently owned boxes as already seen on Day 1
                // so fresh players only see the Red Dot when they genuinely earn/buy something new.
                SeedInitialSeenIds(mb);
                _repo.Save(_save);
            }
        }

        private string ResolveFallbackBoxThemeId()
        {
            if (_economy != null && !string.IsNullOrEmpty(_economy.EquippedThemeId) && IsBoxThemeOwned(_economy.EquippedThemeId))
                return _economy.EquippedThemeId;
            return "ch1_hinoki";
        }

        public bool IsBoxThemeOwned(string themeId)
        {
            if (string.IsNullOrWhiteSpace(themeId)) return false;
            if (string.Equals(themeId, "ch1_hinoki", StringComparison.OrdinalIgnoreCase)) return true;
            return _economy != null && _economy.IsThemeOwned(themeId);
        }

        public string GetEffectiveBoxThemeId()
        {
            string id = Data?.BoxThemeId;
            if (!string.IsNullOrWhiteSpace(id) && IsBoxThemeOwned(id))
                return id;
            return "ch1_hinoki";
        }

        public bool IsItemUnlocked(string itemId)
        {
            if (_catalog == null || string.IsNullOrWhiteSpace(itemId)) return false;
            var def = _catalog.GetItem(itemId);
            if (def == null) return false;
            return IsItemUnlocked(def);
        }

        public bool IsItemUnlocked(BentoDecorItemDef def)
        {
            if (def == null) return false;
            switch (def.UnlockType)
            {
                case BentoDecorUnlockType.Starter:
                    return true;
                case BentoDecorUnlockType.LevelMilestone:
                    int completed = _progression != null ? _progression.CompletedCount : 0;
                    if (_save.Settings != null && _save.Settings.DevUnlockAll) return true;
                    return completed >= def.RequiredCompletedLevels;
                case BentoDecorUnlockType.Coins:
                    if (_save.Settings != null && _save.Settings.DevUnlockAll) return true;
                    return ContainsIgnoreCase(Data.OwnedDecorIds, def.ItemId);
                default:
                    return false;
            }
        }

        public bool TryBuyDecorItem(string itemId)
        {
            if (_catalog == null || _economy == null || string.IsNullOrWhiteSpace(itemId))
                return false;

            var def = _catalog.GetItem(itemId);
            if (def == null || def.UnlockType != BentoDecorUnlockType.Coins)
                return false;

            if (IsItemUnlocked(def))
                return true;

            int price = Math.Max(0, def.CoinPrice);
            if (_economy.Coins < price)
                return false;

            // Update owned & seen lists BEFORE atomic Economy.TrySpendCoins so a single atomic write commits both!
            if (!ContainsIgnoreCase(Data.OwnedDecorIds, def.ItemId))
                Data.OwnedDecorIds.Add(def.ItemId);
            MarkSeenInternal(def.ItemId);

            bool paid = price == 0 ? _repo.Save(_save) : _economy.TrySpendCoins(price);
            if (!paid)
            {
                RemoveIgnoreCase(Data.OwnedDecorIds, def.ItemId);
                return false;
            }

            OnMyBentoChanged?.Invoke();
            return true;
        }

        public List<MyBentoItemPlacement> GetLayoutSnapshot()
        {
            var src = Data?.Items;
            var copy = new List<MyBentoItemPlacement>(src != null ? src.Count : 0);
            if (src != null)
            {
                for (int i = 0; i < src.Count; i++)
                {
                    if (src[i] != null && !string.IsNullOrWhiteSpace(src[i].ItemId))
                        copy.Add(src[i].Clone());
                }
            }
            copy.Sort((a, b) => a.SortOrder.CompareTo(b.SortOrder));
            return copy;
        }

        public List<MyBentoItemPlacement> GetStarterLayoutCopy()
        {
            return BuildStarterPlacements();
        }

        /// <summary>
        /// Validates, clamps, sorts, and atomically persists the player's current Bento box theme and item layout.
        /// Called automatically after every edit action so player changes can NEVER be lost on unexpected app exit.
        /// </summary>
        public bool SaveLayout(string boxThemeId, IReadOnlyList<MyBentoItemPlacement> items)
        {
            var mb = Data;
            if (!string.IsNullOrWhiteSpace(boxThemeId) && IsBoxThemeOwned(boxThemeId))
                mb.BoxThemeId = boxThemeId;
            else if (string.IsNullOrWhiteSpace(mb.BoxThemeId) || !IsBoxThemeOwned(mb.BoxThemeId))
                mb.BoxThemeId = "ch1_hinoki";

            var clean = new List<MyBentoItemPlacement>();
            if (items != null)
            {
                for (int i = 0; i < items.Count && clean.Count < MaxPlacedItems; i++)
                {
                    var raw = items[i];
                    if (raw == null || string.IsNullOrWhiteSpace(raw.ItemId)) continue;

                    var def = _catalog != null ? _catalog.GetItem(raw.ItemId) : null;
                    if (_catalog != null && (def == null || !IsItemUnlocked(def)))
                        continue;

                    float limit = (def != null && def.AllowRimPlacement) ? RimClamp : InteriorClamp;
                    var p = new MyBentoItemPlacement
                    {
                        ItemId = def != null ? def.ItemId : raw.ItemId,
                        NormX = ClampFinite(raw.NormX, -limit, limit, 0f),
                        NormY = ClampFinite(raw.NormY, -limit, limit, 0f),
                        RotationDeg = NormalizeAngle(ClampFinite(raw.RotationDeg, -3600f, 3600f, 0f)),
                        Scale = ClampFinite(raw.Scale, MinScale, MaxScale, 1f),
                        FlipX = raw.FlipX,
                        SortOrder = clean.Count
                    };
                    clean.Add(p);
                }
            }

            mb.Items = clean;
            mb.InitializedStarter = true;

            bool ok = _repo.Save(_save);
            if (ok) OnMyBentoChanged?.Invoke();
            return ok;
        }

        public bool ResetToStarterLayout()
        {
            return SaveLayout(GetEffectiveBoxThemeId(), BuildStarterPlacements());
        }

        public int GetUnseenUnlockCount()
        {
            int count = 0;
            if (_catalog != null && _catalog.Items != null)
            {
                for (int i = 0; i < _catalog.Items.Count; i++)
                {
                    var def = _catalog.Items[i];
                    if (def == null || def.UnlockType == BentoDecorUnlockType.Starter) continue;
                    if (IsItemUnlocked(def) && !ContainsIgnoreCase(Data.SeenUnlockIds, def.ItemId))
                        count++;
                }
            }

            if (_themeConfig != null && _themeConfig.Themes != null)
            {
                for (int i = 0; i < _themeConfig.Themes.Count; i++)
                {
                    var t = _themeConfig.Themes[i];
                    if (t == null || t.DefaultUnlocked) continue;
                    string key = BoxSeenPrefix + t.ThemeId;
                    if (IsBoxThemeOwned(t.ThemeId) && !ContainsIgnoreCase(Data.SeenUnlockIds, key))
                        count++;
                }
            }
            return count;
        }

        public void MarkAllUnlocksSeen()
        {
            bool changed = false;
            if (_catalog != null && _catalog.Items != null)
            {
                for (int i = 0; i < _catalog.Items.Count; i++)
                {
                    var def = _catalog.Items[i];
                    if (def != null && IsItemUnlocked(def))
                        changed |= MarkSeenInternal(def.ItemId);
                }
            }

            if (_themeConfig != null && _themeConfig.Themes != null)
            {
                for (int i = 0; i < _themeConfig.Themes.Count; i++)
                {
                    var t = _themeConfig.Themes[i];
                    if (t != null && IsBoxThemeOwned(t.ThemeId))
                        changed |= MarkSeenInternal(BoxSeenPrefix + t.ThemeId);
                }
            }

            if (changed)
            {
                _repo.Save(_save);
                OnMyBentoChanged?.Invoke();
            }
        }

        private void SeedInitialSeenIds(MyBentoSaveData mb)
        {
            if (_catalog != null && _catalog.Items != null)
            {
                for (int i = 0; i < _catalog.Items.Count; i++)
                {
                    var def = _catalog.Items[i];
                    if (def != null && def.UnlockType == BentoDecorUnlockType.Starter)
                        MarkSeenInternal(def.ItemId);
                }
            }
            MarkSeenInternal(BoxSeenPrefix + "ch1_hinoki");
        }

        private bool MarkSeenInternal(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return false;
            if (ContainsIgnoreCase(Data.SeenUnlockIds, key)) return false;
            Data.SeenUnlockIds.Add(key);
            return true;
        }

        private List<MyBentoItemPlacement> BuildStarterPlacements()
        {
            var list = new List<MyBentoItemPlacement>();
            if (_catalog != null && _catalog.StarterLayout != null && _catalog.StarterLayout.Count > 0)
            {
                for (int i = 0; i < _catalog.StarterLayout.Count && list.Count < MaxPlacedItems; i++)
                {
                    var s = _catalog.StarterLayout[i];
                    if (s == null || string.IsNullOrWhiteSpace(s.ItemId)) continue;
                    list.Add(new MyBentoItemPlacement
                    {
                        ItemId = s.ItemId,
                        NormX = s.NormX,
                        NormY = s.NormY,
                        RotationDeg = s.RotationDeg,
                        Scale = s.Scale <= 0.1f ? 1f : s.Scale,
                        FlipX = s.FlipX,
                        SortOrder = list.Count
                    });
                }
                return list;
            }

            // Hardcoded cozy fallback layout (matches the iconic Bento Master emblem composition)
            var fallback = new[]
            {
                new MyBentoItemPlacement { ItemId = "decor_lettuce", NormX = 0.18f, NormY = -0.18f, RotationDeg = -8f, Scale = 1.15f, SortOrder = 0 },
                new MyBentoItemPlacement { ItemId = "food_onigiri", NormX = -0.22f, NormY = 0.20f, RotationDeg = -6f, Scale = 1.05f, SortOrder = 1 },
                new MyBentoItemPlacement { ItemId = "food_salmon_nigiri", NormX = 0.21f, NormY = 0.22f, RotationDeg = 5f, Scale = 1.05f, SortOrder = 2 },
                new MyBentoItemPlacement { ItemId = "food_tamago", NormX = -0.02f, NormY = 0.02f, RotationDeg = 0f, Scale = 1.05f, SortOrder = 3 },
                new MyBentoItemPlacement { ItemId = "food_ebi_shrimp", NormX = -0.16f, NormY = -0.18f, RotationDeg = 10f, Scale = 1.0f, SortOrder = 4 },
                new MyBentoItemPlacement { ItemId = "food_maki", NormX = 0.02f, NormY = 0.26f, RotationDeg = 0f, Scale = 0.82f, SortOrder = 5 },
                new MyBentoItemPlacement { ItemId = "food_broccoli", NormX = 0.23f, NormY = -0.08f, RotationDeg = 12f, Scale = 0.95f, SortOrder = 6 },
                new MyBentoItemPlacement { ItemId = "decor_sakura", NormX = -0.42f, NormY = 0.42f, RotationDeg = -15f, Scale = 0.95f, SortOrder = 7 },
                new MyBentoItemPlacement { ItemId = "decor_sakura", NormX = 0.42f, NormY = -0.42f, RotationDeg = 18f, Scale = 0.90f, SortOrder = 8 }
            };
            list.AddRange(fallback);
            return list;
        }

        private static float ClampFinite(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return fallback;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static float NormalizeAngle(float deg)
        {
            deg %= 360f;
            if (deg > 180f) deg -= 360f;
            if (deg < -180f) deg += 360f;
            return deg;
        }

        private static bool ContainsIgnoreCase(List<string> list, string value)
        {
            if (list == null || string.IsNullOrWhiteSpace(value)) return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], value, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static void RemoveIgnoreCase(List<string> list, string value)
        {
            if (list == null || string.IsNullOrWhiteSpace(value)) return;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (string.Equals(list[i], value, StringComparison.OrdinalIgnoreCase))
                    list.RemoveAt(i);
            }
        }
    }
}
