# Ability and unit reference

Generated from the game's parsers by `tools/content-api.sh`; `AbilityFormatReferenceTests` fails
when this no longer matches the code. The JSON shape is in `ability-unit-json.md`.

## Ability fields

`AbilityBehavior`, `AbilityShowDetailFilter`, `AbilityTargetFilterFlags`, `AbilityCustomTargetFilter`, `AbilityAOECustomTargetFilter`, `Icon`, `LocalizationId`, `AbilityTeamFilter`, `AbilityCastRange`, `AbilityCastMinRange`, `AbilityAOETeamFilter`, `AbilityAOERange`, `AbilityAOEMinRange`, `AbilityAOEKind`, `AbilityAOEWidth`, `AbilityAOECenterOnCaster`, `AbilityAOEAffectsCaster`, `AbilityCooldown`, `AbilityPrewarmCooldown`, `AbilityAPCost`, `AnimationID`, `CastFXId`, `AbilityCanExecute`, `HitChanceModifier`, `AbilitySpecial`, `Modifiers`, `AIConfigB`, `Modifiers`

Also `AIBrain<name>` (a named AI brain, shaped like `AIConfigB`) and the events below.

**Events:** `OnAbilityStart`, `OnAbilityAction`, `OnAbilityCustomEvent`, `OnAttackStart`, `OnAttackAction`, `OnProjectileHitUnit`, `OnProjectileMissedUnit`, `OnProjectileDestinationReached`, `OnAttacked`, `OnCustomTargeting`, `OnThink`

## Modifier fields

`MapMapping`, `Passive`, `Tags`, `AutoRemoveTags`, `AutoRemoveModifierIds`, `IncompatibleStates`, `IncompatibleIcon`, `PropertiesAdd`, `PropertiesMult`, `States`, `EffectName`, `AnimationOverride`, `AnimationOverridePriority`, `LocalizationId`, `Icon`, `IconPriority`, `StayOnDeath`

**Events:** `OnAbilityStart`, `OnAbilityAction`, `OnAbilityEnd`, `OnAttackStart`, `OnAttackAction`, `OnAttackEnd`, `OnAdded`, `OnRemoved`, `OnAttacked`, `OnDamaged`, `OnUnitDamaged`, `OnTurnStarted`, `OnTurnFinished`, `OnTurnStartedGlobal`, `OnTurnFinishedGlobal`, `OnEndTurnSkillCheck`, `OnPreAttack`, `OnPostAttack`, `OnAttack`, `OnUnitMoved`, `OnUnitLeavingNode`, `OnUnitEnteredNode`, `OnPreHitGlobal`, `OnPreHit`, `OnHitStart`, `OnHitPreProcessDamages`, `OnHitPreProcessDamagesGlobal`, `OnHitPreResult`, `OnHitPreResultGlobal`, `OnHitEnd`, `OnPostHit`, `OnPostHitGlobal`, `OnUnitDiedGlobal`, `OnUnitHealedGlobal`, `OnProjectileHitUnit`, `OnProjectileMissedUnit`, `OnProjectileDestinationReached`, `OnVictory`, `OnDefeat`, `OnFightFinished`, `OnStartFight`, `OnUnitSpawnedGlobal`

## AbilitySpecial

Each entry is `{ "var_type": type, "<name>": value }`; `var_type` is one of `FIELD_INTEGER`, `FIELD_FLOAT`, `FIELD_EXPRESSION`, `FIELD_STRING`.

## Actions (71)

Each item of an action list: `{ "<Action>": { parameters } }`.

- **AchievementClearProgress**: `Achievement` expression; `Index` expression (default `0`)
- **AchievementIncrement**: `Achievement` expression; `Index` expression (default `0`); `Increment` expression (default `1`)
- **ActOnHexas**: `Kind` flags of AOEKind (default `RANGE_CIRCLE`); `Center` expression (optional); `Range` expression; `MinRange` expression (default `0`); `Origin` expression (optional); `End` expression (optional); `Width` expression (default `0`); `Actions` action list; `IteratorName` expression (default `#TARGET`); `IteratorIndexName` expression (default `#INDEX`); `RequireEmpty` expression (default `0`); `Max` expression (optional); `Random` expression (optional); `ActionsIfFound` action list (optional); `ActionsIfNotFound` action list (optional)
- **ActOnTargets**: `Target` object UnitTargetHelper; `Actions` action list (optional); `ActionsIfFound` action list (optional); `ActionsIfNotFound` action list (optional); `IteratorName` expression (default `#TARGET`); `IteratorIndexName` expression (optional)
- **AddAsAffected**: `Unit` expression (optional); `Hexa` expression (optional)
- **AddDamage**: `Hit` expression (default `%HIT`); `Type` flags of DamageType (default `DAMAGE_PHYSICAL`); `Damage` expression
- **AddHitTag**: `Hit` expression (default `%HIT`); `Tag` text or expression
- **AddObjectToList**: `List` expression; `Value` expression
- **AdventureSummaryIncrement**: `Id` expression; `Increment` expression (default `1`)
- **ApplyModifier**: `Source` expression (default `%SOURCE`); `Target` expression; `ModifierName` text or expression; `Duration` expression (default `-1`); `Params` parameters (name: { type, value }) (default empty); `Refresh` expression (default `0`)
- **AreaControl**: `Center` expression; `Range` expression; `From` expression; `To` expression; `EnterActions` action list (optional); `ExitActions` action list (optional); `InRangeActionsEntered` action list (optional); `InRangeActionsLeaving` action list (optional); `Unit` expression (default `%UNIT`)
- **AttachEffect**: `Target` expression; `EffectName` text or expression; `Dependant` expression (optional); `ReplaceAttach` expression (optional); `Modifier` expression (optional); `Flipped` expression (optional)
- **CallFunction**: `Function` C# action type
- **CameraControl**: `TakeOver` expression
- **CancelHit**: `Hit` expression (default `%HIT`)
- **Conditional**: `Condition` expression; `Actions` action list; `ElseActions` action list (optional)
- **CreateObjectList**: `Name` expression
- **Damage**: `Source` expression (default `%SOURCE`); `Target` expression; `Type` flags of DamageType (default `DAMAGE_PHYSICAL`); `Damage` expression
- **Debug**: `Text` text or expression (default `DEBUGCONTEXT`); `Expression` expression (optional)
- **DebugGolemize**: `Target` expression
- **DebugRange**: `Center` expression; `Radius` expression; `Duration` expression (default `1`)
- **Delay**: `Time` expression; `Actions` action list; `Params` parameters (name: { type, value }) (default empty)
- **DestroyGO**: `Object` expression
- **EachInList**: `List` expression; `Actions` action list (optional); `ActionsIfEmpty` action list (optional); `IteratorName` expression; `IteratorIndexName` expression (optional)
- **ForceFXMegaWithTagToFinish**: `Unit` expression; `Tag` expression
- **GetCloseToUnitAI**: `Unit` expression (default `%UNIT`); `PossibleActions` expression (default `%POSSIBLEACTIONS`); `Ability` expression (default `%ABILITY`); `MinDistance` expression (default `0`); `BrainId` expression
- **GetInRangeAI**: `Unit` expression (default `%UNIT`); `PossibleActions` expression (default `%POSSIBLEACTIONS`); `Ability` expression (default `%ABILITY`); `BrainId` expression
- **GiveArmor**: `Target` expression; `ArmorAmount` expression
- **Heal**: `Target` expression; `HealAmount` expression
- **HideInitiativeBar**
- **Hit**: `Source` expression (default `%SOURCE`); `Target` expression; `Tags` expression (optional); `InitActions` action list (optional); `Actions` action list (optional); `AlwaysActions` action list (optional); `EffectName` text or expression (optional); `Enqueue` expression (default `0`); `Backstab` expression (default `%BACKSTAB`)
- **HitLegendaryTriggered**: `Unit` expression
- **Hook**: `Action` hook (Class.Method)
- **InterruptUnit**: `Target` expression
- **InvokeCallback**: `Callback` expression
- **KeepDistanceAI**: `Unit` expression (default `%UNIT`); `PossibleActions` expression (default `%POSSIBLEACTIONS`); `Ability` expression (default `%ABILITY`); `Base` expression (default `1`)
- **KeepDistanceAI2**: `Unit` expression (default `%UNIT`); `PossibleActions` expression (default `%POSSIBLEACTIONS`); `Ability` expression (default `%ABILITY`); `BrainId` expression
- **KeepProjectileGoing**: `Projectile` expression (default `%projectile`)
- **KillUnit**: `Source` expression (default `%SOURCE`); `Target` expression; `InstaKill` expression (default `0`)
- **Knockback**: `Target` expression; `Center` expression; `Strength` expression; `Animation` expression (default `#TakeDamage`)
- **LookAt**: `Target` expression; `LookAt` expression (optional); `IsFlipped` expression (optional)
- **MarkHitLegendary**: `Hit` expression (default `%HIT`)
- **ModifyHexPassable**: `Hex` expression; `Passable` expression
- **MoveUnit**: `Target` expression; `Position` expression
- **OffsetCooldown**: `Target` expression (default `%TARGET`); `Offset` expression; `ConcreteAbility` expression (optional)
- **OverrideAnimation**: `Target` expression; `BaseAnimationId` text or expression; `NewAnimation` text or expression; `OverrideId` text or expression; `Priority` expression
- **PauseUnity**
- **PlayActivityAnimation**: `Target` expression; `Animation` text or expression; `Events` events (event name: action list) (optional); `Interruptible` expression (default `0`)
- **PlayAnimation**: `Target` expression; `Animation` text or expression
- **PlaySound**: `Unit` expression (optional); `Sound` expression
- **QueueAttackUnit**: `Target` expression; `AttackTarget` expression
- **QueueCinematic**: `Cinematic` expression; `Optional` expression (default `0`)
- **QueueHit**: `Source` expression (default `%SOURCE`); `Target` expression; `Tags` expression (optional); `InitActions` action list (optional); `Actions` action list (optional); `AlwaysActions` action list (optional); `EffectName` text or expression (optional); `Enqueue` expression (default `1`); `Backstab` expression (default `%BACKSTAB`)
- **RemoveHealth**: `Source` expression (default `%SOURCE`); `Target` expression; `HealthToRemove` expression
- **RemoveModifier**: `Target` expression; `ModifierName` text or expression (optional); `ModifierTag` text or expression (optional); `RemoveAllMatchingName` expression (default `0`); `Last` expression (default `0`)
- **RemoveOverrideAnimation**: `Target` expression; `BaseAnimationId` text or expression; `OverrideId` text or expression
- **ResetCooldown**: `Target` expression (default `%TARGET`)
- **RetreatIfWeakAI**: `Unit` expression (default `%UNIT`); `MaxDistance` expression; `PossibleActions` expression (default `%POSSIBLEACTIONS`); `Ability` expression (default `%ABILITY`); `BrainId` expression
- **ReturnStep**: `Unit` expression; `Step` expression
- **RunThisSkillAI**: `Unit` expression (default `%UNIT`); `PossibleActions` expression (default `%POSSIBLEACTIONS`); `Ability` expression (default `%ABILITY`); `BrainId` expression; `Target` expression (default `%UNIT`); `Name` expression (optional)
- **SetStat**: `Target` expression; `Value` expression; `Stat` expression
- **SetState**: `Target` expression; `Value` expression; `State` expression
- **SetToContext**: `Context` expression; `Key` expression; `Value` expression; `Type` flags of ParamTypeEnum (default `FIELD_FLOAT`)
- **SpawnUnit**: `UnitName` expression; `Position` expression; `OnSpawn` action list; `UnitGroup` expression; `IsFlipped` expression (default `0`); `IsAI` expression; `InheritsInitiative` expression (default `0`); `AddToInitiativeOrder` expression (default `0`); `FindFreeHexaInRange` expression (default `0`); `Nick` expression (optional); `TmpStates` expression (optional); `TmpStatesDuration` expression (optional); `CinematicIds` expression (optional)
- **StartLogicTick**: `Context` expression (optional); `Time` expression (default `0`); `TickType` flags of TickInfoType (default `FX`); `Position` expression
- **StopSound**: `Sound` expression
- **Times**: `Times` expression; `Actions` action list; `IteratorName` expression (default `#index`)
- **TrackingProjectile**: `Model` text or expression (default `arrow`); `SourcePos` expression; `TargetPos` expression; `TargetAttach` text or expression (optional); `Target` expression (optional); `InitialVelocity` expression (optional); `Ability` expression (default `%ABILITY`); `Modifier` expression (default `%MODIFIERINSTANCE`); `Params` parameters (name: { type, value }) (default empty); `TargetFilter` object UnitTargetHelper (optional); `DistanceToTravel` expression (default `-1`); `WillHit` expression (default `1`); `MissPosition` expression (optional)
- **TriggerSkill**: `Target` expression; `AttackTarget` expression; `Skill` expression
- **UnitRaiseMessage**: `Unit` expression; `Text` text or expression (optional); `TextColor` expression (optional); `Icon` text or expression (optional); `Prefab` text or expression (optional)
- **UseThing**: `Thing` text or expression; `Action` text or expression

## Other parameter objects

- **PerAffectedAI**: `AllyFactor` expression (optional); `EnemyFactor` expression (optional)
- **UnitTargetHelper**: `Source` expression (default `%SOURCE`); `SourcePos` expression (optional); `Center` expression (optional); `Radius` expression; `MinRadius` expression (default `0`); `Teams` flags of TeamFilter (default `TEAM_ENEMY`); `ExcludedUnits` expression (optional); `MaxTargets` expression (default `-1`); `Random` expression (default `0`); `Width` expression (default `0`); `Kind` flags of AOEKind (default `RANGE_CIRCLE`); `Flags` flags of UnitFilterFlag (default `NONE`); `CustomFilter` expression (optional)

## AI considerations

In `AIConfigB` or `AIBrain<name>`: `Selection` → `Weight` and `Considerations`, each consideration
`{ "Consideration": name, "Curve": "<type>|a|b|c|d", "Params": { parameters } }`.

- **CurrentHealth**: `Health` expression
- **DistanceToCamera**: `MinRange` expression (default `0`); `MaxRange` expression
- **DistanceToTarget**: `MinRange` expression (default `0`); `MaxRange` expression
- **HealthMissingRelativeToValue**: `Value` expression (optional); `Owner` expression (default `0`)
- **InfluenceMap**: `Min` expression (default `0`); `Max` expression; `MapId` expression
- **NumberOfFreeHexesAroundHex**: `Max` expression; `Min` expression (default `0`); `Owner` expression (default `0`)
- **PathDistance**: `MinRange` expression (default `0`); `MaxRange` expression; `IncludeUnreachable` expression (default `0`)
- **Random**
- **TargetHasModifier**: `ModifierName` text or expression (optional); `ModifierTag` text or expression (optional); `Owner` expression (default `0`)
- **UnitID**: `ID` expression
- **UnitStat**: `Stat` expression; `Min` expression (optional); `Max` expression (optional); `ExactValue` expression (optional); `Owner` expression (default `0`)
- **UnitStateOn**: `State` expression; `Owner` expression (default `0`)
- **UnitsAffected**: `TeamFilter` flags of TeamFilter; `Max` expression; `Min` expression (default `0`)
- **UnitsSurrounding**: `TeamFilter` flags of TeamFilter; `Min` expression (default `0`); `Max` expression; `Range` expression; `MinRange` expression (default `0`); `Owner` expression (default `0`)

## Expression functions

`abilityCinematicContext`, `abilityCooldown`, `activeUnit`, `ceil`, `cinematicPosition`, `color`, `countFreeHexes`, `currentContext`, `customUnitFilter`, `debugExpression`, `encounterContext`, `equal`, `expr`, `floor`, `getUnitCinematicId`, `getUnitId`, `hasModifier`, `hasModifierByTag`, `hasTags`, `hexDistance`, `hexInLine`, `hexNeighbour`, `hexNeighbourOrNextFree`, `hexPosition`, `hitBrokenArmor`, `hitChanceCalc`, `hitConnected`, `hitContext`, `hitDamageOfType`, `hitEffectiveDamage`, `hitIsLegendary`, `hitTags`, `isAI`, `isDiversifierActive`, `isGridClear`, `isNull`, `isOnState`, `lerp`, `listCount`, `matchesCinematicId`, `matchesGroup`, `matchesTeam`, `max`, `min`, `modifierContext`, `modifierTurnsRemaining`, `newPoint`, `not`, `numberOfUnitsAffected`, `objectList`, `option`, `playingTutorial`, `pointAdd`, `pointMagnitude`, `pointMult`, `pointMultElements`, `pointNormalize`, `pointSub`, `pointsInCircumferenceP`, `positionHex`, `power`, `projectileContext`, `projectilePosition`, `randomBetween`, `randomI`, `roomContext`, `round`, `safeEquals`, `stat`, `stringConcat`, `stringList`, `stringWithIndex`, `unitByCinematicId`, `unitConfigString`, `unitContext`, `unitFacing`, `unitGroup`, `unitHex`, `unitHexSide`, `unitIsFlipped`, `unitPosition`, `wrapContext`

## Flag and enum values

Flags combine with `|` in one string (`"UNIT_TARGET | PASSIVE"`).

- **AOEKind**: `RANGE_CIRCLE`, `RANGE_TUNNEL`, `RANGE_CONE`
- **AbilityBehavior**: `NONE`, `MELEE`, `UNIT_TARGET`, `POINT_TARGET`, `SELF_TARGET`, `AOE`, `POSITIVE_EFFECT`, `NEGATIVE_EFFECT`, `PASSIVE`, `NEEDS_CLEAR_TERRAIN`, `NEEDS_CLEAR_LINE_OF_SIGHT_EXCEPT_UNITS`, `CINEMATIC`, `HAS_CHANCE_TO_HIT`, `DOESNT_CONSUME_MOVE`, `FAKE_ACTION`, `NEEDS_VALID_TERRAIN`
- **DamageType**: `DAMAGE_PHYSICAL`, `DAMAGE_MAGICAL`, `DAMAGE_TRUE`, `DAMAGE_ARMOR`
- **ParamTypeEnum**: `FIELD_FLOAT`, `FIELD_INTEGER`, `FIELD_EXPRESSION`, `FIELD_OBJECT`
- **TeamFilter**: `TEAM_ALL`, `TEAM_FRIENDLY`, `TEAM_ENEMY`
- **TickInfoType**: `ActiveUnit`, `Unit`, `Target`, `Affected`, `Projectile`, `FX`, `Candidate`, `PriorityCenter`, `CameraIgnore`
- **UnitFilterFlag**: `NONE`, `INCLUDE_NON_TARGETABLE`
- **UnitGroup**: `GoodSide`, `BadSide`, `OwnSide`, `CinematicSide`, `TurnMaker`

## Unit definition fields

Under `"units"`, one object per unit id: `InheritsFrom`, `UniqueId`, `Name`, `UnitClass`, `Icon`, `Background`, `AttackType`, `MetaExo`, `shader`, `Model`, `stats`, `skills`, `skillPool`, `states`, `defaultSkill`, `nextLevelArchetype`, `cinematicTags`, `soundConfig`, `assetId`, `sounds`, `configs`, `UnitOnMap`, `PortraitBackgroundColor`, `skillProgression`.
`stats` holds stat values by name, `states` states by name (1 on), `configs` text values by name.
