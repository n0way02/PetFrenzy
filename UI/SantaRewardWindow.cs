using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using PetFrenzy.Models;
using PetFrenzy.Services;

namespace PetFrenzy.UI;

/// <summary>
/// Festive centered celebration popup shown the first time a player defeats Lv.30 Frost Krampus
/// and rescues Santa Claus, showcasing their own pet wearing the newly unlocked Santa Hat!
/// </summary>
public sealed class SantaRewardWindow : Window
{
    public SantaRewardWindow()
        : base("SantaRescuedReward###PetFrenzySantaReward",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar)
    {
        Size = new Vector2(400f, 345f);
        SizeCondition = ImGuiCond.Always;
        IsOpen = false;
    }

    public override void PreDraw()
    {
        var vp = ImGui.GetMainViewport();
        var center = vp.WorkPos + vp.WorkSize * 0.5f;
        ImGui.SetNextWindowPos(center, ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));
    }

    public override void Draw()
    {
        var pet = Plugin.Config.Pet;
        var sim = Plugin.Sim;
        var t = sim.AnimTimeSec;

        var pushedColors = Theme.PushTheme();
        var pushedVars = Theme.PushStyleVars();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 14f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(18f, 16f));
        ImGui.PushStyleColor(ImGuiCol.WindowBg, new Vector4(0.11f, 0.025f, 0.16f, 0.98f));
        ImGui.PushStyleColor(ImGuiCol.Border, Theme.YellowMain);

        try
        {
            var winPos = ImGui.GetWindowPos();
            var winSz = ImGui.GetWindowSize();
            var availW = ImGui.GetContentRegionAvail().X;
            var dl = ImGui.GetWindowDrawList();

            // Twinkling Christmas fairy lights across the top!
            ChristmasDecor.DrawFairyLightsGarland(dl, new Vector2(winPos.X + 8f, winPos.Y + 4f), winSz.X - 16f, t);
            ImGui.Dummy(new Vector2(0, 10f));

            // Centered festive title
            var title = L.T("★  SANTA CLAUS RESCUED!!  ★", "★  PAPAI NOEL RESGATADO!!  ★");
            var tW = ImGui.CalcTextSize(title).X;
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0f, (availW - tW) * 0.5f));
            ImGui.TextColored(Theme.YellowMain, title);

            var sub = L.T("You unlocked the exclusive Starlight Santa Hat!", "Você desbloqueou o Gorro de Natal exclusivo!");
            var sW = ImGui.CalcTextSize(sub).X;
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0f, (availW - sW) * 0.5f));
            ImGui.TextColored(Theme.GreenAccent, sub);

            ImGui.Dummy(new Vector2(0, 6f));

            // Live preview of the player's OWN pet celebrating with the brand-new Santa Hat!
            const float previewSz = 136f;
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0f, (availW - previewSz) * 0.5f));
            var previewPet = new PetStateData
            {
                Species = pet.Species,
                Name = pet.Name,
                IsHatched = true,
                Level = Math.Max(20, pet.Level),
                EquippedAccessory = PetAccessory.SantaHat,
                EquippedOutfit = pet.EquippedOutfit,
                UseCustomColors = pet.UseCustomColors,
                CustomBodyColor = pet.CustomBodyColor,
                CustomAccentColor = pet.CustomAccentColor,
                CustomDetailColor = pet.CustomDetailColor,
            };
            PetCanvasRenderer.DrawPetCanvas("##SantaUnlockPreview", previewPet, PetMood.Celebrating, t, 0f, previewSz, interactive: false);

            ImGui.Dummy(new Vector2(0, 4f));
            var note = L.T(
                "Saved permanently in your Wardrobe! You can replay Frost Krampus anytime to help your friends earn theirs too.",
                "Salvo permanentemente no seu Guarda-Roupa! Você pode repetir o Krampus Gélido quando quiser para ajudar seus amigos.");
            UiControls.TextWrappedColored(Theme.TextMuted, note);

            ImGui.Dummy(new Vector2(0, 10f));

            // Action buttons: Equip Now! | Close
            var equipW = availW * 0.62f;
            var closeW = availW - equipW - 8f;

            ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 14f);
            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.86f, 0.16f, 0.24f, 1f));
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.96f, 0.24f, 0.32f, 1f));
            if (ImGui.Button(L.T("★  Equip Santa Hat Now!", "★  Equipar Gorro Agora!"), new Vector2(equipW, 32f)))
            {
                pet.EquippedAccessory = PetAccessory.SantaHat;
                Plugin.Config.Save();
                IsOpen = false;
            }
            ImGui.PopStyleColor(2);

            ImGui.SameLine(0, 8f);
            ImGui.PushStyleColor(ImGuiCol.Button, Theme.BgSurface);
            if (ImGui.Button(L.T("✓ Close", "✓ Fechar"), new Vector2(closeW, 32f)))
            {
                IsOpen = false;
            }
            ImGui.PopStyleColor();
            ImGui.PopStyleVar();

            // Gentle snow across the reward modal!
            ChristmasDecor.DrawSnowfall(dl, winPos, winSz, t, count: 26);
        }
        finally
        {
            ImGui.PopStyleColor(2);
            ImGui.PopStyleVar(2);
            ImGui.PopStyleVar(pushedVars);
            ImGui.PopStyleColor(pushedColors);
        }
    }
}
