using System.Collections.Generic;
using System.Runtime.CompilerServices;
using FrooxEngine;
using HarmonyLib;
using ResoniteModLoader;

namespace EX0CameraHideMenu;

public class EX0CameraHideMenu : ResoniteMod
{
    public override string Name => "EX0CameraHideMenu";
    public override string Author => "Sharkmare";
    public override string Version => "1.0.0";
    public override string Link => "https://github.com/Sharkmare/EX0CameraHideMenu";

    [AutoRegisterConfigKey]
    private static readonly ModConfigurationKey<bool> HideOwnMenuKey = new(
        "hide_own_menu", "Hide your own context menu from your camera", () => true);

    [AutoRegisterConfigKey]
    private static readonly ModConfigurationKey<bool> HideOtherMenusKey = new(
        "hide_other_menus", "Hide other users' context menus from your camera", () => false);

    private static ModConfiguration? config;

    internal static bool HideOwnMenu { get; private set; } = true;
    internal static bool HideOtherMenus { get; private set; }

    public override void OnEngineInit()
    {
        config = GetConfiguration();
        if (config != null)
        {
            config.Save(true);
            config.OnThisConfigurationChanged += _ => ReadSettings();
        }
        ReadSettings();
        new Harmony("dev.ex0.camerahidemenu").PatchAll(typeof(EX0CameraHideMenu).Assembly);
    }

    private static void ReadSettings()
    {
        HideOwnMenu = config?.GetValue(HideOwnMenuKey) ?? true;
        HideOtherMenus = config?.GetValue(HideOtherMenusKey) ?? false;
    }
}

[HarmonyPatch(typeof(InteractiveCamera), "OnCommonUpdate")]
internal static class InteractiveCameraPatch
{
    private sealed class CameraState
    {
        public readonly HashSet<Slot> Excluded = new();
        public readonly HashSet<Slot> Wanted = new();
        public readonly List<Slot> Stale = new();
    }

    private static readonly ConditionalWeakTable<InteractiveCamera, CameraState> States = new();

    private static void Postfix(InteractiveCamera __instance)
    {
        // Control is set only on the client operating the camera, so the synced exclude list has one writer.
        if (__instance.Control == null || __instance.Control.IsDestroyed) return;
        Camera? camera = __instance.MainCamera.Target;
        if (camera == null) return;

        bool hideOwn = EX0CameraHideMenu.HideOwnMenu;
        bool hideOthers = EX0CameraHideMenu.HideOtherMenus;
        if (!hideOwn && !hideOthers && !States.TryGetValue(__instance, out _)) return;

        CameraState state = States.GetOrCreateValue(__instance);
        CollectMenuSlots(__instance, hideOwn, hideOthers, state.Wanted);

        foreach (Slot slot in state.Wanted)
        {
            if (state.Excluded.Add(slot)) camera.ExcludeRender.AddUnique(slot);
        }

        foreach (Slot slot in state.Excluded)
        {
            if (!state.Wanted.Contains(slot)) state.Stale.Add(slot);
        }
        foreach (Slot slot in state.Stale)
        {
            state.Excluded.Remove(slot);
            if (!slot.IsDestroyed) camera.ExcludeRender.Remove(slot);
        }
        state.Stale.Clear();
    }

    private static void CollectMenuSlots(InteractiveCamera camera, bool hideOwn, bool hideOthers, HashSet<Slot> into)
    {
        into.Clear();
        if (!hideOwn && !hideOthers) return;

        User localUser = camera.LocalUser;
        foreach (User user in camera.World.AllUsers)
        {
            if (!(user == localUser ? hideOwn : hideOthers)) continue;
            Slot? slot = user.GetUserContextMenu()?.Slot;
            if (slot != null && !slot.IsDestroyed) into.Add(slot);
        }
    }
}
