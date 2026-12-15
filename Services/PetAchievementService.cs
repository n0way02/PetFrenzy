using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Lumina.Excel.Sheets;
using PetFrenzy.Models;
using PetFrenzy.UI;

namespace PetFrenzy.Services;

/// <summary>
/// Tracks and unlocks PetFrenzy achievements across Pet Care, FFXIV in-game activities,
/// Mini-Boss battles, and Pet PvP — with animated unlock toast banners and equippable titles.
/// </summary>
public sealed class PetAchievementService : IDisposable
{
    private sealed record UnlockToast(string NameEn, string NamePt, string TitleEn, string TitlePt, int Coins, int Xp, double ShownAtSec);

    private readonly Queue<UnlockToast> toastQueue = new();
    private UnlockToast? activeToast;
    private double lastEvalSec;
    private double elapsedSec;
    private string lastTrackedJob = string.Empty;
    private bool disposed;

    private const double EvalIntervalSec = 1.5;
    private const double ToastDurationSec = 5.2;

    public PetAchievementService()
    {
        Plugin.Framework.Update += OnFrameworkUpdate;
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        if (disposed || !Plugin.ClientState.IsLoggedIn) return;

        var dt = framework.UpdateDelta.TotalSeconds;
        if (dt > 0 && dt < 1.0) elapsedSec += dt;

        // Track distinct combat jobs equipped while PetFrenzy is active
        var job = Plugin.Sim.CurrentJob;
        if (!string.IsNullOrEmpty(job.Abbrev)
            && job.Category == JobCategoryKind.Combat
            && !string.Equals(lastTrackedJob, job.Abbrev, StringComparison.OrdinalIgnoreCase))
        {
            lastTrackedJob = job.Abbrev;
            var pet = Plugin.Config.Pet;
            pet.EnsureCollections();
            if (pet.JobsPlayed.Add(job.Abbrev))
            {
                Plugin.Config.Save();
            }
        }

        if (elapsedSec - lastEvalSec >= EvalIntervalSec)
        {
            lastEvalSec = elapsedSec;
            EvaluateNow();
        }
    }

    public void EvaluateNow()
    {
        if (!Plugin.ClientState.IsLoggedIn) return;
        var pet = Plugin.Config.Pet;
        pet.EnsureCollections();

        TryMigrateSwappedUltimateIdsV1301(pet);

        var unlockedAny = false;
        foreach (var ach in AchievementCatalog.All)
        {
            if (pet.UnlockedAchievements.Contains(ach.Id))
            {
                // Retroactively grant any newly added titles or exclusive gear rewards for already-completed achievements!
                var grantedRetro = false;
                if (!string.IsNullOrWhiteSpace(ach.RewardTitleEn) && pet.UnlockedTitles.Add(ach.RewardTitleEn))
                    grantedRetro = true;
                if (ach.RewardHat is { } retroHat && pet.UnlockedHats.Add(retroHat))
                    grantedRetro = true;
                if (ach.RewardOutfit is { } retroOutfit && pet.UnlockedOutfits.Add(retroOutfit))
                    grantedRetro = true;
                if (ach.RewardWeaponSkin is { } retroSkin && pet.UnlockedWeaponSkins.Add(retroSkin))
                    grantedRetro = true;

                if (grantedRetro)
                {
                    var label = AchievementCatalog.GetCosmeticRewardLabel(ach, L.IsPt);
                    if (!string.IsNullOrEmpty(label))
                    {
                        Plugin.ChatGui.Print(L.T(
                            $"[PetFrenzy] ★ Achievement Reward Claimed ({ach.NameEn}): Unlocked {label}! Equip it in your Wardrobe!",
                            $"[PetFrenzy] ★ Recompensa de Conquista Recebida ({ach.NamePt}): Desbloqueou {label}! Equipe no Guarda-Roupa!"));
                    }
                    unlockedAny = true;
                }
                continue;
            }

            var progress = ach.Progress(pet);
            if (progress < ach.Target) continue;

            pet.UnlockedAchievements.Add(ach.Id);
            var hasTitle = !string.IsNullOrWhiteSpace(ach.RewardTitleEn);
            if (hasTitle)
                pet.UnlockedTitles.Add(ach.RewardTitleEn);

            // Grant cosmetic gear reward (Hat / Outfit / WeaponSkin) or +250 bonus Coins if already owned!
            var bonusCoins = ach.RewardCoins;
            var cosmeticEn = AchievementCatalog.GetCosmeticRewardLabel(ach, isPt: false);
            var cosmeticPt = AchievementCatalog.GetCosmeticRewardLabel(ach, isPt: true);
            var unlockedNewCosmetic = false;

            if (ach.RewardHat is { } rHat)
            {
                if (pet.UnlockedHats.Add(rHat)) unlockedNewCosmetic = true;
                else bonusCoins += 250;
            }
            if (ach.RewardOutfit is { } rOutfit)
            {
                if (pet.UnlockedOutfits.Add(rOutfit)) unlockedNewCosmetic = true;
                else bonusCoins += 250;
            }
            if (ach.RewardWeaponSkin is { } rSkin)
            {
                if (pet.UnlockedWeaponSkins.Add(rSkin)) unlockedNewCosmetic = true;
                else bonusCoins += 250;
            }

            Plugin.Sim.GrantAchievementReward(ach.NameEn, ach.NamePt, bonusCoins, ach.RewardXp);

            var toastTitleEn = unlockedNewCosmetic && !string.IsNullOrEmpty(cosmeticEn)
                ? (hasTitle ? $"{ach.RewardTitleEn} + {cosmeticEn}" : cosmeticEn)
                : ach.RewardTitleEn;
            var toastTitlePt = unlockedNewCosmetic && !string.IsNullOrEmpty(cosmeticPt)
                ? (hasTitle ? $"{ach.RewardTitlePt} + {cosmeticPt}" : cosmeticPt)
                : ach.RewardTitlePt;

            toastQueue.Enqueue(new UnlockToast(
                ach.NameEn, ach.NamePt,
                toastTitleEn, toastTitlePt,
                bonusCoins, ach.RewardXp,
                elapsedSec));

            var extrasEn = new List<string> { $"+{bonusCoins} Coins", $"+{ach.RewardXp} XP" };
            var extrasPt = new List<string> { $"+{bonusCoins} Moedas", $"+{ach.RewardXp} XP" };
            if (hasTitle) { extrasEn.Add($"Title: \"{ach.RewardTitleEn}\""); extrasPt.Add($"Título: \"{ach.RewardTitlePt}\""); }
            if (unlockedNewCosmetic && !string.IsNullOrEmpty(cosmeticEn)) { extrasEn.Add($"Unlocked: {cosmeticEn}"); extrasPt.Add($"Desbloqueou: {cosmeticPt}"); }

            Plugin.ChatGui.Print(L.T(
                $"[PetFrenzy] ★ Achievement Unlocked: {ach.NameEn}! ({string.Join(", ", extrasEn)})",
                $"[PetFrenzy] ★ Conquista Desbloqueada: {ach.NamePt}! ({string.Join(", ", extrasPt)})"));

            unlockedAny = true;
        }

        if (unlockedAny)
        {
            Plugin.Config.Save();
        }
    }

    private static uint cachedTeaAchId;
    private static uint cachedDsrAchId;
    private static uint cachedTopAchId;
    private static bool cachedUltAchIdsResolved;
    private static bool requestedAchievementList;

    private static void EnsureUltimateAchievementIdsResolved()
    {
        if (cachedUltAchIdsResolved) return;
        cachedUltAchIdsResolved = true;
        try
        {
            var sheet = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Achievement>();
            if (sheet == null) return;
            foreach (var row in sheet)
            {
                var name = row.Name.ExtractText();
                var desc = row.Description.ExtractText();

                if (cachedTeaAchId == 0 && (
                    string.Equals(name, "When I Ruled the World", StringComparison.OrdinalIgnoreCase)
                    || desc.Contains("Epic of Alexander", StringComparison.OrdinalIgnoreCase)))
                {
                    cachedTeaAchId = row.RowId;
                }
                else if (cachedDsrAchId == 0 && (
                    string.Equals(name, "As Suits a Hero", StringComparison.OrdinalIgnoreCase)
                    || desc.Contains("Dragonsong's Reprise", StringComparison.OrdinalIgnoreCase)))
                {
                    cachedDsrAchId = row.RowId;
                }
                else if (cachedTopAchId == 0 && (
                    string.Equals(name, "Heart to Heartless", StringComparison.OrdinalIgnoreCase)
                    || desc.Contains("Omega Protocol", StringComparison.OrdinalIgnoreCase)))
                {
                    cachedTopAchId = row.RowId;
                }
            }
            Plugin.Log.Info($"[PetFrenzy] Resolved Ultimate FFXIV Achievement IDs: TEA={cachedTeaAchId}, DSR={cachedDsrAchId}, TOP={cachedTopAchId}");
        }
        catch { }
    }

    /// <summary>
    /// One-time fix for v1.3.0.0 where DSR (968) was mapped to "TEA" and TOP (1122) was mapped to "DSR".
    /// Requests FFXIV's Achievement list automatically if not yet loaded, then repairs affected saves.
    /// </summary>
    private static unsafe void TryMigrateSwappedUltimateIdsV1301(PetStateData pet)
    {
        if (pet.UltimateIdFixV1302Done) return;

        // Nothing to migrate if the player has neither TEA nor DSR recorded yet
        var hasTea = pet.UltimatesCleared.Contains("TEA") || pet.UnlockedAchievements.Contains("ult_tea");
        var hasDsr = pet.UltimatesCleared.Contains("DSR") || pet.UnlockedAchievements.Contains("ult_dsr");
        if (!hasTea && !hasDsr)
        {
            pet.UltimateIdFixV1302Done = true;
            return;
        }

        var achMgr = FFXIVClientStructs.FFXIV.Client.Game.UI.Achievement.Instance();
        if (achMgr == null) return;

        if (!achMgr->IsLoaded())
        {
            if (!requestedAchievementList && achMgr->State == FFXIVClientStructs.FFXIV.Client.Game.UI.Achievement.AchievementState.Invalid)
            {
                requestedAchievementList = true;
                achMgr->RequestAchievementProgress(0);
            }
            return; // Wait until FFXIV finishes loading the character's achievement state
        }

        EnsureUltimateAchievementIdsResolved();
        if (cachedTeaAchId == 0 || cachedDsrAchId == 0 || cachedTopAchId == 0)
            return;

        var gameHasTea = achMgr->IsComplete((int)cachedTeaAchId);
        var gameHasDsr = achMgr->IsComplete((int)cachedDsrAchId);
        var gameHasTop = achMgr->IsComplete((int)cachedTopAchId);

        var changed = false;

        // 1. DSR (968) erroneously granted "TEA" in v1.3.0.0
        if (hasTea && gameHasDsr)
        {
            if (!gameHasTea)
            {
                pet.UltimatesCleared.Remove("TEA");
                pet.UnlockedAchievements.Remove("ult_tea");
                pet.UnlockedWeaponSkins.Remove(WeaponSkin.TEA);
                pet.UnlockedTitles.Remove("The Perfect Legend");
                if (pet.EquippedWeaponSkin == WeaponSkin.TEA) pet.EquippedWeaponSkin = WeaponSkin.Default;
                if (string.Equals(pet.EquippedTitle, "The Perfect Legend", StringComparison.OrdinalIgnoreCase))
                    pet.EquippedTitle = "The Heavens' Legend";
            }

            if (pet.UltimatesCleared.Add("DSR"))
                changed = true;
            changed = true;
        }

        // 2. TOP (1122) erroneously granted "DSR" in v1.3.0.0
        if (hasDsr && gameHasTop)
        {
            if (!gameHasDsr)
            {
                pet.UltimatesCleared.Remove("DSR");
                pet.UnlockedAchievements.Remove("ult_dsr");
                pet.UnlockedWeaponSkins.Remove(WeaponSkin.DSR);
                pet.UnlockedTitles.Remove("The Heavens' Legend");
                if (pet.EquippedWeaponSkin == WeaponSkin.DSR) pet.EquippedWeaponSkin = WeaponSkin.Default;
                if (string.Equals(pet.EquippedTitle, "The Heavens' Legend", StringComparison.OrdinalIgnoreCase))
                    pet.EquippedTitle = "The Alpha Legend";
            }

            if (pet.UltimatesCleared.Add("TOP"))
                changed = true;
            changed = true;
        }

        pet.UltimateIdFixV1302Done = true;
        if (changed)
        {
            Plugin.ChatGui.Print(L.T(
                "[PetFrenzy] ★ Fixed Ultimate Raid achievement mapping (v1.3.0.2) based on your character's clears!",
                "[PetFrenzy] ★ Conquista de Raid Ultimate corrigida automaticamente (v1.3.0.2) com base nos seus clears!"));
            Plugin.Config.Save();
        }
    }

    public void DrawToastOverlay()
    {
        if (activeToast == null && toastQueue.Count > 0)
        {
            var next = toastQueue.Dequeue();
            activeToast = next with { ShownAtSec = elapsedSec };
        }

        if (activeToast == null) return;

        var age = elapsedSec - activeToast.ShownAtSec;
        if (age >= ToastDurationSec)
        {
            activeToast = null;
            return;
        }

        // Smooth slide-in / fade-out
        var alpha = 1f;
        if (age < 0.35) alpha = (float)(age / 0.35);
        else if (age > ToastDurationSec - 0.6) alpha = (float)Math.Clamp((ToastDurationSec - age) / 0.6, 0.0, 1.0);

        var slideOffset = (1f - Math.Clamp((float)(age / 0.35), 0f, 1f)) * 40f;
        var vp = ImGui.GetMainViewport();
        var cardW = 340f;
        var cardH = 82f;
        var pos = new Vector2(vp.WorkPos.X + vp.WorkSize.X - cardW - 22f + slideOffset, vp.WorkPos.Y + 26f);

        var dl = ImGui.GetForegroundDrawList();
        var max = pos + new Vector2(cardW, cardH);

        // Card background & golden border
        dl.AddRectFilled(pos, max, Theme.Rgba(0.08f, 0.02f, 0.17f, 0.95f * alpha), 10f);
        dl.AddRectFilled(pos, new Vector2(pos.X + 6f, max.Y), Theme.Rgba(1.0f, 0.90f, 0.0f, alpha), 10f, ImDrawFlags.RoundCornersLeft);
        dl.AddRect(pos, max, Theme.Rgba(1.0f, 0.90f, 0.0f, 0.80f * alpha), 10f, ImDrawFlags.None, 1.6f);

        var header = L.T("★ ACHIEVEMENT UNLOCKED!", "★ CONQUISTA DESBLOQUEADA!");
        var title = L.T(activeToast.NameEn, activeToast.NamePt);
        var rewardLine = !string.IsNullOrWhiteSpace(activeToast.TitleEn)
            ? L.T($"+{activeToast.Coins} Coins  •  +{activeToast.Xp} XP  •  Title: {activeToast.TitleEn}",
                  $"+{activeToast.Coins} Moedas  •  +{activeToast.Xp} XP  •  Título: {activeToast.TitlePt}")
            : L.T($"+{activeToast.Coins} Coins  •  +{activeToast.Xp} XP",
                  $"+{activeToast.Coins} Moedas  •  +{activeToast.Xp} XP");

        dl.AddText(new Vector2(pos.X + 16f, pos.Y + 10f), Theme.Rgba(1.0f, 0.90f, 0.0f, alpha), header);
        dl.AddText(new Vector2(pos.X + 16f, pos.Y + 32f), Theme.Rgba(1.0f, 1.0f, 1.0f, alpha), title);
        dl.AddText(new Vector2(pos.X + 16f, pos.Y + 54f), Theme.Rgba(0.76f, 0.71f, 0.87f, alpha), rewardLine);
    }

    public static string GetDisplayTitle(string titleKey)
    {
        if (string.IsNullOrWhiteSpace(titleKey)) return string.Empty;
        foreach (var ach in AchievementCatalog.All)
        {
            if (string.Equals(ach.RewardTitleEn, titleKey, StringComparison.OrdinalIgnoreCase))
                return L.T(ach.RewardTitleEn, ach.RewardTitlePt);
        }
        return titleKey;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Plugin.Framework.Update -= OnFrameworkUpdate;
    }
}
