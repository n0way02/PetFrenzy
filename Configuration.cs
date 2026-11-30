using System;
using Dalamud.Configuration;
using Newtonsoft.Json;
using PetFrenzy.Models;
using PetFrenzy.Services;

namespace PetFrenzy;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 3;

    /// <summary>Default English ("en"), toggleable to Portuguese ("pt").</summary>
    public string Language { get; set; } = "en";

    /// <summary>Whether the first-time Milly interactive spotlight tutorial has been completed or skipped.</summary>
    public bool TutorialCompleted { get; set; } = false;

    /// <summary>Last PetFrenzy version for which the user already viewed the "What's New" changelog popup.</summary>
    public string LastSeenChangelogVersion { get; set; } = string.Empty;

    /// <summary>When true, automatically shows the "What's New" changelog once whenever PetFrenzy updates.</summary>
    public bool AutoShowChangelogOnUpdate { get; set; } = true;

    /// <summary>When true, automatically backs up PetStateData to the Discloud/Firebase Cloud Save service and restores on fresh installs.</summary>
    public bool CloudSaveEnabled { get; set; } = true;

    /// <summary>Floating HUD visibility and appearance (stored in PetFrenzy.json).</summary>
    public bool ShowHud { get; set; } = true;
    public bool TransparentHud { get; set; } = true;
    public bool LockHudPosition { get; set; } = false;
    public bool ShowHudQuickButtons { get; set; } = true;
    public bool ShowSpeechBubbles { get; set; } = true;
    public bool ShowJobWeapon { get; set; } = true;
    public bool HideHudInCutscene { get; set; } = true;
    public float HudScale { get; set; } = 1.0f;

    // ── Multiplayer Settings (Testing / Beta) ──
    public bool MultiplayerEnabled { get; set; } = true;
    public bool MultiplayerShareOwnPet { get; set; } = true;
    public bool MultiplayerShowWorldPets { get; set; } = true;
    public float MultiplayerWorldPetScale { get; set; } = 0.70f;
    /// <summary>0 = Above Nameplate, 1 = Above Head, 2 = Near Shoulder.</summary>
    public int MultiplayerWorldPetAnchor { get; set; } = 0;
    /// <summary>Screen-space pixel vertical fine-tune (-80..+80 px, zoom-independent).</summary>
    public float MultiplayerWorldPetOffsetY { get; set; } = 0f;
    public float MultiplayerWorldMaxDistance { get; set; } = 40f;
    public int MultiplayerWorldMaxPets { get; set; } = 12;
    public bool MultiplayerShowWorldPetLabels { get; set; } = false;
    public bool MultiplayerShowPartyPets { get; set; } = true;
    public float MultiplayerPartyPetScale { get; set; } = 0.85f;
    public bool MultiplayerLockPartyPets { get; set; } = false;
    public bool MultiplayerTransparentPartyPets { get; set; } = true;
    public bool MultiplayerShowPartyPetNames { get; set; } = true;
    public bool MultiplayerHideWorldPetForParty { get; set; } = true;
    public bool MultiplayerShowRemoteSpeechBubbles { get; set; } = false;

    /// <summary>
    /// One-time migration field for older plain-text saves; automatically moved to encrypted pet.sav and cleared.
    /// </summary>
    [JsonProperty("Pet", NullValueHandling = NullValueHandling.Ignore)]
    public PetStateData? LegacyPet { get; set; }

    /// <summary>
    /// Runtime pet state — NEVER serialized in plain text to PetFrenzy.json.
    /// Persisted exclusively in AES-256-GCM encrypted pet.sav.
    /// </summary>
    [JsonIgnore]
    [System.Text.Json.Serialization.JsonIgnore]
    public PetStateData Pet { get; set; } = new();

    public void Save()
    {
        LegacyPet = null;
        Plugin.PluginInterface.SavePluginConfig(this);
        PetSaveStorage.Save(Pet);
    }
}
