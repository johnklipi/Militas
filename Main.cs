using BepInEx.Logging;
using DG.Tweening;
using HarmonyLib;
using Polytopia.Data;
using UnityEngine;
using PolytopiaBackendBase.Common;

namespace Militas;

public static class Main
{
    private static ManualLogSource? modLogger;
    public static void Load(ManualLogSource logger)
    {
        PolyMod.Loader.AddPatchDataType("unitEffect", typeof(UnitEffect));
        PolyMod.Loader.AddPatchDataType("tribeAbility", typeof(TribeAbility.Type));
        Harmony.CreateAndPatchAll(typeof(Main));
        modLogger = logger;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(MapGenerator), nameof(MapGenerator.addStartingResourcesToCapital))]
    private static void MapGenerator_AddStartingResourcesToCapital(MapData map, GameState gameState, PlayerState player, Il2CppSystem.Collections.Generic.List<ResourceData> startingResources, int minResourcesCount)
    {
        TileData tile = gameState.Map.GetTile(player.startTile);
        PlayerState playerState;
        gameState.TryGetPlayer(player.Id, out playerState);
        if (gameState.GameLogicData.TryGetData(playerState.tribe, out TribeData tribeData))
        {
            Il2CppSystem.Collections.Generic.List<TileData> cityAreaSorted = ActionUtils.GetCityAreaSorted(gameState, tile);
            cityAreaSorted.Reverse();
            for (int j = 0; j < cityAreaSorted.Count; j++)
            {
                TileData tileData2 = cityAreaSorted[j];
                if (tribeData.tribeAbilities.Contains(EnumCache<TribeAbility.Type>.GetType("oilrefiner")) && tileData2.HasResource(ResourceData.Type.Game))
                {
                    tileData2.resource = new ResourceState
                    {
                        type = EnumCache<ResourceData.Type>.GetType("oil")
                    };
                }
            }
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(CaptureCityAction), nameof(CaptureCityAction.ExecuteDefault))]
    private static void CaptureCityAction_ExecuteDefault(CaptureCityAction __instance, GameState gameState)
    {
        TurnGameIntoOil(gameState, __instance.Coordinates, __instance.PlayerId);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(ExpandCityAction), nameof(ExpandCityAction.ExecuteDefault))]
    private static void ExpandCityAction_ExecuteDefault(ExpandCityAction __instance, GameState state)
    {
        TurnGameIntoOil(state, __instance.Coordinates, __instance.PlayerId);
    }

    private static void TurnGameIntoOil(GameState gameState, WorldCoordinates coordinates, byte playerId)
    {
        TileData tile = gameState.Map.GetTile(coordinates);
        PlayerState playerState;
        gameState.TryGetPlayer(playerId, out playerState);
        if (gameState.GameLogicData.TryGetData(playerState.tribe, out TribeData tribeData))
        {
            Il2CppSystem.Collections.Generic.List<TileData> cityAreaSorted = ActionUtils.GetCityAreaSorted(gameState, tile);
            for (int j = 0; j < cityAreaSorted.Count; j++)
            {
                TileData cityTile = cityAreaSorted[j];
                if (tribeData.tribeAbilities.Contains(EnumCache<TribeAbility.Type>.GetType("oilrefiner")) && cityTile.HasResource(ResourceData.Type.Game))
                {
                    gameState.ActionStack.Add(new CreateResourceAction(playerId, EnumCache<ResourceData.Type>.GetType("oil"), cityTile.coordinates, CreateResourceAction.CreateReason.None));
                }
                else if (!tribeData.tribeAbilities.Contains(EnumCache<TribeAbility.Type>.GetType("oilrefiner")) && cityTile.HasResource(EnumCache<ResourceData.Type>.GetType("oil")))
                {
                    gameState.ActionStack.Add(new CreateResourceAction(playerId, ResourceData.Type.Game, cityTile.coordinates, CreateResourceAction.CreateReason.None));
                }
            }
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(PathFinder), nameof(PathFinder.GetMoveOptions))]
    private static void PathFinder_GetMoveOptions(ref Il2CppSystem.Collections.Generic.List<WorldCoordinates> __result, GameState gameState, WorldCoordinates start, int maxCost, UnitState unit)
    {
        if (unit.UnitData.movement == 0)
            __result = new();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameLogicData), nameof(GameLogicData.CanBuild))]
    private static void GameLogicData_CanBuild(ref bool __result, GameState gameState, TileData tile, PlayerState playerState, ImprovementData improvement)
    {
        if (improvement.HasAbility(ImprovementAbility.Type.Limited))
        {
            UnitData.Type unitType = improvement.CreatesUnit();
            if (unitType != UnitData.Type.None)
            {
                if (gameState.GameLogicData.TryGetData(unitType, out UnitData unitData))
                {
                    if (unitData.HasAbility(EnumCache<UnitAbility.Type>.GetType("warfarebuild")))
                    {
                        if (tile.rulingCityCoordinates != new WorldCoordinates(-1, -1))
                        {
                            TileData cityTile = gameState.Map.GetTile(tile.rulingCityCoordinates);
                            Il2CppSystem.Collections.Generic.List<TileData> cityAreaSorted = ActionUtils.GetCityAreaSorted(gameState, cityTile);
                            cityAreaSorted.Reverse();
                            for (int j = 0; j < cityAreaSorted.Count; j++)
                            {
                                TileData tileData = cityAreaSorted[j];
                                if (tileData.unit != null)
                                {
                                    if (tileData.unit.UnitData.HasAbility(EnumCache<UnitAbility.Type>.GetType("warfarebuild")))
                                    {
                                        __result = false;
                                        return;
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(Unit), nameof(Unit.UpdateObject), typeof(MapRenderContext), typeof(SkinVisualsTransientData))]
    private static void Unit_UpdateObject_Postfix(Unit __instance, MapRenderContext ctx, SkinVisualsTransientData transientSkinData)
    {
        if (__instance.UnitState.HasEffect(EnumCache<UnitEffect>.GetType("ionized")))
        {
            foreach (SkinVisualsReference.VisualPart visualPart in __instance.skinVisuals.visualParts)
            {
                if (visualPart != null)
                {
                    if (visualPart.renderer != null)
                    {
                        if (visualPart.renderer.spriteRenderer != null)
                        {
                            var materialBlock = new UnityEngine.MaterialPropertyBlock();
                            visualPart.renderer.spriteRenderer.GetPropertyBlock(materialBlock);
                            materialBlock.SetColor("_OverlayColor", new Color(1.0f, 0.6f, 0.2f, 1f));
                            materialBlock.SetFloat("_OverlayStrength", 0.5f);
                            visualPart.renderer.spriteRenderer.SetPropertyBlock(materialBlock);
                        }
                    }
                }
            }
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(AttackCommand), nameof(AttackCommand.ExecuteDefault))]
    private static void AttackCommand_ExecuteDefault(AttackCommand __instance, GameState gameState)
    {
        UnitState unitState;
        gameState.TryGetUnit(__instance.UnitId, out unitState);
        if (unitState.HasAbility(UnitAbility.Type.Splash) && unitState.HasAbility(EnumCache<UnitAbility.Type>.GetType("ionize")) && unitState.GetRange(gameState) > 1)
        {
            foreach (TileData tileData in gameState.Map.GetTileNeighbors(__instance.Target))
            {
                if (tileData.unit != null)
                {
                    tileData.unit.AddEffect(EnumCache<UnitEffect>.GetType("ionized"));
                }
            }
            TileData targetTile = gameState.Map.GetTile(__instance.Target);
            gameState.TryGetUnit(targetTile.unit.id, out UnitState targetUnit);
            targetUnit.AddEffect(EnumCache<UnitEffect>.GetType("ionized"));
        }
    }

    // Nuclear explosion: when a unit with the ionize ability attacks, a puff with nuclear_explosion.png
    // plays on the target tile when the hit lands. It copies the animation of the game's Puff (see Puff.StartAnimation),
    // and takes its scale, timing and sorting from the "Blast" puff.
    [HarmonyPostfix]
    [HarmonyPatch(typeof(AttackReaction), nameof(AttackReaction.Execute))]
    private static void AttackReaction_Execute(AttackReaction __instance)
    {
        AttackAction action = __instance.action;
        if (action.Animation != AttackAction.AnimationType.Normal)
            return;
        Tile originTile = MapRenderer.Current.GetTileInstance(action.Origin);
        Tile targetTile = MapRenderer.Current.GetTileInstance(action.Target);
        if (originTile == null || targetTile == null || originTile.Unit == null || targetTile.IsHidden)
            return;
        if (!originTile.Unit.unitData.HasAbility(EnumCache<UnitAbility.Type>.GetType("ionize")))
            return;

        // Wait until the hit lands, like Unit.Attack does before it calls onComplete.
        int delay = GetAttackHitDelay(originTile.Unit.unitData, action.Origin, action.Target);
        GameManager.DelayCall(delay, new System.Action(() => SpawnNuclearExplosion(targetTile)));
    }

    // The time from the start of an attack until it hits, in milliseconds. A copy of the timing in Unit.Attack.
    private static int GetAttackHitDelay(UnitData unitData, WorldCoordinates origin, WorldCoordinates target)
    {
        if (unitData.GetRange() < 2)
            return 100;
        float seconds = 0.2f + MapDataExtensions.ChebyshevDistance(origin, target) * 0.05f;
        seconds *= unitData.weapon switch
        {
            UnitData.WeaponEnum.Sting => 0.5f,
            UnitData.WeaponEnum.Gun or UnitData.WeaponEnum.Water => 1.5f,
            UnitData.WeaponEnum.FireBlow or UnitData.WeaponEnum.Poison => 2f,
            _ => 1f,
        };
        return (int)(seconds * 1000f);
    }

    private static void SpawnNuclearExplosion(Tile targetTile)
    {
        if (targetTile == null)
            return;
        Sprite? sprite = PolyMod.Registry.GetSprite("nuclear_explosion");
        Puff? blast = ObjectPool.GetPooledObject<Puff>("Blast");
        if (sprite == null || blast == null)
            return;

        // Scale so that at full size the explosion is exactly one tile wide.
        float sizeFactor = MapRenderer.TILE_WIDTH / (sprite.bounds.size.x * blast.targetScale);

        GameObject puff = new("militas_nuclear_puff");
        puff.transform.position = targetTile.transform.TransformPoint(targetTile.VisualCenterObject.localPosition);
        puff.transform.localScale = Vector3.one * blast.startScale * sizeFactor;
        SpriteRenderer renderer = puff.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = blast.spriteRenderer.sharedMaterial;
        renderer.sortingLayerID = blast.spriteRenderer.sortingLayerID;
        renderer.sortingOrder = blast.spriteRenderer.sortingOrder;

        Sequence sequence = DOTween.Sequence();
        sequence.Append(puff.transform.DOScale(blast.targetScale * sizeFactor, blast.scaleDuration).SetEase(Ease.OutBack));
        sequence.Append(puff.transform.DOMoveY(puff.transform.position.y + blast.yTranslation, blast.fadeDuration));
        sequence.Join(renderer.DOFade(0f, blast.fadeDuration));
        UnityEngine.Object.Destroy(puff, blast.scaleDuration + blast.fadeDuration + 0.1f);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(HealAction), nameof(HealAction.ExecuteDefault))]
    private static void HealAction_ExecuteDefault(HealAction __instance, GameState gameState)
    {
        TileData tile = gameState.Map.GetTile(__instance.Coordinates);
        if (tile == null)
        {
            return;
        }
        DeionizeUnit(tile);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(HealOthersAction), nameof(HealOthersAction.Execute))]
    private static void HealOthersAction_Execute(HealOthersAction __instance, GameState state)
    {
        foreach (TileData tileData in state.Map.GetTile(__instance.Coordinates).GetHealOptions(__instance.PlayerId, state, false))
        {
            DeionizeUnit(tileData);
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(RecoverAction), nameof(RecoverAction.Execute))]
    private static void RecoverAction_Execute(RecoverAction __instance, GameState state)
    {
        TileData tile = state.Map.GetTile(__instance.Coordinates);
        if (tile == null)
        {
            return;
        }
        DeionizeUnit(tile);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UnitDataExtensions), nameof(UnitDataExtensions.GetAttack), typeof(UnitState), typeof(GameState))]
    public static void UnitDataExtensions_GetAttack(ref int __result, UnitState unitState, GameState gameState)
    {
        if (unitState.UnitData.HasAbility(EnumCache<UnitAbility.Type>.GetType("turbinedrag")))
        {
            TileData tile = gameState.Map.GetTile(unitState.coordinates);
            if (tile.IsWater)
            {
                __result = Math.Max(0, __result - 70);
            }
        }
        if (unitState.HasEffect(EnumCache<UnitEffect>.GetType("ionized")))
        {
            __result /= 2;
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(TileDataExtensions), nameof(TileDataExtensions.GetHealOptions))]
    private static void TileDataExtensions_GetHealOptions(ref Il2CppSystem.Collections.Generic.List<TileData> __result, TileData tileState, byte playerId, GameState state, bool includeCenter = false)
    {
        Il2CppSystem.Collections.Generic.List<TileData> area = state.Map.GetArea(tileState.coordinates, 1, true, includeCenter);
        Il2CppSystem.Collections.Generic.List<TileData> finalArea = new();
        for (int i = 0; i < area.Count; i++)
        {
            TileData tileData = area[i];
            if (tileData.unit != null && tileData.unit.owner == playerId && tileData.unit.HasEffect(EnumCache<UnitEffect>.GetType("ionized")))
            {
                finalArea.Add(tileData);
            }
        }
        foreach (TileData data in __result)
        {
            if (!finalArea.Contains(data))
            {
                finalArea.Add(data);
            }
        }
        __result = finalArea;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UnitDataExtensions), nameof(UnitDataExtensions.CanRecover))]
    public static void UnitDataExtensions_CanRecover(ref bool __result, UnitState unitState, GameState state)
    {
        if (!__result && unitState.HasEffect(EnumCache<UnitEffect>.GetType("ionized")))
        {
            __result = !unitState.HasLeader() && unitState.CanMove() && unitState.CanAttack();
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UnitDataExtensions), nameof(UnitDataExtensions.CanPerformAnyAbility))]
    private static bool UnitDataExtensions_CanPerformAnyAbility(ref bool __result, UnitState unitState, GameState gameState)
    {
        if (Application.platform != RuntimePlatform.Android)
        {
            return true;
        }
        __result = CanPerformAnyAbility(unitState, gameState);
        return false;
    }

    private static bool CanPerformAnyAbility(UnitState unitState, GameState gameState)
    {
        TileData tile = gameState.Map.GetTile(unitState.coordinates);
        if (unitState.CanRecover(gameState))
        {
            return true;
        }
        if (unitState.CanHealOthers(gameState) && tile.GetHealOptions(unitState.owner, gameState).Count > 0)
        {
            return true;
        }
        if (unitState.CanBePromoted(gameState) || unitState.CanFreezeArea(gameState) || unitState.CanBreakIce(gameState) || unitState.CanExplode(gameState))
        {
            return true;
        }
        if (!gameState.TryGetPlayer(unitState.owner, out PlayerState player))
        {
            return false;
        }
        if (gameState.GameLogicData.IsUnlocked(PlayerAbility.Type.Disband, player) && !unitState.moved && !unitState.attacked)
        {
            return true;
        }
        if (!unitState.HasAbility(UnitAbility.Type.Grow) && gameState.GameLogicData.TryGetData(unitState.type, out UnitData unitData))
        {
            foreach (UnitData upgrade in gameState.GameLogicData.GetUnlockedUpgradesForUnit(player, gameState, unitData))
            {
                if (player.CanAfford(upgrade))
                {
                    return true;
                }
            }
        }
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UnitPopup), nameof(UnitPopup.AddStatsRow), typeof(string), typeof(string))]
    private static bool AddStatsRow(UnitPopup __instance, string name, ref string value)
    {
        if (name == "world.unit.attack" && __instance.unit != null && __instance.unit.UnitState != null)
        {
            int firstAttack = __instance.unit.UnitState.GetAttack(GameManager.GameState);
            __instance.attackBonus = (float)firstAttack / (float)__instance.unit.UnitData.GetAttack();
            value = (__instance.attackBonus != 1f) ? string.Format("{0} (x{1})", (float)__instance.data.attack * 0.1f, __instance.attackBonus) : ((float)__instance.data.attack * 0.1f).ToString();
        }
        return true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(TechData), nameof(TechData.displayName), MethodType.Getter)]
    private static void TechData_displayName(ref string __result, TechData __instance)
    {
        if(GameManager.Instance.isLevelLoaded && GameManager.GameState.TryGetPlayer(GameManager.GameState.CurrentPlayer, out PlayerState playerState))
        {
            string tribedName = __result + "_" + EnumCache<TribeType>.GetName(playerState.tribe).ToLower();
            if(Localization.Get(tribedName, new Il2CppSystem.Object[]{}) != tribedName)
            {
                __result = tribedName;
            }
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameLogicData), nameof(GameLogicData.IsResourceVisibleToPlayer))]
    internal static void GameLogicData_IsResourceVisibleToPlayer(ref bool __result, GameLogicData __instance,
        ResourceData.Type resourceType, PlayerState player, GameState gameState)
    {
        if(resourceType == EnumCache<ResourceData.Type>.GetType("oil"))
            __result = __instance.IsResourceVisibleToPlayer(ResourceData.Type.Game, player, gameState);
    }

    private static void DeionizeUnit(TileData tileData)
    {
        if (tileData == null)
        {
            return;
        }
        UnitState unit = tileData.unit;
        if (unit == null)
        {
            return;
        }
        if (unit.HasEffect(EnumCache<UnitEffect>.GetType("ionized")))
        {
            unit.RemoveEffect(EnumCache<UnitEffect>.GetType("ionized"));
            UnitState passengerUnit = unit.passengerUnit;
            if (passengerUnit != null)
            {
                passengerUnit.RemoveEffect(EnumCache<UnitEffect>.GetType("ionized"));
            }
        }
    }
}
