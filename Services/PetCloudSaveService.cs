using System;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using PetFrenzy.Models;

namespace PetFrenzy.Services;

/// <summary>
/// Automatic + manual Cloud Save service for PetFrenzy.
/// Routes through the Discloud backend (which persists to Firebase RTDB), keyed by a
/// deterministic SHA-256 hash of the character's FFXIV ContentId.
/// </summary>
public sealed class PetCloudSaveService : IDisposable
{
    private const string SaveEndpoint = "https://n0wayplugins.discloud.app/api/petfrenzy/cloud/save";
    private const string LoadEndpoint = "https://n0wayplugins.discloud.app/api/petfrenzy/cloud/load";

    private static readonly TimeSpan AutoSaveInterval = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan InitialAutoSaveDelay = TimeSpan.FromSeconds(45);

    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(8) };
    private readonly CancellationTokenSource cts = new();
    private readonly object syncLock = new();

    private bool disposed;
    private ulong lastCheckedContentId;
    private DateTime nextAutoSaveUtc = DateTime.UtcNow + InitialAutoSaveDelay;
    private string lastUploadedHash = string.Empty;
    private int busyFlag;

    // Pending restore deserialized on background thread, applied safely on main Framework thread.
    private PetStateData? pendingRestorePet;
    private string? pendingRestoreBannerEn;
    private string? pendingRestoreBannerPt;

    public bool IsBusy => Volatile.Read(ref busyFlag) != 0;
    public DateTime? LastSavedUtc { get; private set; }
    public DateTime? LastRestoredUtc { get; private set; }
    public string LastStatusEn { get; private set; } = string.Empty;
    public string LastStatusPt { get; private set; } = string.Empty;
    public string LastError { get; private set; } = string.Empty;

    public PetCloudSaveService()
    {
        Plugin.Framework.Update += OnFrameworkUpdate;
    }

    public static bool HasValidIdentity =>
        Plugin.ClientState.IsLoggedIn && Plugin.PlayerState.ContentId != 0;

    private static string ComputeAccountHash(ulong contentId)
    {
        var raw = Encoding.UTF8.GetBytes($"PetFrenzy::CloudSave::v1::{contentId}");
        var digest = SHA256.HashData(raw);
        return Convert.ToHexString(digest).ToLowerInvariant();
    }

    private static string ComputeContentHash(string json)
    {
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(digest);
    }

    /// <summary>
    /// Detects a brand-new default pet (e.g., after formatting Windows or switching PCs)
    /// so Cloud Save can safely auto-restore without overwriting real local progress.
    /// </summary>
    public static bool IsFreshDefaultPet(PetStateData pet)
    {
        return !pet.IsHatched
            && pet.Level <= 1
            && pet.Xp == 0
            && pet.EggProgress <= 0.01f
            && pet.TotalCoinsEarned <= 120
            && pet.TotalCoinsSpent == 0
            && (pet.UnlockedHats == null || pet.UnlockedHats.Count <= 1)
            && (pet.UnlockedOutfits == null || pet.UnlockedOutfits.Count <= 1)
            && (pet.UnlockedWeaponSkins == null || pet.UnlockedWeaponSkins.Count <= 1)
            && !pet.UnlockedCustomColors;
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        if (disposed) return;

        // 1. Apply any pending cloud restore on the main game thread
        PetStateData? toApply = null;
        string? msgEn = null;
        string? msgPt = null;
        lock (syncLock)
        {
            if (pendingRestorePet != null)
            {
                toApply = pendingRestorePet;
                msgEn = pendingRestoreBannerEn;
                msgPt = pendingRestoreBannerPt;
                pendingRestorePet = null;
                pendingRestoreBannerEn = null;
                pendingRestoreBannerPt = null;
            }
        }

        if (toApply != null)
        {
            ApplyRestoredPetOnMainThread(toApply, msgEn, msgPt);
        }

        if (!Plugin.Config.CloudSaveEnabled || !HasValidIdentity)
            return;

        var cid = Plugin.PlayerState.ContentId;

        // 2. On first login for this character, auto-restore if local save is fresh/default
        if (cid != lastCheckedContentId)
        {
            lastCheckedContentId = cid;
            nextAutoSaveUtc = DateTime.UtcNow + InitialAutoSaveDelay;

            if (IsFreshDefaultPet(Plugin.Config.Pet))
            {
                _ = TryRestoreInternalAsync(cid, isAuto: true);
                return;
            }
        }

        // 3. Periodic auto-backup (only if local pet has progress and JSON changed since last upload)
        var now = DateTime.UtcNow;
        if (now >= nextAutoSaveUtc && !IsBusy)
        {
            nextAutoSaveUtc = now + AutoSaveInterval;
            var pet = Plugin.Config.Pet;
            if (!IsFreshDefaultPet(pet))
            {
                _ = TrySaveInternalAsync(cid, isManual: false);
            }
        }
    }

    private void ApplyRestoredPetOnMainThread(PetStateData restored, string? msgEn, string? msgPt)
    {
        try
        {
            // Ensure collections are non-null after deserialization
            restored.UnlockedHats ??= [PetAccessory.None];
            restored.UnlockedOutfits ??= [PetOutfit.None];
            restored.UnlockedWeaponSkins ??= [WeaponSkin.Default];
            restored.UnlockedHats.Add(PetAccessory.None);
            restored.UnlockedOutfits.Add(PetOutfit.None);
            restored.UnlockedWeaponSkins.Add(WeaponSkin.Default);

            Plugin.Config.Pet = restored;
            Plugin.Config.Save();

            var json = PetSaveStorage.SerializeToJson(restored);
            lastUploadedHash = ComputeContentHash(json);
            LastRestoredUtc = DateTime.UtcNow;
            LastError = string.Empty;
            LastStatusEn = msgEn ?? $"Restored {restored.Name} (Lv.{restored.Level}) from Cloud!";
            LastStatusPt = msgPt ?? $"{restored.Name} (Nv.{restored.Level}) restaurado da Nuvem!";

            var chatText = L.T(LastStatusEn, LastStatusPt);
            Plugin.ChatGui.Print($"[PetFrenzy] {chatText}");
            Plugin.Sim?.ShowExternalBubble(
                L.T($"Welcome back! ({restored.Name} Lv.{restored.Level})", $"Bem-vindo de volta! ({restored.Name} Nv.{restored.Level})"),
                6.5f);
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "[PetFrenzy] Failed to apply restored cloud save.");
            LastError = ex.Message;
        }
    }

    public void TriggerManualSave()
    {
        if (!HasValidIdentity)
        {
            LastError = L.T("Log in to a character first.", "Entre em um personagem primeiro.");
            return;
        }
        _ = TrySaveInternalAsync(Plugin.PlayerState.ContentId, isManual: true);
    }

    public void TriggerManualRestore()
    {
        if (!HasValidIdentity)
        {
            LastError = L.T("Log in to a character first.", "Entre em um personagem primeiro.");
            return;
        }
        _ = TryRestoreInternalAsync(Plugin.PlayerState.ContentId, isAuto: false);
    }

    private async Task TrySaveInternalAsync(ulong contentId, bool isManual)
    {
        if (Interlocked.CompareExchange(ref busyFlag, 1, 0) != 0)
            return;

        try
        {
            var pet = Plugin.Config.Pet;
            var saveJson = PetSaveStorage.SerializeToJson(pet);
            var contentHash = ComputeContentHash(saveJson);

            if (!isManual && string.Equals(contentHash, lastUploadedHash, StringComparison.Ordinal))
            {
                return; // Nothing changed since last cloud upload
            }

            var accountHash = ComputeAccountHash(contentId);
            var payload = JsonSerializer.Serialize(new
            {
                accountHash,
                saveJson,
                petName = pet.Name,
                petLevel = pet.Level,
                species = (int)pet.Species,
                pluginVersion = Plugin.CurrentVersion,
            });

            using var content = new StringContent(payload, Encoding.UTF8, "application/json");
            using var resp = await http.PostAsync(SaveEndpoint, content, cts.Token).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);

            if (!resp.IsSuccessStatusCode)
            {
                LastError = $"HTTP {(int)resp.StatusCode}";
                if (isManual)
                {
                    LastStatusEn = $"Cloud save failed ({LastError}).";
                    LastStatusPt = $"Falha ao salvar na nuvem ({LastError}).";
                }
                Plugin.Log.Warning($"[PetFrenzy] Cloud save HTTP {(int)resp.StatusCode}: {body}");
                return;
            }

            lastUploadedHash = contentHash;
            LastSavedUtc = DateTime.UtcNow;
            LastError = string.Empty;
            LastStatusEn = $"Backed up {pet.Name} (Lv.{pet.Level}) to Cloud.";
            LastStatusPt = $"Backup de {pet.Name} (Nv.{pet.Level}) salvo na Nuvem.";
            nextAutoSaveUtc = DateTime.UtcNow + AutoSaveInterval;
        }
        catch (OperationCanceledException)
        {
            // Normal on shutdown
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            if (isManual)
            {
                LastStatusEn = "Cloud save failed (offline or server unreachable).";
                LastStatusPt = "Falha ao salvar na nuvem (sem conexão com o servidor).";
            }
            Plugin.Log.Warning(ex, "[PetFrenzy] Cloud save failed.");
        }
        finally
        {
            Volatile.Write(ref busyFlag, 0);
        }
    }

    private async Task TryRestoreInternalAsync(ulong contentId, bool isAuto)
    {
        if (Interlocked.CompareExchange(ref busyFlag, 1, 0) != 0)
            return;

        try
        {
            var accountHash = ComputeAccountHash(contentId);
            var url = $"{LoadEndpoint}?key={accountHash}";
            using var resp = await http.GetAsync(url, cts.Token).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);

            if (!resp.IsSuccessStatusCode)
            {
                LastError = $"HTTP {(int)resp.StatusCode}";
                if (!isAuto)
                {
                    LastStatusEn = $"Cloud restore failed ({LastError}).";
                    LastStatusPt = $"Falha ao restaurar da nuvem ({LastError}).";
                }
                return;
            }

            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var found = root.TryGetProperty("found", out var foundProp) && foundProp.GetBoolean();
            if (!found)
            {
                LastError = string.Empty;
                if (!isAuto)
                {
                    LastStatusEn = "No cloud backup found for this character yet.";
                    LastStatusPt = "Nenhum backup na nuvem encontrado para este personagem ainda.";
                }
                return;
            }

            var saveJson = root.TryGetProperty("saveJson", out var sjProp) ? sjProp.GetString() : null;
            if (string.IsNullOrWhiteSpace(saveJson) || !PetSaveStorage.TryDeserializeFromJson(saveJson, out var restored))
            {
                LastError = "Invalid cloud save data";
                return;
            }

            if (isAuto && IsFreshDefaultPet(restored))
            {
                return; // Don't bother auto-restoring an empty cloud pet
            }

            lock (syncLock)
            {
                pendingRestorePet = restored;
                pendingRestoreBannerEn = isAuto
                    ? $"Cloud Save automatically restored {restored.Name} (Lv.{restored.Level})!"
                    : $"Restored {restored.Name} (Lv.{restored.Level}) from Cloud Save!";
                pendingRestoreBannerPt = isAuto
                    ? $"Cloud Save restaurou automaticamente {restored.Name} (Nv.{restored.Level})!"
                    : $"{restored.Name} (Nv.{restored.Level}) restaurado do Cloud Save!";
            }
        }
        catch (OperationCanceledException)
        {
            // Normal on shutdown
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            if (!isAuto)
            {
                LastStatusEn = "Cloud restore failed (offline or server unreachable).";
                LastStatusPt = "Falha ao restaurar da nuvem (sem conexão com o servidor).";
            }
            Plugin.Log.Warning(ex, "[PetFrenzy] Cloud restore failed.");
        }
        finally
        {
            Volatile.Write(ref busyFlag, 0);
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Plugin.Framework.Update -= OnFrameworkUpdate;

        // Best-effort quick final cloud backup on plugin unload/logout if dirty
        try
        {
            if (Plugin.Config.CloudSaveEnabled && HasValidIdentity && !IsFreshDefaultPet(Plugin.Config.Pet))
            {
                var pet = Plugin.Config.Pet;
                var saveJson = PetSaveStorage.SerializeToJson(pet);
                var contentHash = ComputeContentHash(saveJson);
                if (!string.Equals(contentHash, lastUploadedHash, StringComparison.Ordinal))
                {
                    var accountHash = ComputeAccountHash(Plugin.PlayerState.ContentId);
                    var payload = JsonSerializer.Serialize(new
                    {
                        accountHash,
                        saveJson,
                        petName = pet.Name,
                        petLevel = pet.Level,
                        species = (int)pet.Species,
                        pluginVersion = Plugin.CurrentVersion,
                    });
                    using var shutdownCts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    using var content = new StringContent(payload, Encoding.UTF8, "application/json");
                    http.PostAsync(SaveEndpoint, content, shutdownCts.Token).GetAwaiter().GetResult();
                }
            }
        }
        catch
        {
            // Never block or throw during plugin unload
        }

        cts.Cancel();
        cts.Dispose();
        http.Dispose();
    }
}
